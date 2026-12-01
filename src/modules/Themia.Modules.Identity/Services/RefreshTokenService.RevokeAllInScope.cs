using Microsoft.Extensions.Logging;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Specifications;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.Specifications;

namespace Themia.Modules.Identity.Services;

// coord #0254: the bulk "sign everyone out" lever. See IRefreshTokenService.RevokeAllInScopeAsync for the contract.
public sealed partial class RefreshTokenService
{
    // Dapper sends one parameter per id and SQL Server caps a command at 2,100 (same bound as the role-change stamp rotation).
    private const int RevokeAllPageSize = 500;

    private const int MaxRevokeAllReasonLength = 500;

    /// <inheritdoc />
    public async Task<RevokeAllResult> RevokeAllInScopeAsync(RevokeAllRequest request, CancellationToken cancellationToken = default)
    {
        var scopeTenant = ResolveRevokeAllTenant(request);
        var spared = request.ExceptUserIds.ToHashSet();
        var sessions = 0;
        var stamps = 0;
        try
        {
            var usersBefore = await users.CountAsync(new UsersInRevokeScopeSpec(scopeTenant), cancellationToken).ConfigureAwait(false);
            for (var skip = 0; ; skip += RevokeAllPageSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = await users.ListAsync(new UsersInRevokeScopeSpec(scopeTenant, skip, RevokeAllPageSize), cancellationToken)
                    .ConfigureAwait(false);
                if (page.Count == 0)
                {
                    break;
                }

                var ids = page.Select(u => u.Id).Where(id => !spared.Contains(id)).ToList();
                if (ids.Count > 0)
                {
                    var (revoked, rotated) = await RevokePageAsync(ids, request.StampRotation).ConfigureAwait(false);
                    sessions += revoked;
                    stamps += rotated;
                }

                if (page.Count < RevokeAllPageSize)
                {
                    break;
                }
            }

            // Offset paging shifts when a user is deleted or moved mid-run and a neighbour is then skipped. Keyset paging is not
            // available on the Dapper peer (no Guid comparison in its translator), so fail closed instead: a changed count
            // means the run may have missed someone. Re-running is safe (idempotent) and finishes the job.
            var usersAfter = await users.CountAsync(new UsersInRevokeScopeSpec(scopeTenant), cancellationToken).ConfigureAwait(false);
            if (usersAfter != usersBefore)
            {
                throw new InvalidOperationException(
                    $"The number of users in scope changed during the run ({usersBefore} to {usersAfter}); some may have been skipped. Call again to finish.");
            }
        }
        catch (Exception)
        {
            // The exception is logged once by the top-level handler; the event carries the partial counts.
            await RaiseRevokedInScopeAsync(request, new RevokeAllResult(sessions, stamps), completed: false).ConfigureAwait(false);
            throw;
        }

        var result = new RevokeAllResult(sessions, stamps);
        logger.LogWarning(
            "Revoke-all in scope {Scope}: {Sessions} sessions revoked, {Stamps} stamps rotated, requested by {RequestedBy}.",
            request.Scope, sessions, stamps, request.RequestedBy);
        await RaiseRevokedInScopeAsync(request, result, completed: true).ConfigureAwait(false);
        return result;
    }

    // Validates the request and returns the tenant the page reads are pinned to (null for the platform scope).
    private TenantId? ResolveRevokeAllTenant(RevokeAllRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > MaxRevokeAllReasonLength)
        {
            throw new ArgumentException($"A reason of 1 to {MaxRevokeAllReasonLength} characters is required.", nameof(request));
        }

        if (request.ExceptUserIds is null)
        {
            throw new ArgumentException("ExceptUserIds must not be null; use an empty collection.", nameof(request));
        }

        if (request.RequestedBy == Guid.Empty)
        {
            throw new ArgumentException("RequestedBy is required.", nameof(request));
        }

        if (!Enum.IsDefined(request.Scope) || !Enum.IsDefined(request.StampRotation))
        {
            throw new ArgumentException("Scope and StampRotation must be defined values.", nameof(request));
        }

        var ambient = (tenantContext
            ?? throw new InvalidOperationException("RevokeAllInScopeAsync needs an ITenantContext; register one (Themia.MultiTenancy) so DI selects the full RefreshTokenService constructor."))
            .CurrentTenantId;
        return request.Scope switch
        {
            RevokeScope.CurrentTenant => ambient
                ?? throw new InvalidOperationException("RevokeScope.CurrentTenant needs an ambient tenant; none is set."),
            RevokeScope.Platform when ambient is null => null,
            RevokeScope.Platform => throw new InvalidOperationException("RevokeScope.Platform must run with no ambient tenant."),
            _ => throw new ArgumentException($"Unhandled scope {request.Scope}.", nameof(request)),
        };
    }

    // One page: count the live sessions, end the tokens, then (when asked) rotate the stamps and evict the cache. Autocommit
    // statements only, each outside any transaction, so a failure leaves every earlier page done. Revoke first: a failure between
    // the two leaves the sessions ended and the stamps old, and a repeat call finishes the rotation.
    private async Task<(int Sessions, int Stamps)> RevokePageAsync(IReadOnlyCollection<Guid> ids, StampRotation rotation)
    {
        var now = timeProvider.GetUtcNow();
        var sessions = (int)await tokens.CountAsync(new LiveRefreshSessionHeadsByUsersSpec(ids, now), CancellationToken.None)
            .ConfigureAwait(false);
        await UpdateUntilStableAsync(
            new ActiveRefreshTokensByUsersSpec(ids, now),
            set => set.Set(t => t.RevokedAt, now).Set(t => t.SuccessorCiphertext, null)).ConfigureAwait(false);
        if (rotation == StampRotation.None)
        {
            return (sessions, 0);
        }

        // An unconditional overwrite: a stamp written concurrently (a password reset) is replaced, which only cuts more tokens.
        var stamps = await users.UpdateWhereAsync(
            new UsersByIdsAnyTenantSpec(ids),
            set => set.Set(u => u.SecurityStamp, SecurityStampCache.NewStamp()),
            CancellationToken.None).ConfigureAwait(false);
        SecurityStampCache.Evict(stampCache, ids);
        return (sessions, stamps);
    }

    // An observer that fails never turns a finished revoke into an error: the sessions are already ended.
    private async Task RaiseRevokedInScopeAsync(RevokeAllRequest request, RevokeAllResult result, bool completed)
    {
        foreach (var observer in observers)
        {
            try
            {
                await observer.OnSessionsRevokedInScopeAsync(request, result, completed, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "An identity event observer failed on the revoke-all event; the revoke is unaffected.");
            }
        }
    }
}
