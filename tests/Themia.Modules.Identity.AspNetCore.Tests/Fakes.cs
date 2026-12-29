using System.Security.Claims;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;

namespace Themia.Modules.Identity.AspNetCore.Tests;

internal sealed class FakeUserService : IUserService, IPlatformUserReader
{
    public PasswordVerificationResult VerifyResult { get; set; } = PasswordVerificationResult.Success;
    public User? UserToReturn { get; set; }

    /// <summary>Returned by <see cref="FindByEmailAsync"/>. Null by default so an existing test that sets
    /// only <see cref="UserToReturn"/> resolves by username alone — the pre-multi-identifier behaviour.</summary>
    public User? EmailUserToReturn { get; set; }

    /// <summary>Returned by <see cref="FindByPhoneAsync"/>. Null by default, as above.</summary>
    public User? PhoneUserToReturn { get; set; }
    public int VerifyCalls { get; private set; }

    /// <summary>The user name the flow actually verified against — proves the lockout state machine is
    /// keyed on the account rather than on whichever identifier the caller happened to type.</summary>
    public string? VerifiedUserName { get; private set; }

    public int FindByUserNameCalls { get; private set; }

    public int FindByEmailCalls { get; private set; }

    public int FindByPhoneCalls { get; private set; }

    public Task<PasswordVerificationResult> VerifyPasswordAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        VerifyCalls++;
        VerifiedUserName = userName;
        return Task.FromResult(VerifyResult);
    }

    public Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
    {
        FindByUserNameCalls++;
        return Task.FromResult(UserToReturn);
    }

    /// <summary>The ambient tenant when <see cref="FindByIdAsync"/> ran: which scope a flow looked the user up in.</summary>
    public Themia.Framework.Core.Abstractions.Tenancy.TenantId? TenantSeenOnFindById { get; private set; }

    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        TenantSeenOnFindById = Themia.Framework.Core.Abstractions.Tenancy.TenantContextAccessor.CurrentTenantId;
        // Like the store: the account whose id was asked for, however it was resolved at the start of the flow.
        return Task.FromResult(new[] { UserToReturn, EmailUserToReturn, PhoneUserToReturn }.FirstOrDefault(u => u is not null && u.Id == id) ?? UserToReturn);
    }

    /// <summary>Like the store's platform-scope read: only a tenant-less account, whatever the ambient tenant.</summary>
    public Task<User?> FindPlatformUserByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(new[] { UserToReturn, EmailUserToReturn, PhoneUserToReturn }.FirstOrDefault(u => u is { TenantId: null } && u.Id == id));

    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        FindByEmailCalls++;
        return Task.FromResult(EmailUserToReturn);
    }

    public Task<User?> FindByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default)
    {
        FindByPhoneCalls++;
        return Task.FromResult(PhoneUserToReturn);
    }
    public Task<UserMutationResult> SetEmailAsync(Guid userId, string? email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> ConfirmEmailAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> SetPhoneNumberAsync(Guid userId, string? phoneNumber, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> ConfirmPhoneNumberAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserCreationResult> CreateAsync(string userName, string password, string? email = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserCreationResult> CreateExternalUserAsync(string userName, string? email, bool emailVerified, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> RenameAsync(Guid userId, string userName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<UserMutationResult> DeleteAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

internal sealed class FakeClaimsPrincipalFactory : IClaimsPrincipalFactory
{
    /// <summary>The ambient tenant at the moment the principal was built: proves which scope a flow ran it in.</summary>
    public Themia.Framework.Core.Abstractions.Tenancy.TenantId? TenantSeen { get; private set; }

    public bool Called { get; private set; }

    /// <summary>The user the last principal was built from: which copy of the account a flow minted the session from.</summary>
    public User? LastUser { get; private set; }

    /// <summary>Claims added to every principal built, e.g. one an app later replaces.</summary>
    public List<Claim> ExtraClaims { get; } = [];

    /// <summary>When set, <see cref="CreateAsync"/> honours its token like the real factory's DB reads do.</summary>
    public bool HonourCancellation { get; set; }

    public Task<ClaimsPrincipal> CreateAsync(User user, string authenticationType, CancellationToken cancellationToken = default)
    {
        if (HonourCancellation) cancellationToken.ThrowIfCancellationRequested();
        Called = true;
        LastUser = user;
        TenantSeen = Themia.Framework.Core.Abstractions.Tenancy.TenantContextAccessor.CurrentTenantId;
        return Task.FromResult(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), .. ExtraClaims], authenticationType)));
    }
}

internal sealed class FakeAccessTokenService(TimeProvider? clock = null) : IAccessTokenService
{
    public int IssueCalls { get; private set; }

    /// <summary>When set, <see cref="Issue"/> throws after counting the call.</summary>
    public bool ThrowOnIssue { get; set; }

    /// <summary>The principal of the last <see cref="Issue"/> call.</summary>
    public ClaimsPrincipal? LastPrincipal { get; private set; }

    public AccessToken Issue(ClaimsPrincipal principal)
    {
        IssueCalls++;
        LastPrincipal = principal;
        if (ThrowOnIssue) throw new InvalidOperationException("signing failed");
        return new("access-jwt", (clock ?? TimeProvider.System).GetUtcNow().AddMinutes(15));
    }
}

internal sealed class FakeRefreshTokenService : IRefreshTokenService
{
    public int IssueCalls { get; private set; }
    public RefreshValidationResult RotateResult { get; set; }
    public int RevokeCalls { get; private set; }
    public bool LastRevokeAllForUser { get; private set; }

    /// <summary>Returned by <see cref="ResolveOwnerAsync"/>. Null by default, matching the interface's
    /// default (an unresolvable token).</summary>
    public Guid? OwnerId { get; set; }

    /// <summary>How many times <see cref="ResolveOwnerAsync"/> was called — lets a test prove the
    /// Invalid path does NOT pay for an owner lookup (only ReuseDetected should).</summary>
    public int ResolveOwnerCalls { get; private set; }

    /// <summary>When set, <see cref="ResolveOwnerAsync"/> throws — proves a failed attribution lookup
    /// cannot turn a refresh rejection into a 500.</summary>
    public bool ThrowOnResolveOwner { get; set; }

    /// <summary>When set, <see cref="ResolveOwnerAsync"/> throws <see cref="OperationCanceledException"/>
    /// instead — the shape a client disconnect during logout actually takes. Kept distinct from
    /// <see cref="ThrowOnResolveOwner"/> so a test can say which of the two it means.</summary>
    public bool CancelOnResolveOwner { get; set; }

    /// <summary>The family id handed out by the last <see cref="IssueAsync"/>.</summary>
    public Guid LastFamilyId { get; private set; }

    /// <summary>(user, family) pairs that <see cref="IsSessionLiveAsync"/> reports as live.</summary>
    public HashSet<(Guid UserId, Guid FamilyId)> LiveSessions { get; } = [];

    /// <summary>When set, <see cref="RevokeAsync"/> throws.</summary>
    public bool ThrowOnRevoke { get; set; }

    /// <summary>The token passed to the last <see cref="RevokeAsync"/>.</summary>
    public CancellationToken LastRevokeToken { get; private set; }

    public Task<bool> IsSessionLiveAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(LiveSessions.Contains((userId, familyId)));

    /// <summary>(user, family) pairs that only <see cref="IsSessionLiveForRotationAsync"/> reports as live: the owner a rotation
    /// resolved in any tenant, which the ambient-only <see cref="IsSessionLiveAsync"/> cannot see.</summary>
    public HashSet<(Guid UserId, Guid FamilyId)> RotationLiveSessions { get; } = [];

    public Task<bool> IsSessionLiveForRotationAsync(Guid userId, Guid familyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(LiveSessions.Contains((userId, familyId)) || RotationLiveSessions.Contains((userId, familyId)));

    public Task<RefreshIssue> IssueAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        IssueCalls++;
        LastFamilyId = Guid.NewGuid();
        return Task.FromResult(new RefreshIssue("refresh-raw", DateTimeOffset.UtcNow.AddDays(14), LastFamilyId));
    }

    /// <summary>Runs inside <see cref="ValidateAndRotateAsync"/> just before it returns: where a real client
    /// abort lands once the rotation is decided (cancel the request's source here).</summary>
    public Action? OnRotated { get; set; }

    /// <summary>When set, <see cref="ResolveOwnerAsync"/> honours its token like the real store does.</summary>
    public bool HonourCancellationOnResolveOwner { get; set; }

    /// <summary>When set, <see cref="RevokeAsync"/> honours its token like the real store does.</summary>
    public bool HonourCancellationOnRevoke { get; set; }

    /// <summary>How many revokes had already run when <see cref="ResolveOwnerAsync"/> was last called: proves the
    /// revoke precedes attribution.</summary>
    public int RevokeCallsWhenOwnerLookedUp { get; private set; }

    public Task<RefreshValidationResult> ValidateAndRotateAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        OnRotated?.Invoke();
        return Task.FromResult(RotateResult);
    }

    /// <summary>The tenant <see cref="FindOwnerAsync"/> reports for <see cref="OwnerId"/>.</summary>
    public Themia.Framework.Core.Abstractions.Tenancy.TenantId? OwnerTenant { get; set; }

    public async Task<RefreshTokenOwner?> FindOwnerAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        var id = await ResolveOwnerAsync(rawToken, cancellationToken);
        return id is null ? null : new RefreshTokenOwner(id.Value, OwnerTenant);
    }

    /// <summary>When set, <see cref="ResolveOwnerAsync"/> waits on its token (a stalled lookup).</summary>
    public bool HangResolveOwner { get; set; }

    public async Task<Guid?> ResolveOwnerAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        ResolveOwnerCalls++;
        RevokeCallsWhenOwnerLookedUp = RevokeCalls;
        if (HangResolveOwner) await Task.Delay(Timeout.Infinite, cancellationToken);
        if (HonourCancellationOnResolveOwner) cancellationToken.ThrowIfCancellationRequested();
        if (CancelOnResolveOwner)
        {
            throw new OperationCanceledException("owner lookup cancelled");
        }
        if (ThrowOnResolveOwner)
        {
            throw new InvalidOperationException("owner lookup failure");
        }
        return OwnerId;
    }

    /// <summary>What <see cref="RevokeAsync"/> reports: how many tokens it revoked. 1 by default, the common case.</summary>
    public int RevokeResult { get; set; } = 1;

    public Task<int> RevokeAsync(string rawToken, bool allForUser, CancellationToken cancellationToken = default)
    {
        RevokeCalls++;
        LastRevokeAllForUser = allForUser;
        LastRevokeToken = cancellationToken;
        if (HonourCancellationOnRevoke) cancellationToken.ThrowIfCancellationRequested();
        if (ThrowOnRevoke) throw new InvalidOperationException("revoke failed");
        return Task.FromResult(RevokeResult);
    }

    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        RevokeCalls++;
        LastRevokeAllForUser = true;
        return Task.FromResult(0);
    }
}

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public int HashCalls { get; private set; }
    public string Hash(string password) { HashCalls++; return "hash"; }
    public bool Verify(string encodedHash, string password) => true;
    public bool NeedsRehash(string encodedHash) => false;
}

internal sealed class RecordingHooks : Themia.Modules.Identity.AspNetCore.Authentication.AuthenticationHooksBase
{
    public bool DenyBeforeLogin { get; set; }
    public bool DenyOnSucceeded { get; set; }
    public bool DenyBeforeRefresh { get; set; }
    public List<string> Calls { get; } = [];
    public LoginFailureReason? FailedReason { get; private set; }
    public bool SucceededRanBeforeIssue { get; set; }
    public FakeRefreshTokenService? Refresh { get; set; }

    public override Task OnBeforeLoginAsync(BeforeLoginContext context, CancellationToken cancellationToken = default)
    {
        Calls.Add("before-login");
        if (DenyBeforeLogin) context.Deny("blocked");
        return Task.CompletedTask;
    }

    /// <summary>Runs inside <see cref="OnLoginSucceededAsync"/>: where a real client abort lands during the hooks.</summary>
    public Action? OnSucceededHook { get; set; }

    public override Task OnLoginSucceededAsync(LoginSucceededContext context, CancellationToken cancellationToken = default)
    {
        Calls.Add("login-succeeded");
        OnSucceededHook?.Invoke();
        if (Refresh is not null) SucceededRanBeforeIssue = Refresh.IssueCalls == 0;
        if (DenyOnSucceeded) context.Deny("gated");
        return Task.CompletedTask;
    }

    /// <summary>When set, <see cref="OnLoginFailedAsync"/> honours its token.</summary>
    public bool HonourCancellationOnLoginFailed { get; set; }

    public override Task OnLoginFailedAsync(LoginFailedContext context, CancellationToken cancellationToken = default)
    {
        if (HonourCancellationOnLoginFailed) cancellationToken.ThrowIfCancellationRequested();
        Calls.Add("login-failed");
        FailedReason = context.Reason;
        return Task.CompletedTask;
    }

    /// <summary>When set, <see cref="OnLogoutAsync"/> honours its token.</summary>
    public bool HonourCancellationOnLogout { get; set; }

    public override Task OnLogoutAsync(LogoutContext context, CancellationToken cancellationToken = default)
    {
        if (HonourCancellationOnLogout) cancellationToken.ThrowIfCancellationRequested();
        Calls.Add("logout");
        return Task.CompletedTask;
    }

    public override Task OnBeforeRefreshAsync(BeforeRefreshContext context, CancellationToken cancellationToken = default)
    {
        Calls.Add("before-refresh");
        if (DenyBeforeRefresh) context.Deny();
        return Task.CompletedTask;
    }

    public bool DenyRefreshSucceeded { get; set; }

    /// <summary>When set, <see cref="OnRefreshSucceededAsync"/> honours its token.</summary>
    public bool HonourCancellationOnRefreshSucceeded { get; set; }

    public override Task OnRefreshSucceededAsync(RefreshSucceededContext context, CancellationToken cancellationToken = default)
    {
        if (HonourCancellationOnRefreshSucceeded) cancellationToken.ThrowIfCancellationRequested();
        Calls.Add("refresh-succeeded");
        if (DenyRefreshSucceeded) context.Deny("blocked-after-refresh");
        return Task.CompletedTask;
    }
}

/// <summary>Records every <see cref="IIdentityEventObserver"/> invocation by method name, plus the last
/// arguments seen for each — enough for the coverage theory (which event fired) and the targeted
/// assertions (rotationCommitted, wasCreated/wasLinked, userId).</summary>
internal sealed class RecordingObserver : IIdentityEventObserver
{
    public List<string> Calls { get; } = [];

    public (string? UserName, string? DenialReason, bool RotationCommitted)? LastRefreshDenied { get; private set; }
    public (Guid? UserId, RefreshOutcome Outcome)? LastRefreshFailed { get; private set; }
    public (Guid? UserId, bool AllSessions)? LastLogout { get; private set; }
    public (Guid UserId, UserMutation Mutation)? LastUserMutated { get; private set; }
    public (Guid UserId, DateTimeOffset LockoutEnd)? LastLockedOut { get; private set; }

    public Task OnLoginSucceededAsync(Guid userId, string userName, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnLoginSucceededAsync));
        return Task.CompletedTask;
    }

    public List<(Guid UserId, string Channel, Guid SessionId)> SessionsIssued { get; } = [];

    public bool ThrowOnSessionIssued { get; set; }

    public Task OnSessionIssuedAsync(Guid userId, string channel, Guid sessionId, CancellationToken cancellationToken = default)
    {
        SessionsIssued.Add((userId, channel, sessionId));
        return ThrowOnSessionIssued ? throw new InvalidOperationException("audit failed") : Task.CompletedTask;
    }

    public Task OnExternalLoginSucceededAsync(Guid userId, string provider, bool wasCreated, bool wasLinked, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnExternalLoginSucceededAsync));
        return Task.CompletedTask;
    }

    public Task OnRefreshReplayedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnRefreshReplayedAsync));
        return Task.CompletedTask;
    }

    public Task OnLoginFailedAsync(string userName, LoginFailureReason reason, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnLoginFailedAsync));
        return Task.CompletedTask;
    }

    public Task OnLoginDeniedAsync(string userName, string? denialReason, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnLoginDeniedAsync));
        return Task.CompletedTask;
    }

    public Task OnRefreshSucceededAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnRefreshSucceededAsync));
        return Task.CompletedTask;
    }

    public Task OnRefreshDeniedAsync(string? userName, string? denialReason, bool rotationCommitted, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnRefreshDeniedAsync));
        LastRefreshDenied = (userName, denialReason, rotationCommitted);
        return Task.CompletedTask;
    }

    public Task OnRefreshFailedAsync(Guid? userId, RefreshOutcome outcome, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnRefreshFailedAsync));
        LastRefreshFailed = (userId, outcome);
        return Task.CompletedTask;
    }

    public Task OnLogoutAsync(Guid? userId, bool allSessions, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnLogoutAsync));
        LastLogout = (userId, allSessions);
        return Task.CompletedTask;
    }

    public Task OnLockedOutAsync(Guid userId, DateTimeOffset lockoutEnd, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnLockedOutAsync));
        LastLockedOut = (userId, lockoutEnd);
        return Task.CompletedTask;
    }

    public Task OnUserMutatedAsync(Guid userId, UserMutation mutation, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(OnUserMutatedAsync));
        LastUserMutated = (userId, mutation);
        return Task.CompletedTask;
    }
}

/// <summary>An observer where every method throws, to prove a throwing observer cannot change the flow it
/// observes.</summary>
internal sealed class ThrowingObserver : IIdentityEventObserver
{
    /// <summary>When set, every method throws <see cref="OperationCanceledException"/> instead of
    /// <see cref="InvalidOperationException"/> — proving the fan-out swallows a cancelled observer write
    /// (e.g. a client disconnect) exactly like any other observer failure, rather than letting it fault an
    /// already-decided login/refresh/logout outcome.</summary>
    public bool ThrowOperationCanceled { get; set; }

    private Task Throw()
    {
        if (ThrowOperationCanceled)
        {
            throw new OperationCanceledException("observer cancelled");
        }

        throw new InvalidOperationException("observer failure");
    }

    public Task OnLoginSucceededAsync(Guid userId, string userName, CancellationToken cancellationToken = default) => Throw();
    public Task OnLoginFailedAsync(string userName, LoginFailureReason reason, CancellationToken cancellationToken = default) => Throw();
    public Task OnLoginDeniedAsync(string userName, string? denialReason, CancellationToken cancellationToken = default) => Throw();
    public Task OnRefreshSucceededAsync(Guid userId, CancellationToken cancellationToken = default) => Throw();
    public Task OnRefreshDeniedAsync(string? userName, string? denialReason, bool rotationCommitted, CancellationToken cancellationToken = default) => Throw();
    public Task OnRefreshFailedAsync(Guid? userId, RefreshOutcome outcome, CancellationToken cancellationToken = default) => Throw();
    public Task OnLogoutAsync(Guid? userId, bool allSessions, CancellationToken cancellationToken = default) => Throw();
    public Task OnLockedOutAsync(Guid userId, DateTimeOffset lockoutEnd, CancellationToken cancellationToken = default) => Throw();
    public Task OnUserMutatedAsync(Guid userId, UserMutation mutation, CancellationToken cancellationToken = default) => Throw();
}

/// <summary>The account as the store holds it after a sign-in hook changed it: same id and tenant, a rotated security stamp.</summary>
internal static class ReloadedUser
{
    public static User After(User before, bool isActive = true)
    {
        var after = new User
        {
            UserName = before.UserName, TenantId = before.TenantId, IsActive = isActive, PhoneNumber = before.PhoneNumber,
            NormalizedPhoneNumber = before.NormalizedPhoneNumber, PhoneNumberConfirmed = before.PhoneNumberConfirmed,
            SecurityStamp = Guid.NewGuid().ToString("N"),
        };
        after.SetId(before.Id);
        return after;
    }
}
