namespace Themia.Modules.Identity.Abstractions.Authentication;

/// <summary>Whose sessions <see cref="IRefreshTokenService.RevokeAllInScopeAsync"/> ends. There is no value for "every tenant":
/// a caller names exactly one scope, and the call refuses to run when the ambient tenant does not match it.</summary>
public enum RevokeScope
{
    /// <summary>The users of the ambient tenant. Requires an ambient tenant; platform users are not touched.</summary>
    CurrentTenant = 1,

    /// <summary>Platform users only (<c>TenantId</c> null). Requires that no tenant is ambient; no tenant's users are touched.</summary>
    Platform = 2,
}

/// <summary>Whether <see cref="IRefreshTokenService.RevokeAllInScopeAsync"/> also rotates each user's security stamp.</summary>
public enum StampRotation
{
    /// <summary>Only the refresh sessions end. Access tokens stay valid until they expire.</summary>
    None = 0,

    /// <summary>Also rotate the stamp, so an access token carrying the old stamp is rejected once the stamp cache window
    /// (<see cref="IdentityModuleOptions.SecurityStampCacheDuration"/>) has passed. Only effective where per-request stamp
    /// validation is on; it also voids pending stamp-bound links (password reset, email confirmation).</summary>
    Rotate = 1,
}

/// <summary>The input of <see cref="IRefreshTokenService.RevokeAllInScopeAsync"/>.</summary>
public sealed record RevokeAllRequest
{
    /// <summary>Why the sessions are ended; 1 to 500 characters, recorded in the event raised for the call. <b>Do not put personal
    /// data in it.</b></summary>
    public required string Reason { get; init; }

    /// <summary>The user who ordered the revoke, for the audit trail. Not an authorization check: the app gates the endpoint.</summary>
    public required Guid RequestedBy { get; init; }

    /// <summary>Whose users are covered.</summary>
    public required RevokeScope Scope { get; init; }

    /// <summary>Users whose sessions and stamps are left alone (the acting staff). May be large; it is applied in memory.</summary>
    public IReadOnlyCollection<Guid> ExceptUserIds { get; init; } = [];

    /// <summary>Whether to also cut access tokens through the security stamp. Defaults to <see cref="StampRotation.None"/>.</summary>
    public StampRotation StampRotation { get; init; } = StampRotation.None;
}

/// <summary>What <see cref="IRefreshTokenService.RevokeAllInScopeAsync"/> did.</summary>
/// <param name="SessionsRevoked">Live sessions (refresh families whose newest token was neither consumed, revoked nor expired) at the
/// moment their page was processed. A session is counted once, however many times its token rotated.</param>
/// <param name="StampsRotated">Users whose security stamp was rotated; always 0 for <see cref="StampRotation.None"/>.</param>
public sealed record RevokeAllResult(int SessionsRevoked, int StampsRotated);
