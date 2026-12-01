using Themia.Modules.Identity.Abstractions.Entities;

namespace Themia.Modules.Identity.Abstractions.Authentication;

/// <summary>The outcome of validating + rotating a refresh token.</summary>
public enum RefreshOutcome
{
    /// <summary>Rotated; a successor was issued.</summary>
    Success,

    /// <summary>Unknown, expired, or owner not in scope.</summary>
    Invalid,

    /// <summary>A consumed/revoked token was replayed; the family was revoked.</summary>
    ReuseDetected,

    /// <summary>A just-rotated token was presented again within <see cref="IdentityModuleOptions.RefreshReuseGrace"/> and got the same
    /// successor it already produced. Nothing was rotated again and nothing was revoked; treat it as a success.</summary>
    ReplayedWithinGrace,
}

/// <summary>A newly issued refresh token. The raw value is returned exactly once.</summary>
/// <param name="RawToken">The opaque raw token (never persisted).</param>
/// <param name="ExpiresAt">Absolute expiry.</param>
/// <param name="FamilyId">The rotation family.</param>
public readonly record struct RefreshIssue(string RawToken, DateTimeOffset ExpiresAt, Guid FamilyId);

/// <summary>The result of <see cref="IRefreshTokenService.ValidateAndRotateAsync"/>.</summary>
public readonly record struct RefreshValidationResult
{
    private RefreshValidationResult(RefreshOutcome outcome, User? user, RefreshIssue? replacement)
    {
        Outcome = outcome;
        User = user;
        Replacement = replacement;
    }

    /// <summary>The outcome.</summary>
    public RefreshOutcome Outcome { get; }

    /// <summary>The resolved owning user on success; otherwise null.</summary>
    public User? User { get; }

    /// <summary>The successor refresh token on success; otherwise null.</summary>
    public RefreshIssue? Replacement { get; }

    /// <summary>Gets the resolved user and successor token when the rotation succeeded.</summary>
    /// <param name="user">The resolved owning user, when this returns <see langword="true"/>.</param>
    /// <param name="replacement">The successor refresh token, when this returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> if the rotation succeeded.</returns>
    public bool TryGetSuccess([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out User? user, out RefreshIssue replacement)
    {
        user = User;
        replacement = Replacement ?? default;
        return IsSuccess;
    }

    /// <summary>Whether a successor was returned: a rotation, or a replay inside the reuse grace.</summary>
    public bool IsSuccess => Outcome is RefreshOutcome.Success or RefreshOutcome.ReplayedWithinGrace;

    /// <summary>Creates a success result.</summary>
    public static RefreshValidationResult Success(User user, RefreshIssue replacement) =>
        new(RefreshOutcome.Success, user, replacement);

    /// <summary>Creates a result for a replay within the reuse grace, carrying the successor the first request already got.</summary>
    public static RefreshValidationResult ReplayedWithinGrace(User user, RefreshIssue replacement) =>
        new(RefreshOutcome.ReplayedWithinGrace, user, replacement);

    /// <summary>Creates an invalid result.</summary>
    public static RefreshValidationResult Invalid() => new(RefreshOutcome.Invalid, null, null);

    /// <summary>Creates a reuse-detected result.</summary>
    public static RefreshValidationResult ReuseDetected() => new(RefreshOutcome.ReuseDetected, null, null);
}

/// <summary>The user a refresh token belongs to and the tenant that user lives in.</summary>
/// <param name="UserId">The owner.</param>
/// <param name="TenantId">The owner's tenant; <see langword="null"/> for a platform user when <paramref name="TenantKnown"/> is
/// <see langword="true"/>.</param>
/// <param name="TenantKnown"><see langword="false"/> when the implementation could name the owner but not the tenant (the
/// default <see cref="IRefreshTokenService.FindOwnerAsync"/>, which only knows <see cref="IRefreshTokenService.ResolveOwnerAsync"/>);
/// callers then keep the caller's tenant scope instead of switching to <paramref name="TenantId"/>.</param>
public sealed record RefreshTokenOwner(Guid UserId, Themia.Framework.Core.Abstractions.Tenancy.TenantId? TenantId, bool TenantKnown = true);

/// <summary>Issues, rotates, and revokes refresh tokens. Issuing, <c>RevokeAllForUserAsync</c> and the
/// user-id based operations resolve the user in the caller's ambient tenant (else genuine platform) scope. A
/// presented token is itself the proof of its owner: <c>ValidateAndRotateAsync</c>, <c>RevokeAsync</c>,
/// <c>ResolveOwnerAsync</c> and <c>FindOwnerAsync</c> find the owner in whatever tenant it belongs to, whatever
/// the caller's scope, so a refresh with no JWT works under a claims-only tenant strategy. A token can only ever
/// act as its own user in its own tenant.</summary>
public interface IRefreshTokenService
{
    /// <summary>Issues a new refresh token for a user, always starting a new rotation family.</summary>
    /// <param name="userId">The owning user id (must resolve in scope).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The issued token (raw value returned once).</returns>
    Task<RefreshIssue> IssueAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Validates a presented raw token and, on success, consumes it and issues a successor in
    /// the same family. A replayed consumed/revoked token revokes the entire family.</summary>
    /// <param name="rawToken">The presented raw refresh token.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The validation result.</returns>
    Task<RefreshValidationResult> ValidateAndRotateAsync(string rawToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the presented token's family, or all non-expired tokens for its owner. The token is the proof:
    /// the owner is found in whatever tenant it belongs to, independent of the caller's tenant scope.
    /// </summary>
    /// <param name="rawToken">The presented raw refresh token.</param>
    /// <param name="allForUser">When true, revoke every non-expired token for the owner.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>How many tokens were revoked. 0 means nothing changed: the token is unknown, its owner is
    /// gone, or its family was already revoked. Do not report a logout as done on 0.</returns>
    Task<int> RevokeAsync(string rawToken, bool allForUser, CancellationToken cancellationToken = default);

    /// <summary>Revokes every active refresh token a user holds, without needing one of them in hand.</summary>
    /// <param name="userId">The owning user (must resolve in scope).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>How many tokens were revoked; 0 when the user does not resolve in scope.</returns>
    /// <remarks>
    /// For the moments a caller has no token to present — after unlinking a compromised external identity,
    /// on an administrator's "sign out everywhere". Sessions are not tagged by the identity that opened
    /// them, so this is the only way to end the one a compromised identity holds.
    /// <para>
    /// No default implementation, unlike <see cref="ResolveOwnerAsync"/>. A default that did nothing would
    /// let a caller believe every session had ended while all of them stayed valid; a custom implementation
    /// that cannot revoke should fail to compile rather than fail silently.
    /// </para>
    /// </remarks>
    Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Ends every live session of every user in one scope, for incident response ("sign everyone out").</summary>
    /// <param name="request">Who is covered, who is spared, and whether access tokens are cut too.</param>
    /// <param name="cancellationToken">A cancellation token, honoured between pages; a page already started is finished.</param>
    /// <returns>The totals over all pages.</returns>
    /// <exception cref="ArgumentException">The request is invalid (blank or over-long reason, empty requester, undefined enum).</exception>
    /// <exception cref="InvalidOperationException">The ambient tenant does not match <see cref="RevokeAllRequest.Scope"/>.</exception>
    /// <remarks>
    /// <para>
    /// <b>Performs no caller authorization</b>: the adopter must gate the endpoint that exposes it. <see cref="RevokeScope.Platform"/>
    /// ends every platform user's session, platform administrators included.
    /// </para>
    /// <para>
    /// Works in pages of at most 500 users (the users are read in scope, so a token of another tenant is never named), each page
    /// committed on its own: revoke, then rotate stamps if asked, then evict the stamp cache. It is resumable and idempotent. When a
    /// page fails, the earlier pages stay revoked; call it again to finish (an already-ended session is not touched twice, and a
    /// session opened since is ended too). The failure propagates as it is (cancellation as <see cref="OperationCanceledException"/>),
    /// after one <see cref="IIdentityEventObserver.OnSessionsRevokedInScopeAsync"/> carrying the partial counts.
    /// </para>
    /// <para>
    /// <b>Must not be called inside an open transaction</b>: a transaction would roll back the earlier pages on a later failure and
    /// hold row locks on every user and token for the whole run. Commit your own audit row first. If the number of users in scope changes during the run (a user deleted or moved), it throws <see cref="InvalidOperationException"/> after the pages done, because paging may have skipped someone; call it again. The check compares user counts, so one user
    /// deleted and another created during the run is not detected, and a user created behind the cursor is not covered. Users in
    /// <see cref="RevokeAllRequest.ExceptUserIds"/> also keep their stamps. The default implementation throws <see cref="NotSupportedException"/>, so a custom implementation written
    /// before this method existed keeps compiling and fails loudly instead of ending nothing.
    /// </para>
    /// </remarks>
    Task<RevokeAllResult> RevokeAllInScopeAsync(RevokeAllRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException($"{GetType().Name} does not implement {nameof(RevokeAllInScopeAsync)}.");

    /// <summary>Whether <paramref name="familyId"/> is a live session of <paramref name="userId"/>: a refresh family with a token that
    /// is neither revoked nor expired, for that user, in the caller's tenant scope.</summary>
    /// <param name="userId">The owning user (must resolve in scope).</param>
    /// <param name="familyId">The session id (the refresh family id, as carried in the <c>sid</c> claim).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns><see langword="true"/> only for a live session of that user; false for an unknown, revoked, expired or
    /// foreign family, and when the user does not resolve in scope.</returns>
    /// <remarks>Default implementation returns <see langword="false"/> (fail closed), so an existing custom
    /// <see cref="IRefreshTokenService"/> keeps compiling and <see cref="IAuthTokenIssuer.RenewSessionAsync"/> simply refuses until it
    /// implements this.</remarks>
    Task<bool> IsSessionLiveAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <summary>Whether <paramref name="familyId"/> is still a live session of <paramref name="userId"/> right after
    /// <see cref="ValidateAndRotateAsync"/> rotated it, resolving the owner in ANY tenant: a refresh that carries no JWT runs in a scope with
    /// no tenant, where the ambient-only <see cref="IsSessionLiveAsync"/> cannot see a tenant user.</summary>
    /// <param name="userId">The owner the rotation resolved from the refresh-token hash match, never a caller-supplied id.</param>
    /// <param name="familyId">The family the rotation just continued.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns><see langword="true"/> only for a live session of that user (not revoked, not expired, bound to the user's current
    /// security stamp, user not deleted); a bool and nothing else, so it reveals nothing about a user beyond that.</returns>
    /// <remarks>
    /// <para>For the authentication flow after a refresh-hash match ONLY. It skips the tenant filter, so it must never be called with a user id
    /// the caller supplied (a request body, a claim, a route value); use <see cref="IsSessionLiveAsync"/> for those.</para>
    /// <para>Default implementation calls <see cref="IsSessionLiveAsync"/>, so an existing custom <see cref="IRefreshTokenService"/> keeps
    /// compiling and behaves as before (ambient scope); override it to resolve the owner in any tenant.</para>
    /// </remarks>
    Task<bool> IsSessionLiveForRotationAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default) =>
        IsSessionLiveAsync(userId, familyId, cancellationToken);

    /// <summary>Resolves the id of the user who owns a presented raw token, without consuming, rotating,
    /// or revoking it. Used to attribute an audit event (e.g. logout) to a user before the token is
    /// acted upon.</summary>
    /// <param name="rawToken">The presented raw refresh token.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The owning user's id, or <see langword="null"/> when the token does not resolve to a
    /// user in scope.</returns>
    /// <remarks>Default implementation returns <see langword="null"/>, so an existing custom
    /// <see cref="IRefreshTokenService"/> implementation keeps compiling without change — it simply
    /// does not attribute a user id to <see cref="LogoutContext"/> until it implements this method.</remarks>
    Task<Guid?> ResolveOwnerAsync(string rawToken, CancellationToken cancellationToken = default) =>
        Task.FromResult<Guid?>(null);

    /// <summary>
    /// Like <see cref="ResolveOwnerAsync"/>, but also reports the owner's tenant, so a caller can run what
    /// follows (logout hooks, audit) in that tenant's scope. The token is the proof; the lookup ignores the
    /// caller's tenant scope.
    /// </summary>
    /// <param name="rawToken">The presented raw refresh token.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The owner, or <see langword="null"/> when the token is unknown or its owner is gone.</returns>
    /// <remarks>The default implementation answers from <see cref="ResolveOwnerAsync"/> with
    /// <see cref="RefreshTokenOwner.TenantKnown"/> <see langword="false"/>, so an existing custom implementation keeps
    /// compiling and is looked up once; the logout hooks then run in the caller's scope.</remarks>
    async Task<RefreshTokenOwner?> FindOwnerAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        var userId = await ResolveOwnerAsync(rawToken, cancellationToken).ConfigureAwait(false);
        return userId is null ? null : new RefreshTokenOwner(userId.Value, null, TenantKnown: false);
    }
}
