using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Exceptions;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.Specifications;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.Hashing;
using Themia.Modules.Identity.Specifications;

namespace Themia.Modules.Identity.Services;

/// <summary>Default <see cref="IRefreshTokenService"/>. Persists only token hashes; raw tokens are
/// returned once. Resolves the owning user in scope before any read or write — a cross-tenant token
/// can never be rotated, revoked, or accepted (its row may be read by hash, but is rejected once the
/// owner fails to resolve in scope). Rotation chains a family; replaying a consumed/revoked token
/// revokes the family.</summary>
public sealed partial class RefreshTokenService : IRefreshTokenService, ISessionRevoker
{
    private const int MaxUpdatePasses = 5;

    private const int TokenByteLength = 32;

    private readonly IRepository<User, Guid> users;
    private readonly IRepository<RefreshToken, Guid> tokens;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly IdentityModuleOptions options;
    private readonly ILogger<RefreshTokenService> logger;
    private readonly ITenantContext? tenantContext;
    private readonly IIdentityEventObserver[] observers;
    private readonly IMemoryCache? stampCache;

    /// <summary>Creates the service without the pieces <see cref="RevokeAllInScopeAsync"/> needs; that method then throws.</summary>
    public RefreshTokenService(
        IRepository<User, Guid> users,
        IRepository<RefreshToken, Guid> tokens,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IdentityModuleOptions options,
        ILogger<RefreshTokenService> logger)
        : this(users, tokens, unitOfWork, timeProvider, options, logger, null, [], null)
    {
    }

    /// <summary>Creates the service.</summary>
    /// <param name="users">The user repository.</param>
    /// <param name="tokens">The refresh-token repository.</param>
    /// <param name="unitOfWork">The unit of work.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="options">The module options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="tenantContext">The ambient tenant, checked against the scope of <see cref="RevokeAllInScopeAsync"/>.</param>
    /// <param name="observers">The observers told when a bulk revoke ends.</param>
    /// <param name="stampCache">The cache the stamp validator uses, evicted for each user whose stamp rotates; may be null.</param>
    public RefreshTokenService(
        IRepository<User, Guid> users,
        IRepository<RefreshToken, Guid> tokens,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IdentityModuleOptions options,
        ILogger<RefreshTokenService> logger,
        ITenantContext? tenantContext,
        IEnumerable<IIdentityEventObserver> observers,
        IMemoryCache? stampCache)
    {
        ArgumentNullException.ThrowIfNull(observers);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        this.users = users;
        this.tokens = tokens;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.options = options;
        this.logger = logger;
        this.tenantContext = tenantContext;
        this.observers = observers as IIdentityEventObserver[] ?? observers.ToArray();
        this.stampCache = stampCache;
    }

    /// <inheritdoc />
    public async Task<RefreshIssue> IssueAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await IdentityScope.ResolveUserAsync(users, userId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"User '{userId}' was not found in the current tenant scope.");

        var (entity, raw) = Create(user.Id, Guid.CreateVersion7(), user.SecurityStamp);
        await tokens.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new RefreshIssue(raw, entity.ExpiresAt, entity.FamilyId);
    }

    /// <inheritdoc />
    public async Task<RefreshValidationResult> ValidateAndRotateAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);

        var hash = TokenHasher.Hash(rawToken);
        var match = await tokens.FirstOrDefaultAsync(new RefreshTokenByHashSpec(hash), cancellationToken).ConfigureAwait(false);
        if (match is null)
        {
            return RefreshValidationResult.Invalid();
        }

        // The presented hash IS the proof (256 random bits), so the owner is the token row's own user, found
        // in whatever tenant it belongs to. A refresh request has no JWT, so under a claims-only tenant
        // strategy the ambient scope is null and a scoped lookup would never find a tenant user. Nothing
        // here accepts a tenant or a user id from the caller; the caller's scope is not consulted.
        var user = await IdentityScope.ResolveUserAnyTenantAsync(users, match.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return RefreshValidationResult.Invalid();
        }

        var now = timeProvider.GetUtcNow();

        // Reuse check precedes expiry on purpose: a consumed/revoked token replayed by a thief must
        // revoke the family even if it has since expired.
        if (match.ConsumedAt is not null || match.RevokedAt is not null)
        {
            if (await TryReplayAsync(match, rawToken, user, now, cancellationToken).ConfigureAwait(false) is { } replay)
            {
                return replay;
            }

            logger.LogWarning("Refresh token reuse detected; revoking token family {FamilyId} for user {UserId}.", match.FamilyId, match.UserId);
            await RevokeFamilyAsync(match.FamilyId, now).ConfigureAwait(false);
            return RefreshValidationResult.ReuseDetected();
        }

        if (match.ExpiresAt <= now)
        {
            return RefreshValidationResult.Invalid();
        }

        // A deactivated user's token is useless even if a revoke was missed. Refused before rotating, so the
        // token is not consumed and no successor exists. A platform user is refused the same way when platform
        // login is off, so turning the option off ends sessions opened while it was on (they live for the refresh
        // lifetime otherwise).
        if (!user.IsActive || (user.TenantId is null && !options.AllowPlatformLogin))
        {
            logger.LogWarning("Refresh refused for user {UserId}: account inactive or platform login disabled.", user.Id);
            return RefreshValidationResult.Invalid();
        }

        // The family is bound to the stamp it was issued under. A rotation by a credential event (password reset,
        // reactivation) ends the session here; role and claim changes rebind the live rows instead (RefreshStampBinding).
        // A row issued before the column existed is accepted once and bound to the current stamp by its successor.
        if (match.SecurityStamp is not null && match.SecurityStamp != user.SecurityStamp)
        {
            logger.LogWarning("Refresh refused for user {UserId}: security stamp rotated since family {FamilyId} was issued; revoking it.", user.Id, match.FamilyId);
            await RevokeFamilyAsync(match.FamilyId, now).ConfigureAwait(false);
            return RefreshValidationResult.Invalid();
        }

        var (successor, raw) = Create(match.UserId, match.FamilyId, match.SecurityStamp ?? user.SecurityStamp);
        // Compare-and-set, twice over. (1) The successor carries the parent's id in replaced_token_id, which has a filtered
        // unique index: two simultaneous rotations of the same token both try to insert a successor with the same
        // replaced_token_id and the index lets only one commit. (2) The parent is consumed by an UPDATE that only matches a
        // parent that is still unrevoked and unconsumed, so a revoke (or a rival rotation) that committed after the read
        // above makes it affect no row. It runs first, so the parent row is locked before the successor is inserted: a
        // revoke waiting on that row then runs after this transaction commits and sees the successor (RevokeUntilStableAsync).
        successor.ReplacedTokenId = match.Id;
        var graceOn = options.RefreshReuseGrace > TimeSpan.Zero;
        try
        {
            // In a transaction so that a lost race also DISCARDS the change tracker (EF keeps the failed entities as
            // Modified/Added otherwise, and the loser's re-read below would see its own uncommitted values).
            await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    var sealedSuccessor = graceOn ? RefreshSuccessorProtector.Protect(rawToken, match.Id, raw) : null;
                    var consumed = await tokens.UpdateWhereAsync(
                        new RotatableRefreshTokenSpec(match.Id),
                        set => set.Set(t => t.ConsumedAt, now).Set(t => t.ReplacedById, successor.Id).Set(t => t.SuccessorCiphertext, sealedSuccessor),
                        ct).ConfigureAwait(false);
                    if (consumed == 0)
                    {
                        // Throw, never return: the unit of work saves what was staged and commits after this lambda returns.
                        throw new ParentNoLongerRotatableException();
                    }

                    await tokens.AddAsync(successor, ct).ConfigureAwait(false);
                },
                cancellationToken).ConfigureAwait(false);
        }
        // ConcurrencyException is deliberately NOT caught here: RefreshToken carries no optimistic-concurrency
        // token, and the parent write is a set-based compare-and-set that reports a lost race by its row count.
        // If RefreshToken later gains a row-version (issue #86 follow-up), this catch must also handle
        // ConcurrencyException. Do not add that clause until then.
        catch (Exception ex) when (ex is UniqueConstraintException or ParentNoLongerRotatableException)
        {
            // Lost the race, to a rival rotation (unique index, or a parent already consumed) or to a revoke. The failed transaction
            // cleared the tracker, so this read sees what won. A revoked parent replays nothing and answers Invalid; a revoke
            // already ended the family, so nothing is logged or revoked again here.
            return await ReplayAfterLostRaceAsync(rawToken, hash, user, cancellationToken).ConfigureAwait(false);
        }

        if (graceOn)
        {
            await ClearAgedSuccessorCiphertextsAsync(match.UserId, now, cancellationToken).ConfigureAwait(false);
        }

        return RefreshValidationResult.Success(user, new RefreshIssue(raw, successor.ExpiresAt, successor.FamilyId));
    }

    /// <inheritdoc />
    public async Task<Guid?> ResolveOwnerAsync(string rawToken, CancellationToken cancellationToken = default) =>
        (await FindOwnerAsync(rawToken, cancellationToken).ConfigureAwait(false))?.UserId;

    /// <inheritdoc />
    public async Task<RefreshTokenOwner?> FindOwnerAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);

        var hash = TokenHasher.Hash(rawToken);
        var match = await tokens.FirstOrDefaultAsync(new RefreshTokenByHashSpec(hash), cancellationToken).ConfigureAwait(false);
        if (match is null)
        {
            return null;
        }

        var user = await IdentityScope.ResolveUserAnyTenantAsync(users, match.UserId, cancellationToken).ConfigureAwait(false);
        return user is null ? null : new RefreshTokenOwner(user.Id, user.TenantId);
    }

    /// <inheritdoc />
    public async Task<int> RevokeAsync(string rawToken, bool allForUser, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);

        var hash = TokenHasher.Hash(rawToken);
        var match = await tokens.FirstOrDefaultAsync(new RefreshTokenByHashSpec(hash), cancellationToken).ConfigureAwait(false);
        if (match is null)
        {
            return 0;
        }

        // Token-proven, like rotation: the owner is found without the caller's scope, so a logout request
        // with no JWT revokes a tenant user's session instead of silently doing nothing.
        var user = await IdentityScope.ResolveUserAnyTenantAsync(users, match.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        if (allForUser)
        {
            // One set-based UPDATE over the user's active tokens (the spec already filters
            // RevokedAt == null && ExpiresAt > now), instead of loading-and-stamping each row. On None, like
            // RevokeFamilyAsync: the token proved the owner, the revoke is decided, and a client that
            // disconnects here must not leave the sessions valid.
            var revoked = await UpdateUntilStableAsync(
                new ActiveRefreshTokensByUserSpec(match.UserId, now),
                set => set.Set(t => t.RevokedAt, now)).ConfigureAwait(false);
            logger.LogInformation("Revoked all active refresh tokens for user {UserId} ({Count} tokens).", match.UserId, revoked);
            return revoked;
        }

        return await RevokeFamilyAsync(match.FamilyId, now).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsSessionLiveAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default)
    {
        // The user must resolve in scope, like every user-id operation here: a foreign tenant's user, or one this scope cannot see,
        // owns no live session as far as the caller can tell.
        var user = await IdentityScope.ResolveUserAsync(users, userId, cancellationToken).ConfigureAwait(false);
        return await IsLiveAsync(user, familyId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsSessionLiveForRotationAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default)
    {
        // The rotation resolved this owner from the token hash in any tenant (a refresh with no JWT has no ambient tenant), so the check
        // that follows it must resolve the owner the same way; the liveness rules themselves are the shared ones below.
        var user = await IdentityScope.ResolveUserAnyTenantAsync(users, userId, cancellationToken).ConfigureAwait(false);
        return await IsLiveAsync(user, familyId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> IsLiveAsync(User? user, Guid familyId, CancellationToken cancellationToken)
    {
        if (user is null)
        {
            return false;
        }

        // Revocation is family-wide (reuse, logout) and a successor never expires before its parent, so "any unrevoked unexpired row of
        // this user's family" is exactly "the session is live". The same spec RevokeAllForUserExceptAsync uses.
        // Bound to the user's current stamp (or not bound yet): a session that predates a password reset or reactivation is not live.
        return await tokens.AnyAsync(
            new LiveRefreshSessionSpec(user.Id, familyId, timeProvider.GetUtcNow(), user.SecurityStamp), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> RevokeAllForUserExceptAsync(Guid userId, string keepSessionId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keepSessionId);
        if (!Guid.TryParse(keepSessionId, out var keepFamilyId))
        {
            throw new ArgumentException("The session id does not name a session.", nameof(keepSessionId));
        }

        // Resolve the owner in scope first, as RevokeAllForUserAsync does: a user outside it revokes nothing.
        var user = await IdentityScope.ResolveUserAsync(users, userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            logger.LogWarning(
                "RevokeAllForUserExcept revoked nothing: user {UserId} is not visible in the current tenant scope.", userId);
            return 0;
        }

        var now = timeProvider.GetUtcNow();

        // The kept id must be a live session of THIS user. Anything else (an unknown id, another user's family, a
        // revoked or expired one) would keep nothing and sign the caller out, so refuse it and let the app fall back.
        if (!await tokens.AnyAsync(new ActiveRefreshTokensByUserAndFamilySpec(user.Id, keepFamilyId, now), cancellationToken).ConfigureAwait(false))
        {
            throw new ArgumentException("The session id does not name an active session of the user.", nameof(keepSessionId));
        }

        // Both UPDATEs are on None: the session to keep was validated above, nothing is undecided after that, and an
        // abort between them would revoke the others but leave the kept session unbound, signing the caller out at
        // their next refresh.
        var revoked = await UpdateUntilStableAsync(
            new ActiveRefreshTokensByUserExceptFamilySpec(user.Id, keepFamilyId, now),
            set => set.Set(t => t.RevokedAt, now)).ConfigureAwait(false);
        // The kept session is the caller's own (they just changed the password, say): bind it to the current stamp so it survives
        // the rotation. Call this AFTER the mutation that rotated the stamp; before it, the kept session ends at its next refresh.
        // keepSessionId is the caller's assertion that it is the authenticated session (the `sid` of the principal): the family is
        // checked to be live and the user's, not to be current, so an app must never take it from unauthenticated input.
        await UpdateUntilStableAsync(
            new ActiveRefreshTokensOnAnotherStampSpec(user.Id, keepFamilyId, now, user.SecurityStamp),
            set => set.Set(t => t.SecurityStamp, user.SecurityStamp)).ConfigureAwait(false);
        logger.LogInformation("Revoked {Count} refresh tokens for user {UserId}, keeping one session.", revoked, user.Id);
        return revoked;
    }

    /// <inheritdoc />
    public async Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // Resolve the owner in scope first, as every other operation here does: a user id from another
        // tenant revokes nothing rather than ending that tenant's sessions.
        var user = await IdentityScope.ResolveUserAsync(users, userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            // Not an error and not a success: 0 here can mean "no such user" or "a user in another tenant's
            // scope". Callers that mean to end a session (a user-mutation hook, an admin action) must not
            // read it as done, so it is loud. Token-proven logout does not come through here.
            logger.LogWarning(
                "RevokeAllForUser revoked nothing: user {UserId} is not visible in the current tenant scope.", userId);
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        // On None: the owner resolved above, so the revoke is decided; a disconnect must not leave sessions valid.
        var revoked = await UpdateUntilStableAsync(
            new ActiveRefreshTokensByUserSpec(user.Id, now),
            set => set.Set(t => t.RevokedAt, now)).ConfigureAwait(false);
        logger.LogInformation("Revoked all active refresh tokens for user {UserId} ({Count} tokens).", user.Id, revoked);
        return revoked;
    }

    // Hygiene, not security (a sealed value needs the rotated token's raw value to open): once the grace has passed nothing can replay a rotated
    // token, so clear the sealed successors of this user's older rotations. Best-effort and outside the rotation transaction: a failure here must never
    // fail a refresh that already succeeded.
    private async Task ClearAgedSuccessorCiphertextsAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            await tokens.UpdateWhereAsync(
                new AgedSuccessorCiphertextByUserSpec(userId, now - options.RefreshReuseGrace),
                set => set.Set(t => t.SuccessorCiphertext, null),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Cancellation included: the rotation has already committed, and a client that aborts right after it must not turn
            // that success into an exception (the caller would then raise no event for a token that is already consumed).
            logger.LogWarning(ex, "Clearing aged sealed refresh successors failed for user {UserId}; the next rotation retries.", userId);
        }
    }

    // Reuse grace: a token that was just rotated and is presented again within RefreshReuseGrace gets the successor it already produced.
    // Every condition fails closed into the caller's reuse path (revoke the family).
    private async Task<RefreshValidationResult?> TryReplayAsync(
        RefreshToken rotated, string rawToken, User user, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var grace = options.RefreshReuseGrace;
        if (grace <= TimeSpan.Zero
            || rotated.RevokedAt is not null
            || rotated.ConsumedAt is not { } consumedAt
            || now - consumedAt > grace
            || rotated.ReplacedById is not { } successorId
            || string.IsNullOrEmpty(rotated.SuccessorCiphertext)
            || !user.IsActive
            || (user.TenantId is null && !options.AllowPlatformLogin))
        {
            return null;
        }

        var successor = await tokens.FirstOrDefaultAsync(new RefreshTokenByIdSpec(successorId), cancellationToken).ConfigureAwait(false);
        if (successor is null
            || successor.FamilyId != rotated.FamilyId
            || successor.UserId != rotated.UserId
            || successor.ConsumedAt is not null
            || successor.RevokedAt is not null
            || successor.ExpiresAt <= now)
        {
            return null;
        }

        var successorRaw = RefreshSuccessorProtector.Unprotect(rawToken, rotated.Id, rotated.SuccessorCiphertext);
        if (successorRaw is null
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(TokenHasher.Hash(successorRaw)), Encoding.UTF8.GetBytes(successor.TokenHash)))
        {
            return null;
        }

        // Everything else says "legitimate replay", but the session predates a credential event: end it without
        // handing out the successor, and without the theft path (a client that double-sent right after a reset is not a thief).
        var boundStamp = rotated.SecurityStamp ?? successor.SecurityStamp;
        if (boundStamp is not null && boundStamp != user.SecurityStamp)
        {
            logger.LogWarning("Refresh replay refused for user {UserId}: security stamp rotated since family {FamilyId} was issued; revoking it.", user.Id, rotated.FamilyId);
            await RevokeFamilyAsync(rotated.FamilyId, now).ConfigureAwait(false);
            return RefreshValidationResult.Invalid();
        }

        logger.LogInformation("Refresh token replayed within the reuse grace; returning the existing successor (family {FamilyId}, user {UserId}).", rotated.FamilyId, rotated.UserId);
        return RefreshValidationResult.ReplayedWithinGrace(user, new RefreshIssue(successorRaw, successor.ExpiresAt, successor.FamilyId));
    }

    private async Task<RefreshValidationResult> ReplayAfterLostRaceAsync(string rawToken, string hash, User user, CancellationToken cancellationToken)
    {
        if (options.RefreshReuseGrace <= TimeSpan.Zero)
        {
            return RefreshValidationResult.Invalid();
        }

        var rotated = await tokens.FirstOrDefaultAsync(new RefreshTokenByHashSpec(hash), cancellationToken).ConfigureAwait(false);
        if (rotated is null)
        {
            return RefreshValidationResult.Invalid();
        }

        return await TryReplayAsync(rotated, rawToken, user, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            ?? RefreshValidationResult.Invalid();
    }

    private async Task<int> RevokeFamilyAsync(Guid familyId, DateTimeOffset now)
    {
        // One set-based UPDATE over the family's not-yet-revoked tokens — the spec's RevokedAt == null
        // predicate means already-revoked rows are not needlessly rewritten. Deliberately NOT bound to the
        // caller's token: every caller has already decided to revoke (reuse, a stamp mismatch, logout), and a
        // client that aborts the request must not be able to cancel that decision half-applied.
        return await UpdateUntilStableAsync(
            new ActiveRefreshTokensByFamilySpec(familyId),
            set => set.Set(t => t.RevokedAt, now).Set(t => t.SuccessorCiphertext, null)).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs one set-based UPDATE until a pass changes nothing, and returns the rows changed in all passes. One pass is not enough against a
    /// rotation: a rotation that holds the parent row makes the statement wait, and when the rotation commits, the waiting statement
    /// re-checks the parent but cannot see the successor row inserted by that commit. The next pass takes a new snapshot and does.
    /// Each pass is its own statement at the engine's default READ COMMITTED level and must stay out of any transaction of its own: under
    /// REPEATABLE READ or SERIALIZABLE, pass two would reuse pass one's snapshot and find nothing. Not tied to a cancellation token, like
    /// every caller's decision to revoke. Every row seen so far is already updated when this throws.
    /// </summary>
    /// <exception cref="InvalidOperationException">The rows did not settle within <see cref="MaxUpdatePasses"/> passes.</exception>
    private async Task<int> UpdateUntilStableAsync(ISpecification<RefreshToken> specification, Action<IBulkUpdateSetters<RefreshToken>> set)
    {
        var total = 0;
        for (var pass = 1; pass <= MaxUpdatePasses; pass++)
        {
            var changed = await tokens.UpdateWhereAsync(specification, set, CancellationToken.None).ConfigureAwait(false);
            if (changed == 0)
            {
                return total;
            }

            total += changed;
        }

        throw new InvalidOperationException($"The refresh token update did not settle after {MaxUpdatePasses} passes.");
    }

    // Thrown inside the rotation transaction when the parent can no longer be rotated, so nothing staged is saved or committed.
    private sealed class ParentNoLongerRotatableException : Exception
    {
    }

    private (RefreshToken Entity, string Raw) Create(Guid userId, Guid familyId, string? securityStamp)
    {
        var raw = Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenByteLength));
        var now = timeProvider.GetUtcNow();
        var token = new RefreshToken
        {
            UserId = userId,
            TokenHash = TokenHasher.Hash(raw),
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = now.Add(options.RefreshTokenLifetime),
            SecurityStamp = securityStamp,
        };
        token.SetId(Guid.CreateVersion7());
        return (token, raw);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
