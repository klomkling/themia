using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Exceptions;
using Themia.Framework.Data.Abstractions.Filtering;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.Specifications;

namespace Themia.Modules.Identity.Services;

/// <summary>Default <see cref="IIdentityAnonymiser"/>: tombstones the user row and deletes its child rows in one
/// save.</summary>
public sealed class IdentityAnonymiser : IIdentityAnonymiser
{
    internal const string TombstonePrefix = "anonymised-";

    private readonly IRepository<User, Guid> users;
    private readonly IRepository<RefreshToken, Guid> refreshTokens;
    private readonly IRepository<SessionSecondFactor, Guid> sessionProofs;
    private readonly IRepository<UserToken, Guid> userTokens;
    private readonly IRepository<UserClaim, Guid> claims;
    private readonly IRepository<ExternalLoginLink, Guid> links;
    private readonly IRepository<OtpLoginChallenge, Guid> challenges;
    private readonly IUnitOfWork unitOfWork;
    private readonly IDataFilterScope filterScope;
    private readonly ITenantContext tenantContext;
    private readonly IUserLifecycleHooks hooks;
    private readonly IIdentityEventObserver[] observers;
    private readonly ILogger<IdentityAnonymiser> logger;
    private readonly IMemoryCache? stampCache;

    /// <summary>Creates the service.</summary>
    public IdentityAnonymiser(
        IRepository<User, Guid> users,
        IRepository<RefreshToken, Guid> refreshTokens,
        IRepository<UserToken, Guid> userTokens,
        IRepository<UserClaim, Guid> claims,
        IRepository<ExternalLoginLink, Guid> links,
        IRepository<OtpLoginChallenge, Guid> challenges,
        IRepository<SessionSecondFactor, Guid> sessionProofs,
        IUnitOfWork unitOfWork,
        IDataFilterScope filterScope,
        ITenantContext tenantContext,
        IUserLifecycleHooks hooks,
        IEnumerable<IIdentityEventObserver> observers,
        ILogger<IdentityAnonymiser>? logger = null,
        IMemoryCache? stampCache = null)
    {
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(refreshTokens);
        ArgumentNullException.ThrowIfNull(userTokens);
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(filterScope);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(hooks);
        ArgumentNullException.ThrowIfNull(observers);
        this.users = users;
        this.refreshTokens = refreshTokens;
        this.sessionProofs = sessionProofs;
        this.userTokens = userTokens;
        this.claims = claims;
        this.links = links;
        this.challenges = challenges;
        this.unitOfWork = unitOfWork;
        this.filterScope = filterScope;
        this.tenantContext = tenantContext;
        this.hooks = hooks;
        this.observers = observers as IIdentityEventObserver[] ?? observers.ToArray();
        this.logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<IdentityAnonymiser>.Instance;
        this.stampCache = stampCache;
    }

    /// <summary>
    /// Passes after the first that a lost race may trigger. Every login attempt on the user bumps its concurrency
    /// version, so an erasure of an account under a guess burst can lose more than once; each pass reloads and the
    /// tombstone check makes a re-run idempotent. Past this budget the contention is not a race any more and surfaces.
    /// </summary>
    private const int MaxRetries = 4;

    /// <inheritdoc />
    public async Task<AnonymiseResult> AnonymiseAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await RunAsync(userId, cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrencyException) when (attempt < MaxRetries)
            {
                // Lost a race: a concurrent erasure deleted rows this pass had loaded, or a login, stamp rotation or
                // lockout moved the user's version. The failed save rolled back and cleared the tracker, so the next
                // pass reloads, sees the current row (or the tombstone, finishing as AlreadyAnonymised). The veto hook is
                // asked again on every pass: the row it vetoed or allowed is not the row this pass is about to erase.
            }
        }
    }

    private async Task<AnonymiseResult> RunAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await IdentityScope.ResolveUserAsync(users, userId, cancellationToken).ConfigureAwait(false);
        // ResolveUserAsync falls back to a platform row from a tenant scope; erasure is stricter: the user's
        // tenant must be the ambient one, so a tenant caller never reaches a platform user.
        if (user is null || !Equals(user.TenantId, tenantContext.CurrentTenantId))
        {
            return AnonymiseResult.NotFound();
        }

        var tombstone = TombstoneName(user.Id);
        var already = user.UserName == tombstone && user.Email is null && user.PhoneNumber is null && !user.IsActive && user.PasswordHash is null;
        if (!already)
        {
            var decision = await hooks.OnBeforeAnonymiseAsync(userId, cancellationToken).ConfigureAwait(false);
            if (!decision.IsAllowed)
            {
                await RaiseAsync((o, ct) => o.OnUserMutationRefusedAsync(userId, UserMutation.Anonymised, decision.Reason!, ct), cancellationToken).ConfigureAwait(false);
                return AnonymiseResult.Refused(decision.Reason!, decision.Code);
            }
        }

        // The user row and every child delete commit together or not at all, and a failed save clears the
        // tracker so the re-run in AnonymiseAsync starts clean. For a platform user the tenant write-validation
        // bypass covers the whole save, which is safe here because a platform scope sees only global rows, so every
        // staged child is global too.
        var oldPhone = user.NormalizedPhoneNumber;
        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (!already)
            {
                Scrub(user, tombstone);
                users.Update(user);
            }

            await RemoveChildrenAsync(user.Id, user.TenantId, oldPhone, ct).ConfigureAwait(false);
            await IdentityScope.SaveScopedAsync(unitOfWork, filterScope, user.TenantId is null, ct).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
        SecurityStampCache.Evict(stampCache, [user.Id]);

        if (already)
        {
            return AnonymiseResult.AlreadyAnonymised();
        }

        logger.LogInformation("Anonymised user {UserId}.", user.Id);
        await NotifyAsync(user, cancellationToken).ConfigureAwait(false);
        return AnonymiseResult.Anonymised();
    }

    private const UserMutation ErasureMutation = UserMutation.Password | UserMutation.Anonymised;

    private static string TombstoneName(Guid id) => $"{TombstonePrefix}{id:N}";

    /// <summary>True for a row this service has erased. Other mutators refuse it: a late reset or invite
    /// redemption must not write a password, address or active flag back onto an erased user.</summary>
    internal static bool IsTombstone(User user) => user.UserName == TombstoneName(user.Id);

    /// <summary>True when a candidate user name uses the reserved erasure prefix, which would make a live user
    /// indistinguishable from an erased tombstone if paired with its own id.</summary>
    internal static bool IsReservedTombstoneName(string userName) =>
        userName.StartsWith(TombstonePrefix, StringComparison.OrdinalIgnoreCase);

    private static void Scrub(User user, string tombstone)
    {
        user.UserName = tombstone;
        user.NormalizedUserName = IdentityScope.Normalize(tombstone);
        user.Email = null;
        user.NormalizedEmail = null;
        user.EmailConfirmed = false;
        user.PhoneNumber = null;
        user.NormalizedPhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.IsActive = false;
        user.AccessFailedCount = 0;
        user.SecurityStamp = SecurityStampCache.NewStamp();
    }

    private async Task RemoveChildrenAsync(Guid userId, TenantId? tenantId, string? oldPhone, CancellationToken ct)
    {
        foreach (var token in await refreshTokens.ListAsync(new RefreshTokensByUserSpec(userId), ct).ConfigureAwait(false))
        {
            refreshTokens.Remove(token);
        }

        foreach (var proof in await sessionProofs.ListAsync(new SessionSecondFactorsByUserSpec(userId), ct).ConfigureAwait(false))
        {
            sessionProofs.Remove(proof);
        }

        foreach (var token in await userTokens.ListAsync(new UserTokensByUserSpec(userId), ct).ConfigureAwait(false))
        {
            userTokens.Remove(token);
        }

        foreach (var claim in await claims.ListAsync(new UserClaimsByUserSpec(userId), ct).ConfigureAwait(false))
        {
            claims.Remove(claim);
        }

        foreach (var link in await links.ListAsync(new ExternalLoginsByUserSpec(userId), ct).ConfigureAwait(false))
        {
            links.Remove(link);
        }

        foreach (var challenge in await challenges.ListAsync(new OtpChallengesByUserOrPhoneSpec(userId, oldPhone, tenantId), ct).ConfigureAwait(false))
        {
            challenges.Remove(challenge);
        }
    }

    private async ValueTask NotifyAsync(User user, CancellationToken cancellationToken)
    {
        using (TenantContextAccessor.BeginScope(user.TenantId))
        {
            // Observers first (see UserService.NotifyMutatedAsync). Password is raised with Anonymised because
            // erasure nulls the hash, and observers that void reset/invite links key on the password mutation.
            await RaiseAsync((o, ct) => o.OnUserMutatedAsync(user.Id, ErasureMutation, ct), cancellationToken).ConfigureAwait(false);
            await hooks.OnUserMutatedAsync(user.Id, ErasureMutation, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Invokes every observer; a throwing one is logged and swallowed because the erasure is already
    /// committed (or refused) by the time they run.</summary>
    private async ValueTask RaiseAsync(Func<IIdentityEventObserver, CancellationToken, Task> invoke, CancellationToken cancellationToken)
    {
        foreach (var observer in observers)
        {
            try
            {
                await invoke(observer, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Identity event observer {ObserverType} threw and was swallowed.", observer.GetType());
            }
        }
    }
}
