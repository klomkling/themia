using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.Services;
using Themia.Modules.Identity.Tests.Fakes;
using Xunit;

namespace Themia.Modules.Identity.Tests.Services;

// coord #0254: one call that ends every live session of one scope, for incident response.
public class RefreshTokenServiceRevokeAllInScopeTests
{
    private static readonly TenantId Acme = new("acme");
    private static readonly TenantId Beta = new("beta");

    private readonly List<User> users = [];
    private readonly List<RefreshToken> tokens = [];
    private readonly FakeTimeProvider clock = new(DateTimeOffset.Parse("2026-12-01T10:00:00Z"));
    private readonly MemoryCache stampCache = new(new MemoryCacheOptions());
    private readonly RevokeObserver observer = new();
    private readonly Guid staff = Guid.NewGuid();

    private FakeRepository<RefreshToken>? lastTokens;

    private RefreshTokenService Service(TenantId? ambient)
    {
        lastTokens = new FakeRepository<RefreshToken>(tokens, t => t.Id) { AmbientTenant = ambient };
        return new RefreshTokenService(
            new FakeRepository<User>(users, u => u.Id) { AmbientTenant = ambient }, lastTokens,
            new FakeUnitOfWork(), clock, new IdentityModuleOptions(), NullLogger<RefreshTokenService>.Instance,
            new TenantContext(ambient), [observer], stampCache);
    }

    private User AddUser(TenantId? tenant)
    {
        var name = "u" + Guid.NewGuid().ToString("N")[..8];
        var u = new User { UserName = name, NormalizedUserName = name.ToUpperInvariant(), TenantId = tenant, IsActive = true };
        u.SetId(Guid.NewGuid());
        users.Add(u);
        return u;
    }

    private async Task<string> SignInAsync(User user) => (await Service(user.TenantId).IssueAsync(user.Id)).RawToken;

    private RevokeAllRequest Request(RevokeScope scope, StampRotation rotation = StampRotation.None, params Guid[] except) => new()
    {
        Reason = "incident S1", RequestedBy = staff, Scope = scope, ExceptUserIds = except, StampRotation = rotation,
    };

    private bool HasLiveToken(User user) => tokens.Any(t => t.UserId == user.Id && t.RevokedAt is null && t.ExpiresAt > clock.GetUtcNow());

    [Fact]
    public async Task RevokeAllInScope_ShouldEndEveryLiveSessionOfTheTenant_AndLeaveOtherTenantsAndPlatformUsers()
    {
        var a1 = AddUser(Acme);
        var a2 = AddUser(Acme);
        var b1 = AddUser(Beta);
        var root = AddUser(null);
        foreach (var u in new[] { a1, a2, b1, root })
        {
            await SignInAsync(u);
        }

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        Assert.Equal(new RevokeAllResult(2, 0), result);
        Assert.False(HasLiveToken(a1));
        Assert.False(HasLiveToken(a2));
        Assert.True(HasLiveToken(b1));
        Assert.True(HasLiveToken(root));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldCountARotatedSessionOnce()
    {
        var user = AddUser(Acme);
        var raw = await SignInAsync(user);
        for (var i = 0; i < 3; i++)
        {
            var rotated = await Service(Acme).ValidateAndRotateAsync(raw);
            Assert.True(rotated.TryGetSuccess(out _, out var next));
            raw = next.RawToken;
        }

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        Assert.Equal(1, result.SessionsRevoked);
        Assert.False(HasLiveToken(user));
        Assert.All(tokens.Where(t => t.UserId == user.Id), t => Assert.Null(t.SuccessorCiphertext));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldSpareExceptUsers_IncludingTheirStamp()
    {
        var kept = AddUser(Acme);
        var other = AddUser(Acme);
        await SignInAsync(kept);
        await SignInAsync(other);
        var keptStamp = kept.SecurityStamp;
        var otherStamp = other.SecurityStamp;

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant, StampRotation.Rotate, kept.Id));

        Assert.Equal(new RevokeAllResult(1, 1), result);
        Assert.True(HasLiveToken(kept));
        Assert.Equal(keptStamp, kept.SecurityStamp);
        Assert.False(HasLiveToken(other));
        Assert.NotEqual(otherStamp, other.SecurityStamp);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldRotateStampsAndEvictTheCache_OnlyWhenAsked()
    {
        var withRotation = AddUser(Acme);
        await SignInAsync(withRotation);
        var before = withRotation.SecurityStamp;
        stampCache.Set(SecurityStampCache.Key(withRotation.Id), before);

        await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));
        Assert.Equal(before, withRotation.SecurityStamp);
        Assert.True(stampCache.TryGetValue(SecurityStampCache.Key(withRotation.Id), out _));

        await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant, StampRotation.Rotate));
        Assert.NotEqual(before, withRotation.SecurityStamp);
        Assert.False(stampCache.TryGetValue(SecurityStampCache.Key(withRotation.Id), out _));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldNotTouchStampsOfOtherScopes_WhenRotating()
    {
        var tenantUser = AddUser(Acme);
        var otherTenantUser = AddUser(Beta);
        var platformUser = AddUser(null);
        var stamps = new[] { tenantUser, otherTenantUser, platformUser }.ToDictionary(u => u.Id, u => u.SecurityStamp);

        await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant, StampRotation.Rotate));

        Assert.NotEqual(stamps[tenantUser.Id], tenantUser.SecurityStamp);
        Assert.Equal(stamps[otherTenantUser.Id], otherTenantUser.SecurityStamp);
        Assert.Equal(stamps[platformUser.Id], platformUser.SecurityStamp);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldEndOnlyPlatformUsers_WhenScopeIsPlatform()
    {
        var root1 = AddUser(null);
        var root2 = AddUser(null);
        var tenantUser = AddUser(Acme);
        foreach (var u in new[] { root1, root2, tenantUser })
        {
            await SignInAsync(u);
        }

        var result = await Service(null).RevokeAllInScopeAsync(Request(RevokeScope.Platform, StampRotation.Rotate, root2.Id));

        Assert.Equal(new RevokeAllResult(1, 1), result);
        Assert.False(HasLiveToken(root1));
        Assert.True(HasLiveToken(root2));
        Assert.True(HasLiveToken(tenantUser));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldRefuse_WhenTheAmbientTenantDoesNotMatchTheScope()
    {
        AddUser(Acme);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(null).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.Platform)));
        Assert.Empty(observer.Events);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RevokeAllInScope_ShouldRefuseABlankReason(string reason)
    {
        var request = Request(RevokeScope.CurrentTenant) with { Reason = reason };

        await Assert.ThrowsAsync<ArgumentException>(() => Service(Acme).RevokeAllInScopeAsync(request));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldRefuseAnOverLongReason_AnEmptyRequester_AndAnUndefinedScope()
    {
        var sut = Service(Acme);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant) with { Reason = new string('x', 501) }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant) with { RequestedBy = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => sut.RevokeAllInScopeAsync(Request((RevokeScope)0)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant) with { ExceptUserIds = null! }));
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldReturnZero_WhenCalledAgainWithNoSignInBetween()
    {
        var user = AddUser(Acme);
        await SignInAsync(user);
        await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        var second = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        Assert.Equal(new RevokeAllResult(0, 0), second);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldIgnoreExpiredAndAlreadyRevokedSessions()
    {
        var expired = AddUser(Acme);
        var revoked = AddUser(Acme);
        await SignInAsync(expired);
        var revokedRaw = await SignInAsync(revoked);
        await Service(Acme).RevokeAsync(revokedRaw, allForUser: true);
        clock.Advance(new IdentityModuleOptions().RefreshTokenLifetime + TimeSpan.FromMinutes(1));

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        Assert.Equal(0, result.SessionsRevoked);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldCoverEveryUser_WhenThereAreSeveralPages()
    {
        const int total = 1_203;
        var all = Enumerable.Range(0, total).Select(_ => AddUser(Acme)).ToList();
        foreach (var u in all)
        {
            tokens.Add(LiveToken(u));
        }

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant, StampRotation.Rotate));

        Assert.Equal(new RevokeAllResult(total, total), result);
        Assert.DoesNotContain(tokens, t => t.RevokedAt is null);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldKeepEarlierPagesRevoked_AndFinishOnACallAfterAFailure()
    {
        const int total = 1_203;
        var all = Enumerable.Range(0, total).Select(_ => AddUser(Acme)).ToList();
        foreach (var u in all)
        {
            tokens.Add(LiveToken(u));
        }

        var sut = Service(Acme);
        var updates = 0;
        lastTokens!.BeforeUpdateWhere = _ =>
        {
            // Update 1 is page 1's revoke, 2 its settling pass (0 rows), 3 the first statement of page 2.
            if (++updates == 3)
            {
                throw new TimeoutException("page 2 failed");
            }
        };

        await Assert.ThrowsAsync<TimeoutException>(() => sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant)));

        var revokedAfterFailure = tokens.Count(t => t.RevokedAt is not null);
        Assert.InRange(revokedAfterFailure, 1, total - 1);
        var partial = Assert.Single(observer.Events);
        Assert.False(partial.Completed);
        Assert.Equal(revokedAfterFailure, partial.Result.SessionsRevoked);

        lastTokens.BeforeUpdateWhere = null;
        var resumed = await sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));

        Assert.Equal(total - revokedAfterFailure, resumed.SessionsRevoked);
        Assert.DoesNotContain(tokens, t => t.RevokedAt is null);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldFailClosed_WhenAUserLeavesTheScopeMidRun()
    {
        var all = Enumerable.Range(0, 1_203).Select(_ => AddUser(Acme)).ToList();
        foreach (var u in all)
        {
            tokens.Add(LiveToken(u));
        }

        var sut = Service(Acme);
        var updates = 0;
        lastTokens!.BeforeUpdateWhere = _ =>
        {
            if (++updates == 3)
            {
                users.RemoveAt(0); // offset paging would now skip a neighbour of the next page
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant)));

        Assert.False(Assert.Single(observer.Events).Completed);

        lastTokens.BeforeUpdateWhere = null;
        var resumed = await sut.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant));
        Assert.DoesNotContain(tokens.Where(t => users.Any(u => u.Id == t.UserId)), t => t.RevokedAt is null);
        Assert.True(resumed.SessionsRevoked >= 0);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldPropagateCancellationUnwrapped_AfterRaisingThePartialEvent()
    {
        AddUser(Acme);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant), cts.Token));

        Assert.False(Assert.Single(observer.Events).Completed);
    }

    [Fact]
    public async Task RevokeAllInScope_ShouldRaiseOneCompletedEventWithTheCounts_AndSurviveAThrowingObserver()
    {
        var user = AddUser(Acme);
        await SignInAsync(user);
        observer.Throw = true;

        var result = await Service(Acme).RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant, StampRotation.Rotate));

        var raised = Assert.Single(observer.Events);
        Assert.True(raised.Completed);
        Assert.Equal(result, raised.Result);
        Assert.Equal(staff, raised.Request.RequestedBy);
        Assert.Equal("incident S1", raised.Request.Reason);
    }

    [Fact]
    public async Task DefaultInterfaceMethod_ShouldThrowNotSupported_ForAnImplementationThatDoesNotOverrideIt()
    {
        IRefreshTokenService legacy = new LegacyRefreshTokenService();

        await Assert.ThrowsAsync<NotSupportedException>(() => legacy.RevokeAllInScopeAsync(Request(RevokeScope.CurrentTenant)));
    }

    private RefreshToken LiveToken(User user) => new()
    {
        Id = Guid.NewGuid(), UserId = user.Id, TokenHash = Guid.NewGuid().ToString("N"), FamilyId = Guid.NewGuid(),
        CreatedAt = clock.GetUtcNow(), ExpiresAt = clock.GetUtcNow().AddDays(7),
    };

    private sealed class RevokeObserver : IIdentityEventObserver
    {
        public List<(RevokeAllRequest Request, RevokeAllResult Result, bool Completed)> Events { get; } = [];

        public bool Throw { get; set; }

        public Task OnSessionsRevokedInScopeAsync(
            RevokeAllRequest request, RevokeAllResult result, bool completed, CancellationToken cancellationToken = default)
        {
            Events.Add((request, result, completed));
            return Throw ? throw new InvalidOperationException("observer failed") : Task.CompletedTask;
        }
    }

    private sealed class LegacyRefreshTokenService : IRefreshTokenService
    {
        public Task<RefreshIssue> IssueAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<RefreshValidationResult> ValidateAndRotateAsync(string rawToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<int> RevokeAsync(string rawToken, bool allForUser, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
