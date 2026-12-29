using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Auditing;
using Themia.Framework.Data.Abstractions.Exceptions;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.DependencyInjection;
using Xunit;

namespace Themia.Modules.Identity.IntegrationTests;

/// <summary>Stub audit user so created_by/modified_by are observable in integration tests (no HttpContext).</summary>
file sealed class StubCurrentUserAccessor(string? userId) : ICurrentUserAccessor
{
    public string? UserId { get; } = userId;
}

file sealed class CapturingLoggerProvider : Microsoft.Extensions.Logging.ILoggerProvider
{
    private readonly ConcurrentQueue<string> messages = new();

    public IReadOnlyCollection<string> Messages => messages;

    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new Capture(messages);

    public void Dispose()
    {
    }

    private sealed class Capture(ConcurrentQueue<string> sink) : Microsoft.Extensions.Logging.ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            sink.Enqueue(formatter(state, exception));
            if (exception is not null)
            {
                sink.Enqueue(exception.ToString());
            }
        }
    }
}

file sealed class WhereSpec<T> : Themia.Framework.Data.Abstractions.Specifications.Specification<T>
{
    public WhereSpec(System.Linq.Expressions.Expression<Func<T, bool>> predicate) => Where(predicate);
}

public abstract class IdentityStoreConformanceTests
{
    /// <summary>Wires the peer-specific data layer (EF or Dapper) against the test connection string.</summary>
    protected abstract void ConfigurePeer(IServiceCollection services, IConfiguration configuration);

    /// <summary>
    /// Registers Identity through the engine package matching <see cref="ConfigurePeer"/>. Deliberately not
    /// a shared call to the core AddThemiaIdentityCore: since the engine split (coord #0058) the core
    /// registers nothing engine-specific, so a Dapper suite that called it would run against unmapped
    /// tables — which is precisely the mistake an adopter can make, so the suite makes it the same way an
    /// adopter would have to avoid it.
    /// </summary>
    protected abstract void RegisterIdentity(IServiceCollection services, Action<IdentityModuleOptions> configure);

    /// <summary>Truncates the identity tables between tests.</summary>
    protected abstract Task ResetAsync();

    /// <summary>Every value of every text-like column of every table in the identity schema, from the concrete class's fixture.</summary>
    protected abstract Task<IReadOnlyList<string>> ReadAllTextAsync();

    /// <summary>The test connection string from the concrete class's fixture.</summary>
    protected abstract string ConnectionString { get; }

    protected sealed record Scope(ServiceProvider Provider, AsyncServiceScope Inner) : IAsyncDisposable
    {
        public IUserService Users => Inner.ServiceProvider.GetRequiredService<IUserService>();
        public IUserPasswordHashService PasswordHashes => Inner.ServiceProvider.GetRequiredService<IUserPasswordHashService>();
        public IRoleService Roles => Inner.ServiceProvider.GetRequiredService<IRoleService>();
        public IRoleLevelService RoleLevels => Inner.ServiceProvider.GetRequiredService<IRoleLevelService>();
        public IUserLevelReader Levels => Inner.ServiceProvider.GetRequiredService<IUserLevelReader>();
        public IClaimService Claims => Inner.ServiceProvider.GetRequiredService<IClaimService>();
        public IUserTokenValidator TokenValidator => Inner.ServiceProvider.GetRequiredService<IUserTokenValidator>();
        public IUserTokenService Tokens => Inner.ServiceProvider.GetRequiredService<IUserTokenService>();
        public ISessionRevoker Sessions => Inner.ServiceProvider.GetRequiredService<ISessionRevoker>();
        public ISessionProofStore SessionProofs => Inner.ServiceProvider.GetRequiredService<ISessionProofStore>();
        public IRefreshTokenService RefreshTokens => Inner.ServiceProvider.GetRequiredService<IRefreshTokenService>();
        public IExternalLoginService ExternalLogins => Inner.ServiceProvider.GetRequiredService<IExternalLoginService>();
        public IExternalLoginLinkService Linking => Inner.ServiceProvider.GetRequiredService<IExternalLoginLinkService>();
        public IRepository<ExternalLoginLink, Guid> Links => Inner.ServiceProvider.GetRequiredService<IRepository<ExternalLoginLink, Guid>>();
        public IRepository<User, Guid> UserRepo => Inner.ServiceProvider.GetRequiredService<IRepository<User, Guid>>();
        public IRepository<UserRole, Guid> Memberships => Inner.ServiceProvider.GetRequiredService<IRepository<UserRole, Guid>>();
        public IIdentityAnonymiser Anonymiser => Inner.ServiceProvider.GetRequiredService<IIdentityAnonymiser>();
        public IRepository<RefreshToken, Guid> RefreshRows => Inner.ServiceProvider.GetRequiredService<IRepository<RefreshToken, Guid>>();
        public IRepository<SessionSecondFactor, Guid> SessionProofRows => Inner.ServiceProvider.GetRequiredService<IRepository<SessionSecondFactor, Guid>>();
        public IRepository<OtpLoginChallenge, Guid> OtpRows => Inner.ServiceProvider.GetRequiredService<IRepository<OtpLoginChallenge, Guid>>();
        public IRepository<RoleClaim, Guid> RoleClaimRows => Inner.ServiceProvider.GetRequiredService<IRepository<RoleClaim, Guid>>();
        public IRepository<UserClaim, Guid> ClaimRows => Inner.ServiceProvider.GetRequiredService<IRepository<UserClaim, Guid>>();
        public IUnitOfWork UnitOfWork => Inner.ServiceProvider.GetRequiredService<IUnitOfWork>();

        public async ValueTask DisposeAsync()
        {
            await Inner.DisposeAsync();
            await Provider.DisposeAsync();
        }
    }

    protected Scope NewScope(TenantId? tenant, bool allowPlatformLogin = true, string auditUserId = "test-user", int? maxFailedAccessAttempts = null, TimeProvider? timeProvider = null, Action<IServiceCollection>? configureServices = null, TimeSpan? refreshReuseGrace = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = ConnectionString })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        // Logging is registered by the engine registration below.
        services.AddScoped<ITenantContext>(_ => new TenantContext(tenant));
        if (timeProvider is not null)
        {
            services.AddSingleton<TimeProvider>(timeProvider);
        }
        ConfigurePeer(services, configuration);
        RegisterIdentity(services, o =>
        {
            o.AllowPlatformLogin = allowPlatformLogin;
            if (maxFailedAccessAttempts is { } max)
            {
                o.MaxFailedAccessAttempts = max;
            }

            if (refreshReuseGrace is { } grace)
            {
                o.RefreshReuseGrace = grace;
            }
        });
        // Override the framework null accessor with a deterministic audit user (no HttpContext here).
        services.RemoveAll<ICurrentUserAccessor>();
        services.AddSingleton<ICurrentUserAccessor>(new StubCurrentUserAccessor(auditUserId));

        configureServices?.Invoke(services);

        var provider = services.BuildServiceProvider();
        return new Scope(provider, provider.CreateAsyncScope());
    }

    [Fact]
    public async Task Create_then_find_by_username_within_tenant_stamps_audit()
    {
        await ResetAsync();
        await using (var s = NewScope(new TenantId("acme")))
        {
            Assert.True((await s.Users.CreateAsync("alice", "pw", "alice@x.com")).Succeeded);
        }
        await using (var s = NewScope(new TenantId("acme")))
        {
            var user = await s.Users.FindByUserNameAsync("ALICE");
            Assert.NotNull(user);
            Assert.Equal("test-user", user!.CreatedBy);
            Assert.Equal(new TenantId("acme"), user.TenantId);
        }
    }

    [Fact]
    public async Task Same_username_allowed_in_two_tenants_but_not_within_one()
    {
        await ResetAsync();
        await using (var a = NewScope(new TenantId("a")))
        {
            Assert.True((await a.Users.CreateAsync("bob", "pw")).Succeeded);
            Assert.False((await a.Users.CreateAsync("bob", "pw")).Succeeded);   // duplicate within tenant
        }
        await using (var b = NewScope(new TenantId("b")))
        {
            Assert.True((await b.Users.CreateAsync("bob", "pw")).Succeeded);    // same name, other tenant
        }
    }

    [Fact]
    public async Task Tenant_user_is_invisible_to_another_tenant()
    {
        await ResetAsync();
        await using (var a = NewScope(new TenantId("a")))
        {
            await a.Users.CreateAsync("carol", "pw");
        }
        await using (var b = NewScope(new TenantId("b"), allowPlatformLogin: false))
        {
            Assert.Null(await b.Users.FindByUserNameAsync("carol"));
        }
    }

    [Fact]
    public async Task Platform_user_is_found_from_a_tenant_scope()
    {
        await ResetAsync();
        await using (var platform = NewScope(tenant: null))
        {
            Assert.True((await platform.Users.CreateAsync("root", "pw")).Succeeded);   // TenantId stays null
        }
        await using (var tenant = NewScope(new TenantId("acme")))
        {
            var user = await tenant.Users.FindByUserNameAsync("root");
            Assert.NotNull(user);
            Assert.Null(user!.TenantId);
        }
    }

    [Fact]
    public async Task Platform_user_can_log_in_and_lockout_state_persists_from_a_tenant_scope()
    {
        await ResetAsync();
        // System scope (ambient tenant null) creates a platform user (TenantId stays null).
        await using (var system = NewScope(tenant: null))
        {
            Assert.True((await system.Users.CreateAsync("root", "pw")).Succeeded);
        }

        // From a TENANT scope, a wrong password must write the lockout counter on the platform user
        // (an ITenantEntity) — before the fix this throws ConcurrencyException; it must now just Fail.
        await using (var tenant = NewScope(new TenantId("acme")))
        {
            Assert.Equal(PasswordVerificationResult.Failed, await tenant.Users.VerifyPasswordAsync("root", "nope"));
            Assert.Equal(PasswordVerificationResult.Success, await tenant.Users.VerifyPasswordAsync("root", "pw"));
        }
    }

    [Fact]
    public async Task Platform_user_effective_claims_resolve_from_a_tenant_scope()
    {
        await ResetAsync();
        Guid rootId;
        await using (var system = NewScope(tenant: null))
        {
            rootId = (await system.Users.CreateAsync("root", "pw")).UserId!.Value;
            await system.Claims.AddUserClaimAsync(rootId, "perm", "all");
        }

        await using (var tenant = NewScope(new TenantId("acme")))
        {
            var claims = await tenant.Claims.GetEffectiveClaimsAsync(rootId);
            Assert.Contains(claims, c => c is { Type: "perm", Value: "all" });
        }
    }

    [Fact]
    public async Task Platform_user_reader_finds_a_platform_user_from_any_tenant_scope_but_never_a_tenants_user()
    {
        await ResetAsync();
        Guid rootId;
        Guid aliceId;
        await using (var system = NewScope(tenant: null))
        {
            rootId = (await system.Users.CreateAsync("root", "pw")).UserId!.Value;
        }

        await using (var acme = NewScope(new TenantId("acme")))
        {
            aliceId = (await acme.Users.CreateAsync("alice", "pw")).UserId!.Value;
        }

        foreach (var tenant in new[] { "acme", "beta" })
        {
            await using var scope = NewScope(new TenantId(tenant));
            var reader = Assert.IsAssignableFrom<IPlatformUserReader>(scope.Users);

            Assert.Equal(rootId, (await reader.FindPlatformUserByIdAsync(rootId))?.Id);
            Assert.Null(await reader.FindPlatformUserByIdAsync(aliceId));
        }
    }

    [Fact]
    public async Task Platform_user_token_generate_and_consume_from_a_tenant_scope()
    {
        await ResetAsync();
        Guid rootId;
        await using (var system = NewScope(tenant: null))
        {
            rootId = (await system.Users.CreateAsync("root", "pw")).UserId!.Value;
        }

        await using (var tenant = NewScope(new TenantId("acme")))
        {
            var raw = await tenant.Tokens.GenerateAsync(rootId, TokenPurpose.PasswordReset);
            Assert.Equal(TokenConsumeResult.Success, await tenant.Tokens.ConsumeAsync(rootId, TokenPurpose.PasswordReset, raw));
        }
    }

    [Fact]
    public async Task ReplaceRoleClaims_swaps_the_set_rotates_each_holder_once_and_leaves_other_types()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var holderId = (await s.Users.CreateAsync("rep-holder", "pw")).UserId!.Value;
        var bystanderId = (await s.Users.CreateAsync("rep-bystander", "pw")).UserId!.Value;
        var roleId = (await s.Roles.CreateAsync("Replaceable"))!.Value;
        Assert.True(await s.Roles.AssignRoleAsync(holderId, roleId));
        await s.Claims.AddRoleClaimAsync(roleId, "perm", "a");
        await s.Claims.AddRoleClaimAsync(roleId, "other", "keep");
        var holderBefore = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;
        var bystanderBefore = (await s.Users.FindByIdAsync(bystanderId))!.SecurityStamp;

        await s.Claims.ReplaceRoleClaimsAsync(roleId, ["perm", "perm.level"], [("perm", "b"), ("perm.level", "1")]);

        Assert.Equal(
            [("other", "keep"), ("perm", "b"), ("perm.level", "1")],
            await RoleClaimPairsAsync(s, roleId));
        var holderAfter = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;
        Assert.NotEqual(holderBefore, holderAfter);
        Assert.Equal(bystanderBefore, (await s.Users.FindByIdAsync(bystanderId))!.SecurityStamp);

        await s.Claims.ReplaceRoleClaimsAsync(roleId, ["perm", "perm.level"], [("perm", "b"), ("perm.level", "1")]);
        Assert.Equal(holderAfter, (await s.Users.FindByIdAsync(holderId))!.SecurityStamp);      // equal set: no rotation

        await s.Claims.ReplaceRoleClaimsAsync(roleId, ["perm", "perm.level"], []);
        Assert.Equal([("other", "keep")], await RoleClaimPairsAsync(s, roleId));
        Assert.NotEqual(holderAfter, (await s.Users.FindByIdAsync(holderId))!.SecurityStamp);
    }

    [Fact]
    public async Task ReplaceRoleClaims_replaces_a_platform_roles_claims_from_a_tenant_scope_and_rotates_its_holders()
    {
        await ResetAsync();
        Guid roleId;
        await using (var platform = NewScope(null))
        {
            roleId = (await platform.Roles.CreateAsync("PlatformEditor"))!.Value;
        }

        await using var s = NewScope(new TenantId("acme"));
        var holderId = (await s.Users.CreateAsync("platform-holder", "pw")).UserId!.Value;
        Assert.True(await s.Roles.AssignRoleAsync(holderId, roleId));
        await s.Claims.AddRoleClaimAsync(roleId, "perm", "a");
        var before = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;

        await s.Claims.ReplaceRoleClaimsAsync(roleId, ["perm"], [("perm", "b")]);

        Assert.Equal([("perm", "b")], await RoleClaimPairsAsync(s, roleId));
        Assert.NotEqual(before, (await s.Users.FindByIdAsync(holderId))!.SecurityStamp);
    }

    [Fact]
    public async Task Concurrent_ReplaceRoleClaims_of_one_role_end_with_exactly_one_callers_set()
    {
        await ResetAsync();
        await using var setup = NewScope(new TenantId("acme"));
        var roleId = (await setup.Roles.CreateAsync("Raced"))!.Value;
        await setup.Claims.AddRoleClaimAsync(roleId, "perm", "a");

        // The first replace is parked right after its role-row touch and before its claim writes are saved, still holding the lock.
        var reachedSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var first = NewScope(new TenantId("acme"), configureServices: services => GateSave(services, reachedSave, release));
        await using var second = NewScope(new TenantId("acme"));

        var firstRun = Task.Run(() => first.Claims.ReplaceRoleClaimsAsync(roleId, ["perm"], [("perm", "b")]));
        await reachedSave.Task.WaitAsync(TimeSpan.FromSeconds(30));
        var secondRun = Task.Run(() => second.Claims.ReplaceRoleClaimsAsync(roleId, ["perm"], [("perm", "c")]));
        await Task.Delay(TimeSpan.FromSeconds(1));      // the second one is blocked on the role row, or (without the touch) has already run
        release.SetResult();
        await Task.WhenAll(firstRun, secondRun);

        var final = await RoleClaimPairsAsync(setup, roleId);
        Assert.True(
            final.SequenceEqual([("perm", "b")]) || final.SequenceEqual([("perm", "c")]),
            $"expected exactly one caller's set, got: {string.Join(", ", final)}");
    }

    private static async Task<List<(string Type, string Value)>> RoleClaimPairsAsync(Scope s, Guid roleId)
    {
        var rows = await s.RoleClaimRows.ListAsync(new WhereSpec<RoleClaim>(c => c.RoleId == roleId));
        return rows.Select(c => (Type: c.ClaimType, Value: c.ClaimValue)).OrderBy(c => c.Type, StringComparer.Ordinal).ThenBy(c => c.Value, StringComparer.Ordinal).ToList();
    }

    private static void GateSave(IServiceCollection services, TaskCompletionSource reachedSave, TaskCompletionSource release)
    {
        var original = services.Last(d => d.ServiceType == typeof(IUnitOfWork));
        services.Remove(original);
        services.Add(ServiceDescriptor.Describe(typeof(IUnitOfWork), sp =>
        {
            var inner = original.ImplementationFactory is { } factory
                ? (IUnitOfWork)factory(sp)
                : (IUnitOfWork)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
            return new GatedSaveUnitOfWork(inner, reachedSave, release);
        }, original.Lifetime));
    }

    private sealed class GatedSaveUnitOfWork(IUnitOfWork inner, TaskCompletionSource reachedSave, TaskCompletionSource release) : IUnitOfWork
    {
        private int gated;

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref gated, 1) == 0)
            {
                reachedSave.TrySetResult();
                await release.Task.ConfigureAwait(false);
            }

            return await inner.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default) => inner.BeginTransactionAsync(cancellationToken);

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) => inner.ExecuteInTransactionAsync(work, cancellationToken);
    }

    [Fact]
    public async Task Assigned_role_claim_appears_in_effective_claims()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("dave", "pw")).UserId!.Value;
        var roleId = (await s.Roles.CreateAsync("Editor"))!.Value;
        await s.Claims.AddRoleClaimAsync(roleId, "perm", "write");
        Assert.True(await s.Roles.AssignRoleAsync(userId, roleId));

        var claims = await s.Claims.GetEffectiveClaimsAsync(userId);
        Assert.Contains(claims, c => c is { Type: "perm", Value: "write" });
    }

    [Fact]
    public async Task Role_and_user_claim_changes_rotate_the_security_stamp_of_the_affected_users_only()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var holderId = (await s.Users.CreateAsync("fay", "pw")).UserId!.Value;
        var bystanderId = (await s.Users.CreateAsync("gus", "pw")).UserId!.Value;
        var roleId = (await s.Roles.CreateAsync("Editor"))!.Value;
        Assert.True(await s.Roles.AssignRoleAsync(holderId, roleId));
        var holderBefore = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;
        var bystanderBefore = (await s.Users.FindByIdAsync(bystanderId))!.SecurityStamp;

        await s.Claims.AddRoleClaimAsync(roleId, "perm", "write");
        var afterRoleClaim = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;
        Assert.NotEqual(holderBefore, afterRoleClaim);

        await s.Claims.AddUserClaimAsync(holderId, "perm", "read");
        var afterUserClaim = (await s.Users.FindByIdAsync(holderId))!.SecurityStamp;
        Assert.NotEqual(afterRoleClaim, afterUserClaim);

        Assert.True(await s.Claims.RemoveRoleClaimAsync(roleId, "perm", "write"));
        Assert.NotEqual(afterUserClaim, (await s.Users.FindByIdAsync(holderId))!.SecurityStamp);

        Assert.Equal(bystanderBefore, (await s.Users.FindByIdAsync(bystanderId))!.SecurityStamp);
    }

    [Fact]
    public async Task Role_claim_change_rotates_every_holder_of_a_role_larger_than_one_sql_server_command()
    {
        // SQL Server caps a command at 2,100 parameters; the rotation must not send one per holder.
        const int holderCount = 2300;
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var roleId = (await s.Roles.CreateAsync("Big"))!.Value;
        var holderIds = new List<Guid>(holderCount);
        for (var i = 0; i < holderCount; i++)
        {
            var user = new User { UserName = $"holder{i}", NormalizedUserName = $"HOLDER{i}", PasswordHash = "x" };
            user.SetId(Guid.CreateVersion7());
            await s.UserRepo.AddAsync(user);
            holderIds.Add(user.Id);
        }

        await s.UnitOfWork.SaveChangesAsync();   // users first: the membership FK has no model relationship to order the inserts
        foreach (var holderId in holderIds)
        {
            var membership = new UserRole { UserId = holderId, RoleId = roleId };
            membership.SetId(Guid.CreateVersion7());
            await s.Memberships.AddAsync(membership);
        }

        await s.UnitOfWork.SaveChangesAsync();
        var before = (await s.Users.FindByIdAsync(holderIds[0]))!.SecurityStamp;
        var beforeLast = (await s.Users.FindByIdAsync(holderIds[^1]))!.SecurityStamp;

        await s.Claims.AddRoleClaimAsync(roleId, "perm", "write");
        Assert.NotEqual(before, (await s.Users.FindByIdAsync(holderIds[0]))!.SecurityStamp);
        Assert.NotEqual(beforeLast, (await s.Users.FindByIdAsync(holderIds[^1]))!.SecurityStamp);

        var afterAdd = (await s.Users.FindByIdAsync(holderIds[0]))!.SecurityStamp;
        Assert.True(await s.Claims.RemoveRoleClaimAsync(roleId, "perm", "write"));
        Assert.NotEqual(afterAdd, (await s.Users.FindByIdAsync(holderIds[0]))!.SecurityStamp);
    }

    [Fact]
    public async Task User_level_is_the_highest_level_of_the_users_roles_and_follows_SetLevelAsync()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("erin", "pw")).UserId!.Value;
        Assert.Equal(RoleLevel.Level5, await s.Levels.GetLevelAsync(userId));

        var staffId = (await s.RoleLevels.CreateAsync("Staff", RoleLevel.Level3))!.Value;
        var managerId = (await s.RoleLevels.CreateAsync("Manager", RoleLevel.Level4))!.Value;
        Assert.True(await s.Roles.AssignRoleAsync(userId, staffId));
        Assert.True(await s.Roles.AssignRoleAsync(userId, managerId));
        Assert.Equal(RoleLevel.Level3, await s.Levels.GetLevelAsync(userId));

        Assert.True(await s.RoleLevels.SetLevelAsync(staffId, RoleLevel.Level2));
        Assert.Equal(RoleLevel.Level2, await s.Levels.GetLevelAsync(userId));
    }

    [Fact]
    public async Task Token_validation_names_the_owner_without_consuming_the_token()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("hal", "pw")).UserId!.Value;
        var raw = await s.Tokens.GenerateAsync(userId, TokenPurpose.PasswordReset);

        var validated = await s.TokenValidator.ValidateAsync(TokenPurpose.PasswordReset, raw);
        Assert.True(validated.IsValid);
        Assert.Equal(userId, validated.UserId);
        Assert.Equal(TokenValidationOutcome.NotFound, (await s.TokenValidator.ValidateAsync(TokenPurpose.EmailConfirm, raw)).Outcome);

        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(userId, TokenPurpose.PasswordReset, raw));
        Assert.Equal(TokenValidationOutcome.AlreadyConsumed, (await s.TokenValidator.ValidateAsync(TokenPurpose.PasswordReset, raw)).Outcome);
    }

    [Fact] // coord #0254: scope isolation, rotation, and an except list far beyond SQL Server's 2,100-parameter cap
    public async Task Revoke_all_in_scope_ends_only_the_scope_and_copes_with_a_huge_except_list()
    {
        await ResetAsync();
        var request = (Guid[] except) => new RevokeAllRequest
        {
            Reason = "incident", RequestedBy = Guid.NewGuid(), Scope = RevokeScope.CurrentTenant,
            ExceptUserIds = except, StampRotation = StampRotation.Rotate,
        };
        Guid spared, hit;
        string hitRaw, sparedRaw, otherTenantRaw, platformRaw;
        await using (var acme = NewScope(new TenantId("acme")))
        {
            spared = (await acme.Users.CreateAsync("spared", "pw")).UserId!.Value;
            hit = (await acme.Users.CreateAsync("hit", "pw")).UserId!.Value;
            sparedRaw = (await acme.RefreshTokens.IssueAsync(spared)).RawToken;
            hitRaw = (await acme.RefreshTokens.IssueAsync(hit)).RawToken;
        }

        await using (var beta = NewScope(new TenantId("beta")))
        {
            var u = (await beta.Users.CreateAsync("beta-user", "pw")).UserId!.Value;
            otherTenantRaw = (await beta.RefreshTokens.IssueAsync(u)).RawToken;
        }

        await using (var platform = NewScope(tenant: null))
        {
            var u = (await platform.Users.CreateAsync("platform-user", "pw")).UserId!.Value;
            platformRaw = (await platform.RefreshTokens.IssueAsync(u)).RawToken;
        }

        var except = Enumerable.Range(0, 2_300).Select(_ => Guid.NewGuid()).Append(spared).ToArray();
        await using (var acme = NewScope(new TenantId("acme")))
        {
            var result = await acme.RefreshTokens.RevokeAllInScopeAsync(request(except));

            Assert.Equal(new RevokeAllResult(1, 1), result);
            Assert.False((await acme.RefreshTokens.ValidateAndRotateAsync(hitRaw)).TryGetSuccess(out _, out _));
            Assert.True((await acme.RefreshTokens.ValidateAndRotateAsync(sparedRaw)).TryGetSuccess(out _, out _));
            Assert.Equal(new RevokeAllResult(0, 1), await acme.RefreshTokens.RevokeAllInScopeAsync(request([spared])));
        }

        await using (var beta = NewScope(new TenantId("beta")))
        {
            Assert.True((await beta.RefreshTokens.ValidateAndRotateAsync(otherTenantRaw)).TryGetSuccess(out _, out _));
        }

        await using (var platform = NewScope(tenant: null))
        {
            Assert.True((await platform.RefreshTokens.ValidateAndRotateAsync(platformRaw)).TryGetSuccess(out _, out _));
        }
    }

    [Fact]
    public async Task Revoking_all_but_one_session_keeps_that_session_signed_in_across_a_rotation()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("ida", "pw")).UserId!.Value;
        var kept = await s.RefreshTokens.IssueAsync(userId);
        var other = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(kept.RawToken)).TryGetSuccess(out _, out var rotated));
        Assert.Equal(kept.FamilyId, rotated.FamilyId);

        var revoked = await s.Sessions.RevokeAllForUserExceptAsync(userId, rotated.FamilyId.ToString());

        Assert.Equal(1, revoked);
        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(other.RawToken)).TryGetSuccess(out _, out _));
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(rotated.RawToken)).TryGetSuccess(out _, out _));
    }

    [Fact]
    public async Task Soft_deleted_user_is_not_found()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("erin", "pw")).UserId!.Value;
        Assert.True((await s.Users.DeleteAsync(userId)).Succeeded);
        Assert.Null(await s.Users.FindByUserNameAsync("erin"));
    }

    [Fact]
    public async Task Confirming_email_persists_the_flag()
    {
        // The regression this exists for (coord #0060): consuming an EmailConfirm token returns Success
        // but writes nothing to the user, so a verification endpoint could answer "confirmed" forever
        // while the flag stayed false. Asserting the RESPONSE of the confirm call is exactly what failed
        // to catch it — re-read the row.
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("hank", "pw", "hank@example.com")).UserId!.Value;
        Assert.False((await s.Users.FindByIdAsync(userId))!.EmailConfirmed);

        Assert.True((await s.Users.ConfirmEmailAsync(userId)).Succeeded);

        Assert.True((await s.Users.FindByIdAsync(userId))!.EmailConfirmed);
    }

    [Fact]
    public async Task Confirming_email_is_refused_when_there_is_no_address()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("ivy", "pw")).UserId!.Value;

        Assert.False((await s.Users.ConfirmEmailAsync(userId)).Succeeded);
        Assert.False((await s.Users.FindByIdAsync(userId))!.EmailConfirmed);
    }

    [Fact]
    public async Task Changing_the_email_clears_confirmation()
    {
        // A confirmed email is a login identifier. If confirmation survived a change, editing a profile
        // to someone else's address would inherit their confirmed status and log in as them.
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("jane", "pw", "jane@example.com")).UserId!.Value;
        Assert.True((await s.Users.ConfirmEmailAsync(userId)).Succeeded);

        Assert.True((await s.Users.SetEmailAsync(userId, "jane.new@example.com")).Succeeded);

        var reloaded = (await s.Users.FindByIdAsync(userId))!;
        Assert.False(reloaded.EmailConfirmed);
        Assert.Equal("jane.new@example.com", reloaded.Email);
        Assert.NotNull(await s.Users.FindByEmailAsync("JANE.NEW@EXAMPLE.COM"));
    }

    [Fact]
    public async Task Setting_an_email_another_user_holds_is_refused()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        await s.Users.CreateAsync("kirk", "pw", "taken@example.com");
        var userId = (await s.Users.CreateAsync("lana", "pw")).UserId!.Value;

        Assert.Equal(UserMutationOutcome.Duplicate, (await s.Users.SetEmailAsync(userId, "TAKEN@example.com")).Outcome);
        Assert.Null((await s.Users.FindByIdAsync(userId))!.Email);
    }

    [Fact]
    public async Task Confirming_a_phone_number_persists_the_flag()
    {
        // Shipped in 0.12.2 with no behaviour test of its own — the email twin above is what surfaced it.
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("mona", "pw")).UserId!.Value;
        Assert.True((await s.Users.SetPhoneNumberAsync(userId, "+66 81 111 2222")).Succeeded);

        Assert.True((await s.Users.ConfirmPhoneNumberAsync(userId)).Succeeded);

        Assert.True((await s.Users.FindByIdAsync(userId))!.PhoneNumberConfirmed);
    }

    [Fact]
    public async Task Changing_the_phone_number_clears_confirmation()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("nina", "pw")).UserId!.Value;
        await s.Users.SetPhoneNumberAsync(userId, "+66811112222");
        Assert.True((await s.Users.ConfirmPhoneNumberAsync(userId)).Succeeded);

        Assert.True((await s.Users.SetPhoneNumberAsync(userId, "+66833334444")).Succeeded);

        Assert.False((await s.Users.FindByIdAsync(userId))!.PhoneNumberConfirmed);
    }

    [Fact]
    public async Task Password_verifies_against_the_real_store()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        await s.Users.CreateAsync("frank", "s3cret");
        Assert.Equal(PasswordVerificationResult.Success, await s.Users.VerifyPasswordAsync("frank", "s3cret"));
        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("frank", "nope"));
    }

    /// <summary>The one-time-code attempt cap at its real default holds under parallel wrong guesses.</summary>
    [Fact]
    public async Task Parallel_wrong_one_time_code_guesses_stop_at_the_attempt_cap()
    {
        await ResetAsync();
        const int guesses = 32;
        var options = new Themia.Modules.Identity.Abstractions.OtpLoginOptions();   // real defaults
        Guid challengeId;
        await using (var setup = NewScope(new TenantId("acme")))
        {
            var userId = (await setup.Users.CreateAsync("otp-user", "pw")).UserId!.Value;
            var service = new Themia.Modules.Identity.Services.OtpChallengeService(setup.OtpRows, setup.Inner.ServiceProvider.GetRequiredService<IUnitOfWork>(), TimeProvider.System, options);
            challengeId = (await service.IssueAsync("+66811110000", userId)).ChallengeId;
        }

        using var start = new ManualResetEventSlim(false);
        var attempts = Enumerable.Range(0, guesses).Select(_ => Task.Run(async () =>
        {
            await using var scope = NewScope(new TenantId("acme"));
            var service = new Themia.Modules.Identity.Services.OtpChallengeService(scope.OtpRows, scope.Inner.ServiceProvider.GetRequiredService<IUnitOfWork>(), TimeProvider.System, options);
            start.Wait();
            return (await service.VerifyAsync(challengeId, "abcdef")).Outcome;
        })).ToArray();
        start.Set();
        var outcomes = await Task.WhenAll(attempts);

        await using var check = NewScope(new TenantId("acme"));
        var charged = (await check.OtpRows.GetByIdAsync(challengeId))!.AttemptCount;
        var invalid = outcomes.Count(o => o == Themia.Modules.Identity.Abstractions.OtpVerifyOutcome.Invalid);
        var lockedOut = outcomes.Count(o => o == Themia.Modules.Identity.Abstractions.OtpVerifyOutcome.LockedOut);
        Assert.True(
            charged == options.MaxAttempts && invalid <= options.MaxAttempts,
            $"maxAttempts={options.MaxAttempts} invalid={invalid} lockedOut={lockedOut} charged={charged}");
    }

    /// <summary>
    /// Wrong guesses sent in parallel: every guess that was answered <c>Failed</c> must be charged to the
    /// account's failure counter. The numbers go into the failure message so the measurement is readable
    /// without a debugger.
    /// </summary>
    [Fact]
    public async Task Parallel_wrong_guesses_are_each_charged_to_the_failure_counter()
    {
        await ResetAsync();
        const int guesses = 32;
        await using (var setup = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 1000))
        {
            await setup.Users.CreateAsync("victim", "right");
        }

        using var start = new ManualResetEventSlim(false);
        var attempts = Enumerable.Range(0, guesses).Select(_ => Task.Run(async () =>
        {
            await using var scope = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 1000);
            start.Wait();
            try
            {
                return (Result: (PasswordVerificationResult?)await scope.Users.VerifyPasswordAsync("victim", "wrong"), Error: (string?)null);
            }
            catch (Exception ex)
            {
                return (null, ex.GetType().Name);
            }
        })).ToArray();
        start.Set();
        var outcomes = await Task.WhenAll(attempts);

        var answeredFailed = outcomes.Count(o => o.Result == PasswordVerificationResult.Failed);
        var errors = string.Join(", ", outcomes.Where(o => o.Error is not null).GroupBy(o => o.Error).Select(g => $"{g.Key}x{g.Count()}"));
        await using var check = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 1000);
        var charged = (await check.Users.FindByUserNameAsync("victim"))!.AccessFailedCount;

        Assert.True(
            charged == answeredFailed,
            $"guesses={guesses} answeredFailed={answeredFailed} errors=[{errors}] charged={charged}");
    }

    /// <summary>The bound holds under parallel guesses: exactly the threshold is charged and answered, the rest are refused.</summary>
    [Fact]
    public async Task Parallel_wrong_guesses_stop_at_the_threshold_and_lock_once()
    {
        await ResetAsync();
        const int guesses = 32;
        const int threshold = 5;
        await using (var setup = NewScope(new TenantId("acme"), maxFailedAccessAttempts: threshold))
        {
            await setup.Users.CreateAsync("victim", "right");
        }

        var locks = new LockCounter();
        using var start = new ManualResetEventSlim(false);
        var attempts = Enumerable.Range(0, guesses).Select(_ => Task.Run(async () =>
        {
            await using var scope = NewScope(
                new TenantId("acme"), maxFailedAccessAttempts: threshold,
                configureServices: services => services.AddSingleton<IIdentityEventObserver>(locks));
            start.Wait();
            return await scope.Users.VerifyPasswordAsync("victim", "wrong");
        })).ToArray();
        start.Set();
        var results = await Task.WhenAll(attempts);

        var failed = results.Count(r => r == PasswordVerificationResult.Failed);
        var lockedOut = results.Count(r => r == PasswordVerificationResult.LockedOut);
        Assert.True(
            failed == threshold && lockedOut == guesses - threshold && locks.Count == 1,
            $"failed={failed} lockedOut={lockedOut} lockEvents={locks.Count}");
    }

    /// <summary>A right guess judged while the account locks must not be answered Success.</summary>
    [Fact]
    public async Task A_right_guess_judged_while_the_account_locks_is_refused()
    {
        await ResetAsync();
        const int threshold = 5;
        await using (var setup = NewScope(new TenantId("acme"), maxFailedAccessAttempts: threshold))
        {
            await setup.Users.CreateAsync("victim", "right");
        }

        using var judging = new ManualResetEventSlim(false);
        using var locked = new ManualResetEventSlim(false);
        var heldHasher = new HoldingHasher(judging, locked);
        void Configure(IServiceCollection services)
        {
            services.RemoveAll<IPasswordHasher>();
            services.AddSingleton<IPasswordHasher>(heldHasher);
        }

        var rightGuess = Task.Run(async () =>
        {
            await using var scope = NewScope(new TenantId("acme"), maxFailedAccessAttempts: threshold, configureServices: Configure);
            return await scope.Users.VerifyPasswordAsync("victim", "right");
        });
        Assert.True(judging.Wait(TimeSpan.FromSeconds(60)), "the right guess never reached the hasher");   // it has read the account (count 0, no lock) and is inside the hasher

        for (var i = 0; i < threshold; i++)
        {
            await using var scope = NewScope(new TenantId("acme"), maxFailedAccessAttempts: threshold, configureServices: Configure);
            Assert.Equal(PasswordVerificationResult.Failed, await scope.Users.VerifyPasswordAsync("victim", "wrong"));
        }

        locked.Set();   // the account is locked; let the right guess finish judging
        Assert.Equal(PasswordVerificationResult.LockedOut, await rightGuess);
    }

    /// <summary>The gate compares a non-null LockoutEnd read back from the store: an expired lock must not strand the account.</summary>
    [Fact]
    public async Task A_wrong_guess_after_an_expired_lock_is_charged_and_a_right_one_clears_it()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-11-03T04:00:00Z").AddTicks(1234567));   // sub-second ticks: pins LockoutEnd equality on a value with full precision
        await using var s = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 2, timeProvider: clock);
        await s.Users.CreateAsync("grace", "right");
        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("grace", "wrong"));
        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("grace", "wrong"));   // locks
        Assert.Equal(PasswordVerificationResult.LockedOut, await s.Users.VerifyPasswordAsync("grace", "right"));

        clock.Advance(TimeSpan.FromDays(2));   // past any lock length

        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("grace", "wrong"));
        await using (var check = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 2, timeProvider: clock))
        {
            Assert.Equal(1, (await check.Users.FindByUserNameAsync("grace"))!.AccessFailedCount);
        }

        Assert.Equal(PasswordVerificationResult.Success, await s.Users.VerifyPasswordAsync("grace", "right"));
        await using (var check = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 2, timeProvider: clock))
        {
            var user = (await check.Users.FindByUserNameAsync("grace"))!;
            Assert.Equal(0, user.AccessFailedCount);
            Assert.Null(user.LockoutEnd);
        }
    }

    private sealed class MutationRecorder : IIdentityEventObserver
    {
        public ConcurrentBag<(Guid UserId, UserMutation Mutation)> Mutations { get; } = [];

        public Task OnUserMutatedAsync(Guid userId, UserMutation mutation, CancellationToken cancellationToken = default)
        {
            Mutations.Add((userId, mutation));
            return Task.CompletedTask;
        }
    }

    private sealed class LockCounter : IIdentityEventObserver
    {
        private int count;

        public int Count => Volatile.Read(ref count);

        public Task OnLockedOutAsync(Guid userId, DateTimeOffset lockoutEnd, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref count);
            return Task.CompletedTask;
        }
    }

    /// <summary>Real Argon2 verdicts; the guess "right" announces itself and then waits to be released.</summary>
    private sealed class HoldingHasher(ManualResetEventSlim judging, ManualResetEventSlim release) : IPasswordHasher
    {
        private readonly Themia.Modules.Identity.Hashing.Argon2idPasswordHasher inner = new();

        public string Hash(string password) => inner.Hash(password);

        public bool NeedsRehash(string encodedHash) => inner.NeedsRehash(encodedHash);

        public bool Verify(string encodedHash, string password)
        {
            var matches = inner.Verify(encodedHash, password);
            if (matches)
            {
                judging.Set();
                release.Wait(TimeSpan.FromSeconds(60));
            }

            return matches;
        }
    }

    [Fact]
    public async Task Lockout_engages_at_threshold_and_releases_after_window()
    {
        // The integration scope uses TimeProvider.System (no controllable clock), so the time-based
        // release is exercised by the unit tests. Here we assert the round-trip of LockoutEnd through
        // the real store: failing to the threshold refuses even the correct password while locked.
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"), maxFailedAccessAttempts: 2);
        await s.Users.CreateAsync("grace", "right");

        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("grace", "wrong"));
        Assert.Equal(PasswordVerificationResult.Failed, await s.Users.VerifyPasswordAsync("grace", "wrong"));

        // Threshold reached: the correct password is refused while the lockout window is open.
        Assert.Equal(PasswordVerificationResult.LockedOut, await s.Users.VerifyPasswordAsync("grace", "right"));
    }

    [Fact]
    public async Task Two_concurrent_consumes_of_one_token_let_exactly_one_win()
    {
        await ResetAsync();
        await using var setup = NewScope(new TenantId("acme"));
        var userId = (await setup.Users.CreateAsync("ivan", "pw")).UserId!.Value;

        // The read-check-write race is narrow, so repeat it: any iteration where both consumers see an unconsumed
        // row and both report Success is a double spend of a single-use token (a second-factor ticket, a reset link).
        for (var i = 0; i < 25; i++)
        {
            var raw = await setup.Tokens.GenerateAsync(userId, TokenPurpose.SecondFactorTicket);
            await using var first = NewScope(new TenantId("acme"));
            await using var second = NewScope(new TenantId("acme"));
            using var gate = new ManualResetEventSlim(false);

            var results = await Task.WhenAll(
                Task.Run(async () => { gate.Wait(); return await first.Tokens.ConsumeAsync(userId, TokenPurpose.SecondFactorTicket, raw); }),
                Task.Run(async () => { gate.Wait(); return await second.Tokens.ConsumeAsync(userId, TokenPurpose.SecondFactorTicket, raw); }),
                Task.Run(() => { gate.Set(); return TokenConsumeResult.NotFound; }));

            Assert.Equal(1, results.Take(2).Count(r => r == TokenConsumeResult.Success));
        }
    }

    [Fact]
    public async Task Token_generate_consume_is_single_use_and_purpose_scoped()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("heidi", "pw")).UserId!.Value;

        var raw = await s.Tokens.GenerateAsync(userId, TokenPurpose.PasswordReset);
        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(userId, TokenPurpose.PasswordReset, raw));
        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(userId, TokenPurpose.PasswordReset, raw));

        // A token generated for one purpose is not consumable under another.
        var raw2 = await s.Tokens.GenerateAsync(userId, TokenPurpose.PasswordReset);
        Assert.Equal(TokenConsumeResult.NotFound, await s.Tokens.ConsumeAsync(userId, TokenPurpose.EmailConfirm, raw2));
    }

    [Fact]
    public async Task Cross_tenant_claim_write_is_rejected()
    {
        await ResetAsync();
        Guid userId;
        await using (var a = NewScope(new TenantId("a")))
        {
            userId = (await a.Users.CreateAsync("ivan", "pw")).UserId!.Value;
        }
        await using (var b = NewScope(new TenantId("b")))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => b.Claims.AddUserClaimAsync(userId, "perm", "x"));
        }
    }

    [Fact]
    public async Task Cross_tenant_role_removal_is_rejected()
    {
        await ResetAsync();
        Guid userId;
        Guid roleId;
        await using (var a = NewScope(new TenantId("a")))
        {
            userId = (await a.Users.CreateAsync("judy", "pw")).UserId!.Value;
            roleId = (await a.Roles.CreateAsync("Editor"))!.Value;
            Assert.True(await a.Roles.AssignRoleAsync(userId, roleId));
        }
        await using (var b = NewScope(new TenantId("b")))
        {
            Assert.False(await b.Roles.RemoveRoleAsync(userId, roleId));
        }
    }

    [Fact]
    public async Task Refresh_issue_returns_raw_token_family_and_expiry()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var created = await s.Users.CreateAsync("rt-issue", "pw");
        var issue = await s.RefreshTokens.IssueAsync(created.UserId!.Value);
        Assert.NotEmpty(issue.RawToken);
        Assert.NotEqual(Guid.Empty, issue.FamilyId);
        Assert.True(issue.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Refresh_rotate_consumes_and_chains_same_family()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var u = await s.Users.CreateAsync("rt-rotate", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);

        var result = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.Success, result.Outcome);
        Assert.NotNull(result.Replacement);
        Assert.Equal(issue.FamilyId, result.Replacement!.Value.FamilyId);
        Assert.Equal(u.UserId, result.User!.Id);
    }

    [Fact]
    public async Task Refresh_that_loses_to_a_revoke_between_its_read_and_its_write_answers_Invalid_and_leaves_no_live_session()
    {
        await ResetAsync();
        var tenant = new TenantId("acme");
        Guid userId;
        string raw;
        Guid familyId;
        await using (var seed = NewScope(tenant))
        {
            userId = (await seed.Users.CreateAsync("rt-revoke-ordering-1", "pw")).UserId!.Value;
            var issued = await seed.RefreshTokens.IssueAsync(userId);
            raw = issued.RawToken;
            familyId = issued.FamilyId;
        }

        var revoked = new int[1];
        await using (var s = NewScope(tenant, configureServices: services =>
            services.Decorate<IUnitOfWork>((inner, sp) => new RevokeBeforeTransactionUnitOfWork(inner, sp, userId, revoked))))
        {
            var result = await s.RefreshTokens.ValidateAndRotateAsync(raw);

            Assert.Equal(RefreshOutcome.Invalid, result.Outcome);
        }

        await using var verify = NewScope(tenant);
        Assert.False(await verify.RefreshTokens.IsSessionLiveAsync(userId, familyId));
    }

    [Fact]
    public async Task Refresh_racing_RevokeAllForUser_never_leaves_a_live_session()
    {
        const int Rounds = 25;
        await ResetAsync();
        var tenant = new TenantId("acme");
        var live = 0;
        for (var round = 0; round < Rounds; round++)
        {
            Guid userId;
            string raw;
            Guid familyId;
            await using (var seed = NewScope(tenant))
            {
                userId = (await seed.Users.CreateAsync($"rt-race-{round}", "pw")).UserId!.Value;
                var issued = await seed.RefreshTokens.IssueAsync(userId);
                raw = issued.RawToken;
                familyId = issued.FamilyId;
            }

            await using var rotateScope = NewScope(tenant);
            await using var revokeScope = NewScope(tenant);
            var go = new TaskCompletionSource();
            var rotate = Task.Run(async () => { await go.Task; return await rotateScope.RefreshTokens.ValidateAndRotateAsync(raw); });
            var revoke = Task.Run(async () => { await go.Task; return await revokeScope.RefreshTokens.RevokeAllForUserAsync(userId); });
            go.SetResult();
            await Task.WhenAll(rotate, revoke);

            await using var verify = NewScope(tenant);
            if (await verify.RefreshTokens.IsSessionLiveAsync(userId, familyId))
            {
                live++;
            }
        }

        Assert.Equal(0, live);
    }

    [Fact]
    public async Task Refresh_replay_after_rotation_revokes_family()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var u = await s.Users.CreateAsync("rt-replay", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);
        var rotated = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);

        var replay = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.ReuseDetected, replay.Outcome);

        var successor = await s.RefreshTokens.ValidateAndRotateAsync(rotated.Replacement!.Value.RawToken);
        Assert.Equal(RefreshOutcome.ReuseDetected, successor.Outcome);
    }

    [Fact]
    public async Task Refresh_unknown_token_is_invalid()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var result = await s.RefreshTokens.ValidateAndRotateAsync("not-a-real-token");
        Assert.Equal(RefreshOutcome.Invalid, result.Outcome);
    }

    // coord #0166 replaces the old "a token presented in another tenant's scope is Invalid" rule. A refresh request
    // has no JWT, so under a claims-only strategy its scope is null and that rule made every tenant user's refresh
    // fail. The token hash is now the proof: the token acts as its own owner in its own tenant whatever scope the
    // request arrived in, and never as anyone in the scope it was presented in.
    [Fact]
    public async Task Refresh_token_acts_only_as_its_own_tenants_user_whatever_the_scope()
    {
        await ResetAsync();
        string raw;
        Guid ownerId;
        await using (var a = NewScope(new TenantId("a")))
        {
            var u = await a.Users.CreateAsync("rt-iso", "pw");
            ownerId = u.UserId!.Value;
            raw = (await a.RefreshTokens.IssueAsync(ownerId)).RawToken;
        }
        Guid bystanderId;
        await using (var b = NewScope(new TenantId("b"), allowPlatformLogin: false))
        {
            bystanderId = (await b.Users.CreateAsync("rt-bystander-b", "pw")).UserId!.Value;
            var bystanderToken = (await b.RefreshTokens.IssueAsync(bystanderId)).RawToken;

            var result = await b.RefreshTokens.ValidateAndRotateAsync(raw);

            Assert.True(result.TryGetSuccess(out var user, out _));
            Assert.Equal(ownerId, user.Id);
            Assert.Equal(new TenantId("a"), user.TenantId);
            Assert.NotEqual(bystanderId, user.Id);
            Assert.True((await b.RefreshTokens.ValidateAndRotateAsync(bystanderToken)).Outcome == RefreshOutcome.Success);
        }
    }

    [Fact]
    public async Task Revoke_all_invalidates_every_session()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var u = await s.Users.CreateAsync("rt-revoke-all", "pw");
        var first = await s.RefreshTokens.IssueAsync(u.UserId!.Value);
        var second = await s.RefreshTokens.IssueAsync(u.UserId!.Value);

        await s.RefreshTokens.RevokeAsync(first.RawToken, allForUser: true);

        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(first.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).Outcome);
    }

    [Fact]
    public async Task Revoke_all_does_not_touch_another_users_tokens()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var victim = (await s.Users.CreateAsync("rt-victim", "pw")).UserId!.Value;
        var bystander = (await s.Users.CreateAsync("rt-bystander", "pw")).UserId!.Value;
        var victimToken = await s.RefreshTokens.IssueAsync(victim);
        var bystanderToken = await s.RefreshTokens.IssueAsync(bystander);

        await s.RefreshTokens.RevokeAsync(victimToken.RawToken, allForUser: true);

        // Victim's token is revoked (reuse on a revoked token => ReuseDetected); bystander's still rotates.
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(victimToken.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(bystanderToken.RawToken)).Outcome);
    }

    // ---- refresh reuse grace (coord #0188)

    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task A_rotated_token_replayed_inside_the_grace_returns_the_same_successor_and_after_it_revokes_the_family()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock, refreshReuseGrace: Grace);
        var userId = (await s.Users.CreateAsync("grace-sequential", "pw")).UserId!.Value;
        var issue = await s.RefreshTokens.IssueAsync(userId);

        var first = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.Success, first.Outcome);
        Assert.True(first.TryGetSuccess(out _, out var winner));

        clock.Advance(TimeSpan.FromSeconds(10));
        var replay = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.ReplayedWithinGrace, replay.Outcome);
        Assert.True(replay.TryGetSuccess(out _, out var replayed));
        Assert.Equal(winner.RawToken, replayed.RawToken);
        Assert.Equal(winner.FamilyId, replayed.FamilyId);

        // The shared successor is a real token: it rotates, and then it is the only live one.
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(winner.RawToken)).TryGetSuccess(out _, out _));

        // Outside the grace (and with the successor already rotated) the old token is theft: the family is revoked.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).Outcome);
    }

    [Fact]
    public async Task Sealed_successors_are_cleared_by_a_family_revoke_and_by_the_next_rotation_once_the_grace_has_passed()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock, refreshReuseGrace: Grace);
        var repository = s.Inner.ServiceProvider.GetRequiredService<IRepository<RefreshToken, Guid>>();
        var userId = (await s.Users.CreateAsync("grace-clearing", "pw")).UserId!.Value;

        async Task<bool> HasSealedSuccessorAsync(string raw) =>
            (await repository.FirstOrDefaultAsync(new Themia.Modules.Identity.Specifications.RefreshTokenByHashSpec(Themia.Modules.Identity.Hashing.TokenHasher.Hash(raw))))!.SuccessorCiphertext is not null;

        // Rotating gives the parent a sealed successor.
        var a0 = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(a0.RawToken)).TryGetSuccess(out _, out var a1));
        Assert.True(await HasSealedSuccessorAsync(a0.RawToken));

        // Rotating the successor leaves it (unusable: the successor is consumed), until the grace has passed and a later rotation sweeps it.
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(a1.RawToken)).TryGetSuccess(out _, out var a2));
        Assert.True(await HasSealedSuccessorAsync(a0.RawToken));
        var b0 = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(b0.RawToken)).TryGetSuccess(out _, out _));   // inside the grace: nothing is aged yet
        Assert.True(await HasSealedSuccessorAsync(a0.RawToken));
        clock.Advance(Grace + TimeSpan.FromSeconds(1));
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(a2.RawToken)).TryGetSuccess(out _, out var a3));
        Assert.False(await HasSealedSuccessorAsync(a0.RawToken));
        Assert.False(await HasSealedSuccessorAsync(a1.RawToken));
        Assert.True(await HasSealedSuccessorAsync(a2.RawToken));   // the fresh one is kept

        // A revoked family keeps none.
        await s.RefreshTokens.RevokeAsync(a3.RawToken, allForUser: false);
        Assert.False(await HasSealedSuccessorAsync(a2.RawToken));
    }

    [Fact]
    public async Task A_replay_inside_the_grace_is_refused_after_the_user_s_sessions_were_revoked()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock, refreshReuseGrace: Grace);
        var userId = (await s.Users.CreateAsync("grace-revoke-all", "pw")).UserId!.Value;
        var issue = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).TryGetSuccess(out _, out var next));

        await s.RefreshTokens.RevokeAllForUserAsync(userId);

        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).IsSuccess);
        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(next.RawToken)).IsSuccess);
    }

    [Fact]
    public async Task A_replay_inside_the_grace_is_refused_once_the_successor_has_rotated_again()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock, refreshReuseGrace: Grace);
        var userId = (await s.Users.CreateAsync("grace-second-gen", "pw")).UserId!.Value;
        var issue = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).TryGetSuccess(out _, out var second));
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).TryGetSuccess(out _, out _));

        clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).Outcome);
        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).IsSuccess);   // the family is revoked
    }

    [Fact]
    public async Task With_the_grace_off_a_rotated_token_replayed_at_once_still_revokes_the_family()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var userId = (await s.Users.CreateAsync("grace-off", "pw")).UserId!.Value;
        var issue = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).TryGetSuccess(out _, out var next));

        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).Outcome);
        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(next.RawToken)).IsSuccess);
    }

    [Fact]
    public async Task A_replay_inside_the_grace_is_refused_when_the_user_was_deactivated_in_between()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock, refreshReuseGrace: Grace);
        var userId = (await s.Users.CreateAsync("grace-inactive", "pw")).UserId!.Value;
        var issue = await s.RefreshTokens.IssueAsync(userId);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).TryGetSuccess(out _, out _));

        await s.Users.SetActiveAsync(userId, false);

        Assert.False((await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).TryGetSuccess(out _, out _));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task Parallel_refreshes_of_one_token_all_get_the_same_successor_and_the_family_survives(int callers)
    {
        await ResetAsync();
        await using var setup = NewScope(new TenantId("acme"), refreshReuseGrace: Grace);
        var userId = (await setup.Users.CreateAsync($"grace-parallel-{callers}", "pw")).UserId!.Value;
        var issue = await setup.RefreshTokens.IssueAsync(userId);

        // Every caller reads the token unconsumed before any of them writes: the barrier sits in front of the rotation write, so the
        // losers genuinely hit the unique violation instead of arriving after the winner committed.
        using var barrier = new Barrier(callers);
        var scopes = Enumerable.Range(0, callers)
            .Select(_ => NewScope(new TenantId("acme"), refreshReuseGrace: Grace, configureServices: services => BarrierBeforeWrite(services, barrier)))
            .ToList();
        try
        {
            var results = await Task.WhenAll(scopes.Select(sc => Task.Run(() => sc.RefreshTokens.ValidateAndRotateAsync(issue.RawToken))));

            Assert.All(results, r => Assert.True(r.IsSuccess, $"outcome {r.Outcome}"));
            Assert.Equal(1, results.Count(r => r.Outcome == RefreshOutcome.Success));
            var raws = results.Select(r => { r.TryGetSuccess(out _, out var next); return next.RawToken; }).Distinct().ToList();
            Assert.Single(raws);

            // The family survived: the shared successor still rotates.
            Assert.True((await setup.RefreshTokens.ValidateAndRotateAsync(raws[0])).TryGetSuccess(out _, out _));

            // A loser's scope is still healthy: nothing it staged is left to be re-saved.
            foreach (var sc in scopes)
            {
                await sc.UnitOfWork.SaveChangesAsync();
            }
        }
        finally
        {
            foreach (var sc in scopes)
            {
                await sc.DisposeAsync();
            }
        }
    }

    private static void BarrierBeforeWrite(IServiceCollection services, Barrier barrier)
    {
        var original = services.Last(d => d.ServiceType == typeof(IUnitOfWork));
        services.Remove(original);
        services.Add(ServiceDescriptor.Describe(typeof(IUnitOfWork), sp =>
        {
            var inner = original.ImplementationFactory is { } factory
                ? (IUnitOfWork)factory(sp)
                : (IUnitOfWork)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
            return new BarrierUnitOfWork(inner, barrier);
        }, original.Lifetime));
    }

    private sealed class BarrierUnitOfWork(IUnitOfWork inner, Barrier barrier) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => inner.SaveChangesAsync(cancellationToken);

        public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default) => inner.BeginTransactionAsync(cancellationToken);

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            return inner.ExecuteInTransactionAsync(work, cancellationToken);
        }
    }

    [Fact]
    public async Task A_session_proof_is_kept_per_live_session_of_its_own_user_and_survives_rotation()
    {
        await ResetAsync();
        var verifiedAt = DateTimeOffset.Parse("2026-06-14T09:00:00Z");
        await using var s = NewScope(new TenantId("acme"));
        var ann = (await s.Users.CreateAsync("proof-ann", "pw")).UserId!.Value;
        var bob = (await s.Users.CreateAsync("proof-bob", "pw")).UserId!.Value;
        var session = await s.RefreshTokens.IssueAsync(ann);
        var proof = new SessionProofSnapshot("otp mfa", SessionProofStrength.Strong, verifiedAt);

        Assert.Null(await s.SessionProofs.GetAsync(ann, session.FamilyId));                              // no row means no second factor
        Assert.True(await s.SessionProofs.SaveAsync(ann, session.FamilyId, proof));
        Assert.Equal(proof, await s.SessionProofs.GetAsync(ann, session.FamilyId));
        Assert.Null(await s.SessionProofs.GetAsync(bob, session.FamilyId));                              // another user's session
        Assert.False(await s.SessionProofs.SaveAsync(bob, session.FamilyId, proof));
        Assert.False(await s.SessionProofs.SaveAsync(ann, Guid.NewGuid(), proof));                       // not a session

        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(session.RawToken)).TryGetSuccess(out _, out _));
        Assert.Equal(proof, await s.SessionProofs.GetAsync(ann, session.FamilyId));                      // same family, same proof

        var replaced = proof with { Amr = "swk mfa", AuthenticatedAt = verifiedAt.AddMinutes(5) };
        Assert.True(await s.SessionProofs.SaveAsync(ann, session.FamilyId, replaced));
        Assert.Equal(replaced, await s.SessionProofs.GetAsync(ann, session.FamilyId));

        await s.RefreshTokens.RevokeAllForUserAsync(ann);
        Assert.Null(await s.SessionProofs.GetAsync(ann, session.FamilyId));                              // a dead session proves nothing
    }

    [Fact]
    public async Task Lifting_a_restriction_changes_only_that_live_session_of_that_user()
    {
        await ResetAsync();
        var at = DateTimeOffset.Parse("2026-06-14T09:00:00Z");
        await using var s = NewScope(new TenantId("acme"));
        var ann = (await s.Users.CreateAsync("lift-ann", "pw")).UserId!.Value;
        var bob = (await s.Users.CreateAsync("lift-bob", "pw")).UserId!.Value;
        var restricted = await s.RefreshTokens.IssueAsync(ann);
        var sibling = await s.RefreshTokens.IssueAsync(ann);
        var free = await s.RefreshTokens.IssueAsync(bob);
        var recovery = new SessionProofSnapshot("otp mfa", SessionProofStrength.Strong, at, SessionRestriction.RecoveryOnly);
        await s.SessionProofs.SaveAsync(ann, restricted.FamilyId, recovery);
        await s.SessionProofs.SaveAsync(ann, sibling.FamilyId, recovery);
        await s.SessionProofs.SaveAsync(bob, free.FamilyId, recovery with { Restriction = SessionRestriction.None });

        Assert.False(await s.SessionProofs.LiftRestrictionAsync(bob, restricted.FamilyId));              // not bob's session
        Assert.Equal(SessionRestriction.RecoveryOnly, (await s.SessionProofs.GetAsync(ann, restricted.FamilyId))!.Restriction);
        Assert.True(await s.SessionProofs.LiftRestrictionAsync(ann, restricted.FamilyId));
        Assert.False(await s.SessionProofs.LiftRestrictionAsync(ann, restricted.FamilyId));              // nothing left to lift
        Assert.False(await s.SessionProofs.LiftRestrictionAsync(bob, free.FamilyId));

        var lifted = (await s.SessionProofs.GetAsync(ann, restricted.FamilyId))!;
        Assert.Equal(SessionRestriction.None, lifted.Restriction);
        Assert.Equal(recovery with { Restriction = SessionRestriction.None }, lifted);                    // amr and auth time untouched
        Assert.Equal(SessionRestriction.RecoveryOnly, (await s.SessionProofs.GetAsync(ann, sibling.FamilyId))!.Restriction);
    }

    [Fact]
    public async Task A_tenant_users_session_is_live_for_the_rotation_check_from_a_scope_with_no_tenant_until_it_is_revoked()
    {
        await ResetAsync();
        Guid ann;
        RefreshIssue issued;
        await using (var tenant = NewScope(new TenantId("acme")))
        {
            ann = (await tenant.Users.CreateAsync("rotation-ann", "pw")).UserId!.Value;
            issued = await tenant.RefreshTokens.IssueAsync(ann);
        }

        await using var noTenant = NewScope(tenant: null);   // a refresh with no JWT: the rotation resolves the owner by hash match
        Assert.True((await noTenant.RefreshTokens.ValidateAndRotateAsync(issued.RawToken)).TryGetSuccess(out _, out var next));
        Assert.True(await noTenant.RefreshTokens.IsSessionLiveForRotationAsync(ann, issued.FamilyId));
        Assert.False(await noTenant.RefreshTokens.IsSessionLiveAsync(ann, issued.FamilyId));   // the caller-facing check stays ambient-only

        await noTenant.RefreshTokens.RevokeAsync(next.RawToken, allForUser: false);
        Assert.False(await noTenant.RefreshTokens.IsSessionLiveForRotationAsync(ann, issued.FamilyId));
    }

    [Fact]
    public async Task A_session_is_live_for_its_own_user_across_a_rotation_and_not_after_revocation_reuse_expiry_or_for_a_stranger()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock);
        var ann = (await s.Users.CreateAsync("live-ann", "pw")).UserId!.Value;
        var bob = (await s.Users.CreateAsync("live-bob", "pw")).UserId!.Value;
        var live = await s.RefreshTokens.IssueAsync(ann);

        Assert.True(await s.RefreshTokens.IsSessionLiveAsync(ann, live.FamilyId));
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(bob, live.FamilyId));            // another user's family
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(ann, Guid.NewGuid()));           // unknown id
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(Guid.NewGuid(), live.FamilyId)); // unknown user

        // A rotated family is live through its successor even though the parent is consumed.
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(live.RawToken)).TryGetSuccess(out _, out var successor));
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(successor.RawToken)).TryGetSuccess(out _, out _));
        Assert.True(await s.RefreshTokens.IsSessionLiveAsync(ann, live.FamilyId));

        // Replaying a consumed token revokes the whole family.
        await s.RefreshTokens.ValidateAndRotateAsync(live.RawToken);
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(ann, live.FamilyId));

        var revoked = await s.RefreshTokens.IssueAsync(ann);
        Assert.True(await s.RefreshTokens.IsSessionLiveAsync(ann, revoked.FamilyId));
        await s.RefreshTokens.RevokeAllForUserAsync(ann);
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(ann, revoked.FamilyId));

        var aging = await s.RefreshTokens.IssueAsync(ann);
        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromDays(15)); // past the 14-day default lifetime
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(ann, aging.FamilyId));
    }

    [Fact]
    public async Task A_session_of_another_tenant_is_not_live_from_this_tenants_scope()
    {
        await ResetAsync();
        Guid userId;
        Guid family;
        await using (var other = NewScope(new TenantId("globex")))
        {
            userId = (await other.Users.CreateAsync("live-gus", "pw")).UserId!.Value;
            family = (await other.RefreshTokens.IssueAsync(userId)).FamilyId;
            Assert.True(await other.RefreshTokens.IsSessionLiveAsync(userId, family));
        }

        await using var acme = NewScope(new TenantId("acme"));
        Assert.False(await acme.RefreshTokens.IsSessionLiveAsync(userId, family));
    }

    [Fact]
    public async Task Refresh_rejects_an_expired_token()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock);
        var u = await s.Users.CreateAsync("rt-expire", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);

        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromDays(15)); // past the 14-day default RefreshTokenLifetime
        var result = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public async Task Refresh_replay_of_consumed_token_revokes_family_even_after_expiry()
    {
        await ResetAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-06-15T00:00:00Z"));
        await using var s = NewScope(new TenantId("acme"), timeProvider: clock);
        var u = await s.Users.CreateAsync("rt-expire-reuse", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);
        await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken); // consumes original

        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromDays(15)); // original is now also expired
        // Reuse check precedes expiry: replaying the consumed original must still be ReuseDetected.
        var replay = await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken);
        Assert.Equal(RefreshOutcome.ReuseDetected, replay.Outcome);
    }

    [Fact]
    public async Task Refresh_after_owner_soft_deleted_returns_invalid()
    {
        // Tenant isolation by construction: ValidateAndRotateAsync resolves the owner in scope BEFORE
        // acting on the token. A soft-deleted (or out-of-scope) owner does not resolve, so the token —
        // including a replayed consumed one — returns Invalid rather than triggering a family-revoke
        // write. Accepted tradeoff: a deleted account's replayed consumed token does not emit the
        // reuse/theft signal (its tokens are already unusable for authentication).
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var u = await s.Users.CreateAsync("rt-deleted", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);
        await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken); // consume original
        Assert.True((await s.Users.DeleteAsync(u.UserId!.Value)).Succeeded);      // soft-delete owner

        Assert.Equal(RefreshOutcome.Invalid, (await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).Outcome);
    }

    [Fact]
    public async Task Revoke_unknown_token_is_a_safe_noop()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var u = await s.Users.CreateAsync("rt-revoke-unknown", "pw");
        var issue = await s.RefreshTokens.IssueAsync(u.UserId!.Value);

        await s.RefreshTokens.RevokeAsync("garbage-not-a-real-token", allForUser: false); // must not throw
        // The real token is untouched and still rotates.
        Assert.Equal(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(issue.RawToken)).Outcome);
    }

    [Fact]
    public async Task Concurrent_rotation_of_same_token_rotates_exactly_once()
    {
        await ResetAsync();
        Guid userId;
        string raw;
        await using (var seed = NewScope(new TenantId("acme")))
        {
            userId = (await seed.Users.CreateAsync("rt-concurrent", "pw")).UserId!.Value;
            raw = (await seed.RefreshTokens.IssueAsync(userId)).RawToken;
        }

        // Two independent scopes = two UoWs/connections racing the same token.
        await using var a = NewScope(new TenantId("acme"));
        await using var b = NewScope(new TenantId("acme"));
        var results = await Task.WhenAll(
            a.RefreshTokens.ValidateAndRotateAsync(raw),
            b.RefreshTokens.ValidateAndRotateAsync(raw));

        var successes = results.Count(r => r.Outcome == RefreshOutcome.Success);
        Assert.Equal(1, successes);                                   // exactly one rotation won
        // The loser is timing-dependent but never a second Success: it is either Invalid (the rotations
        // interleaved → unique-index violation on the successor insert) or ReuseDetected (they serialized →
        // the loser sees the now-consumed parent and revokes the family, the designed theft signal).
        Assert.All(results.Where(r => r.Outcome != RefreshOutcome.Success),
            r => Assert.Contains(r.Outcome, new[] { RefreshOutcome.Invalid, RefreshOutcome.ReuseDetected }));
    }

    [Fact] // existing link → same user, no create/link
    public async Task External_existing_link_returns_same_user()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));

        var first = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-1", "ext1@acme.test", true, "Ext One"));
        Assert.True(first.WasCreated);
        Assert.True(first.WasLinked);

        var second = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-1", "ext1@acme.test", true, "Ext One"));
        Assert.Equal(first.User.Id, second.User.Id);
        Assert.False(second.WasCreated);
        Assert.False(second.WasLinked);
    }

    [Fact] // coord #0226: Identity must not store or log ExternalIdentity.DisplayName; hosts rely on it to erase a name on their own side only
    public async Task External_display_name_is_neither_stored_nor_logged()
    {
        const string Marker = "DisplayNameMarker-7f3a9c1e";
        await ResetAsync();
        var logs = new CapturingLoggerProvider();
        await using var s = NewScope(new TenantId("acme"), configureServices: services =>
        {
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(logs);
            services.Configure<Microsoft.Extensions.Logging.LoggerFilterOptions>(o => o.MinLevel = Microsoft.Extensions.Logging.LogLevel.Trace);
        });

        var created = await s.ExternalLogins.ResolveOrProvisionAsync(new ExternalIdentity("Partner", "3:member-1", null, false, Marker));
        await s.ExternalLogins.ResolveOrProvisionAsync(new ExternalIdentity("Partner", "3:member-1", null, false, Marker));

        Assert.True(created.WasCreated);
        var stored = await ReadAllTextAsync();
        Assert.NotEmpty(stored); // the scan found the rows, so an empty result cannot pass for "not stored"
        Assert.DoesNotContain(stored, v => v.Contains(Marker, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, m => m.Contains(Marker, StringComparison.Ordinal));
    }

    [Fact] // verified-email match → link to existing user
    public async Task External_verified_email_links_existing_user()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));

        var seeded = await s.Users.CreateAsync("emailowner", "pw", "owner@acme.test");
        Assert.True(seeded.Succeeded);

        var result = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-link", "owner@acme.test", true, null));
        Assert.Equal(seeded.UserId, result.User.Id);
        Assert.False(result.WasCreated);
        Assert.True(result.WasLinked);
    }

    [Fact] // no match → create
    public async Task External_no_match_creates_user()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));

        var result = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-new", "new@acme.test", true, null));
        Assert.True(result.WasCreated);
        Assert.True(result.WasLinked);
        Assert.NotEqual(Guid.Empty, result.User.Id);
    }

    [Fact] // unverified email → create, never link
    public async Task External_unverified_email_never_links()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));

        var seeded = await s.Users.CreateAsync("verifiedowner", "pw", "v@acme.test");
        Assert.True(seeded.Succeeded);

        var result = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-unverified", "v@acme.test", false, null));
        Assert.True(result.WasCreated);
        Assert.True(result.WasLinked);
        Assert.NotEqual(seeded.UserId, result.User.Id);   // a different, freshly provisioned user
    }

    [Fact] // tenant isolation: a link created in tenant A is not seen in tenant B
    public async Task External_link_is_tenant_isolated()
    {
        await ResetAsync();
        Guid userInA;
        await using (var a = NewScope(new TenantId("a")))
        {
            var first = await a.ExternalLogins.ResolveOrProvisionAsync(
                new ExternalIdentity("Google", "shared-sub", "shared@x.test", true, null));
            userInA = first.User.Id;
        }

        await using (var b = NewScope(new TenantId("b")))
        {
            var inB = await b.ExternalLogins.ResolveOrProvisionAsync(
                new ExternalIdentity("Google", "shared-sub", "shared@x.test", true, null));
            Assert.NotEqual(userInA, inB.User.Id);   // tenant b does not see tenant a's link → new user
            Assert.True(inB.WasCreated);
        }
    }

    [Fact] // concurrency: a lost provision race re-resolves to the winner's user instead of throwing 500
    public async Task External_provision_race_falls_back_to_existing_user()
    {
        await ResetAsync();
        var tenant = new TenantId("acme");

        // The "winner" — a user a concurrent first-login would have provisioned and linked.
        Guid winnerUserId;
        await using (var seed = NewScope(tenant))
        {
            var w = await seed.Users.CreateExternalUserAsync("race-winner", null, false);
            Assert.True(w.Succeeded);
            winnerUserId = w.UserId!.Value;
        }

        // Simulate the race: a decorating IUserService commits the winner's (provider, subject) link in an
        // independent scope *after* the service's link lookup missed but *before* its own CreateLinkAsync —
        // the exact window the filtered-unique index guards. The decorator runs once.
        await using (var s = NewScope(tenant, configureServices: ConfigureRaceWinner))
        {
            var result = await s.ExternalLogins.ResolveOrProvisionAsync(
                new ExternalIdentity("Google", "race-sub", null, false, null));

            // The UniqueConstraintException path re-resolved the winner instead of surfacing a 500.
            Assert.Equal(winnerUserId, result.User.Id);
            Assert.False(result.WasCreated);
            Assert.False(result.WasLinked);
        }

        // Exactly one link exists, and the rolled-back loser user never persisted.
        await using (var verify = NewScope(tenant))
        {
            var link = await verify.Links.FirstOrDefaultAsync(
                new Themia.Modules.Identity.Specifications.ExternalLoginByProviderKeySpec("google", "race-sub"));
            Assert.NotNull(link);
            Assert.Equal(winnerUserId, link!.UserId);
        }

        void ConfigureRaceWinner(IServiceCollection services)
        {
            services.Decorate<IUserService>((inner, sp) =>
                new RaceWinnerUserService(inner, sp, winnerUserId, "google", "race-sub"));
        }
    }

    // ---- coord #0135: link / unlink / list / find, and revoke-all by user id --------------------

    [Fact] // the round trip an adopter actually runs, on the real schema and both data peers
    public async Task Link_list_and_unlink_round_trip()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("linker", "pw")).UserId!.Value;

        Assert.Equal(ExternalLoginLinkOutcome.Linked,
            (await s.Linking.LinkAsync(user, new ExternalIdentity("LINE", "ln-1", null, false, null))).Outcome);
        Assert.Equal(ExternalLoginLinkOutcome.Linked,
            (await s.Linking.LinkAsync(user, new ExternalIdentity("Telegram", "tg-1", null, false, null))).Outcome);

        var logins = await s.Linking.GetLoginsAsync(user);
        Assert.Equal(["line", "telegram"], logins.Select(l => l.Provider));
        Assert.Equal(user, (await s.Linking.FindUserByLoginAsync("telegram", "tg-1"))?.Id);

        Assert.Equal(ExternalLoginUnlinkOutcome.Unlinked, (await s.Linking.UnlinkAsync(user, "telegram")).Outcome);
        Assert.Equal("line", Assert.Single(await s.Linking.GetLoginsAsync(user)).Provider);
        Assert.Null(await s.Linking.FindUserByLoginAsync("telegram", "tg-1"));
    }

    [Fact] // an identity is never moved between users, on the real unique index
    public async Task Link_refuses_an_identity_owned_by_another_user()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var owner = (await s.Users.CreateAsync("owner", "pw")).UserId!.Value;
        var thief = (await s.Users.CreateAsync("thief", "pw")).UserId!.Value;
        var identity = new ExternalIdentity("telegram", "tg-owned", null, false, null);
        await s.Linking.LinkAsync(owner, identity);

        var result = await s.Linking.LinkAsync(thief, identity);

        Assert.Equal(ExternalLoginLinkOutcome.LinkedToAnotherUser, result.Outcome);
        Assert.Equal(owner, (await s.Linking.FindUserByLoginAsync("telegram", "tg-owned"))?.Id);
    }

    [Fact] // concurrency: a lost link race is answered with the winner, not a 500
    public async Task Link_race_loser_answers_with_the_winner()
    {
        await ResetAsync();
        var tenant = new TenantId("acme");
        Guid winner, loser;
        await using (var seed = NewScope(tenant))
        {
            winner = (await seed.Users.CreateAsync("link-winner", "pw")).UserId!.Value;
            loser = (await seed.Users.CreateAsync("link-loser", "pw")).UserId!.Value;
        }

        // The before-link hook runs after the ownership check and before the insert — the exact window the
        // unique index guards. Committing the winner's link there, in its own scope, makes the loser's
        // insert violate the index on the real engine.
        await using (var s = NewScope(tenant, configureServices: services =>
            services.AddScoped<IUserLifecycleHooks>(sp => new RaceInjectingHooks(sp, winner, "telegram", "tg-race"))))
        {
            var result = await s.Linking.LinkAsync(loser, new ExternalIdentity("telegram", "tg-race", null, false, null));

            Assert.Equal(ExternalLoginLinkOutcome.LinkedToAnotherUser, result.Outcome);
        }

        await using (var verify = NewScope(tenant))
        {
            Assert.Equal(winner, (await verify.Linking.FindUserByLoginAsync("telegram", "tg-race"))?.Id);
            Assert.Empty(await verify.Linking.GetLoginsAsync(loser));
        }
    }

    [Fact] // coord #0233: the holder's link moves to the claimant in one transaction, on the real schema
    public async Task Link_replacing_holder_moves_the_link_from_the_stub_to_the_claimant()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var stub = (await s.Users.CreateAsync("stub", "pw")).UserId!.Value;
        var claimant = (await s.Users.CreateAsync("claimant", "pw")).UserId!.Value;
        var identity = new ExternalIdentity("telegram", "tg-swap", null, false, null);
        await s.Linking.LinkAsync(stub, identity);

        var result = await s.Linking.LinkReplacingHolderAsync(claimant, identity, stub);

        Assert.Equal(ExternalLoginLinkOutcome.Linked, result.Outcome);
        Assert.Equal(claimant, (await s.Linking.FindUserByLoginAsync("telegram", "tg-swap"))?.Id);
        Assert.Empty(await s.Linking.GetLoginsAsync(stub));
    }

    [Fact] // coord #0233: a holder other than the expected one is never displaced
    public async Task Link_replacing_holder_refuses_when_someone_else_holds_the_identity()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var stub = (await s.Users.CreateAsync("stub", "pw")).UserId!.Value;
        var owner = (await s.Users.CreateAsync("owner", "pw")).UserId!.Value;
        var claimant = (await s.Users.CreateAsync("claimant", "pw")).UserId!.Value;
        var identity = new ExternalIdentity("telegram", "tg-owned", null, false, null);
        await s.Linking.LinkAsync(owner, identity);

        var result = await s.Linking.LinkReplacingHolderAsync(claimant, identity, stub);

        Assert.Equal(ExternalLoginLinkOutcome.LinkedToAnotherUser, result.Outcome);
        Assert.Equal(owner, (await s.Linking.FindUserByLoginAsync("telegram", "tg-owned"))?.Id);
    }

    [Fact] // coord #0233: a holder in the platform partition is not writable from a tenant scope
    public async Task Link_replacing_holder_does_not_displace_a_platform_partition_holder()
    {
        await ResetAsync();
        Guid platformHolder;
        var identity = new ExternalIdentity("telegram", "tg-platform", null, false, null);
        await using (var platform = NewScope(tenant: null))
        {
            platformHolder = (await platform.Users.CreateAsync("platform-holder", "pw")).UserId!.Value;
            Assert.Equal(ExternalLoginLinkOutcome.Linked, (await platform.Linking.LinkAsync(platformHolder, identity)).Outcome);
        }

        await using var s = NewScope(new TenantId("acme"));
        var claimant = (await s.Users.CreateAsync("claimant", "pw")).UserId!.Value;

        var result = await s.Linking.LinkReplacingHolderAsync(claimant, identity, platformHolder);

        Assert.Equal(ExternalLoginLinkOutcome.LinkedToAnotherUser, result.Outcome);
        Assert.Empty(await s.Linking.GetLoginsAsync(claimant));
    }

    [Fact] // coord #0233: with no tenant at all, the holder's link is a platform row and the swap must still write it
    public async Task Link_replacing_holder_swaps_inside_the_platform_scope()
    {
        await ResetAsync();
        var identity = new ExternalIdentity("telegram", "tg-platform-swap", null, false, null);
        await using var s = NewScope(tenant: null);
        var stub = (await s.Users.CreateAsync("platform-stub", "pw")).UserId!.Value;
        var claimant = (await s.Users.CreateAsync("platform-claimant", "pw")).UserId!.Value;
        Assert.Equal(ExternalLoginLinkOutcome.Linked, (await s.Linking.LinkAsync(stub, identity)).Outcome);

        var result = await s.Linking.LinkReplacingHolderAsync(claimant, identity, stub);

        Assert.Equal(ExternalLoginLinkOutcome.Linked, result.Outcome);
        Assert.Empty(await s.Linking.GetLoginsAsync(stub));
        Assert.Single(await s.Linking.GetLoginsAsync(claimant));
    }

    [Fact] // coord #0233: a rival commits its swap between our re-read and our delete — our DELETE matches no row
    public async Task Link_replacing_holder_race_loser_answers_with_the_winner_and_does_not_throw()
    {
        await ResetAsync();
        var tenant = new TenantId("acme");
        Guid stub, winner, loser;
        var identity = new ExternalIdentity("telegram", "tg-swap-race", null, false, null);
        await using (var seed = NewScope(tenant))
        {
            stub = (await seed.Users.CreateAsync("race-stub", "pw")).UserId!.Value;
            winner = (await seed.Users.CreateAsync("swap-winner", "pw")).UserId!.Value;
            loser = (await seed.Users.CreateAsync("swap-loser", "pw")).UserId!.Value;
            await seed.Linking.LinkAsync(stub, identity);
        }

        var rivalHasRun = new int[1]; // shared: every scope builds its own decorator, only one may race
        await using (var s = NewScope(tenant, configureServices: services =>
            services.Decorate<IUnitOfWork>((inner, sp) => new SwapRivalUnitOfWork(inner, sp, winner, identity, stub, rivalHasRun))))
        {
            var result = await s.Linking.LinkReplacingHolderAsync(loser, identity, stub);

            Assert.Equal(ExternalLoginLinkOutcome.LinkedToAnotherUser, result.Outcome);
        }

        await using (var verify = NewScope(tenant))
        {
            Assert.Equal(winner, (await verify.Linking.FindUserByLoginAsync("telegram", "tg-swap-race"))?.Id);
            Assert.Empty(await verify.Linking.GetLoginsAsync(loser));
        }
    }

    [Fact] // the batch path is a collection Contains, which Dapper must translate to IN rather than refuse
    public async Task Logins_for_users_are_fetched_in_one_call()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var a = (await s.Users.CreateAsync("batch-a", "pw")).UserId!.Value;
        var b = (await s.Users.CreateAsync("batch-b", "pw")).UserId!.Value;
        var c = (await s.Users.CreateAsync("batch-c", "pw")).UserId!.Value;
        await s.Linking.LinkAsync(a, new ExternalIdentity("line", "ln-a", null, false, null));
        await s.Linking.LinkAsync(a, new ExternalIdentity("telegram", "tg-a", null, false, null));
        await s.Linking.LinkAsync(b, new ExternalIdentity("line", "ln-b", null, false, null));

        var map = await s.Linking.GetLoginsForUsersAsync([a, b, c]);

        Assert.Equal(2, map.Count);
        Assert.Equal(["ln-a", "tg-a"], map[a].Select(l => l.Subject));
        Assert.Equal("ln-b", Assert.Single(map[b]).Subject);
        Assert.False(map.ContainsKey(c));
    }

    [Fact] // opsezy's configuration: a fixed platform scope, TenantId = null throughout
    public async Task Linking_works_in_the_platform_scope()
    {
        await ResetAsync();
        await using var s = NewScope(tenant: null);
        var user = (await s.Users.CreateAsync("platform-linker", "pw")).UserId!.Value;

        Assert.Equal(ExternalLoginLinkOutcome.Linked,
            (await s.Linking.LinkAsync(user, new ExternalIdentity("line", "ln-p", null, false, null))).Outcome);
        Assert.Equal(ExternalLoginLinkOutcome.Linked,
            (await s.Linking.LinkAsync(user, new ExternalIdentity("telegram", "tg-p", null, false, null))).Outcome);

        Assert.Equal(2, (await s.Linking.GetLoginsAsync(user)).Count);
        Assert.Equal(2, (await s.Linking.GetLoginsForUsersAsync([user]))[user].Count);
        Assert.Equal(user, (await s.Linking.FindUserByLoginAsync("line", "ln-p"))?.Id);
        Assert.Equal(ExternalLoginUnlinkOutcome.Unlinked, (await s.Linking.UnlinkAsync(user, "line")).Outcome);
        Assert.Equal("telegram", Assert.Single(await s.Linking.GetLoginsAsync(user)).Provider);
    }

    [Fact] // a tenant cannot see, list or unlink another tenant's identities
    public async Task Linking_is_tenant_isolated()
    {
        await ResetAsync();
        Guid userInA;
        await using (var a = NewScope(new TenantId("a")))
        {
            userInA = (await a.Users.CreateAsync("iso-a", "pw")).UserId!.Value;
            await a.Linking.LinkAsync(userInA, new ExternalIdentity("telegram", "tg-iso", null, false, null));
        }

        await using var b = NewScope(new TenantId("b"), allowPlatformLogin: false);
        Assert.Null(await b.Linking.FindUserByLoginAsync("telegram", "tg-iso"));
        Assert.Empty(await b.Linking.GetLoginsAsync(userInA));
        Assert.Empty(await b.Linking.GetLoginsForUsersAsync([userInA]));
        Assert.Equal(ExternalLoginUnlinkOutcome.UserNotFound, (await b.Linking.UnlinkAsync(userInA, "telegram")).Outcome);
    }

    [Fact] // a platform user reached from a tenant scope with platform sign-in off: an outcome, not a unique-index exception
    public async Task Relinking_a_platform_user_from_a_tenant_scope_is_idempotent()
    {
        await ResetAsync();
        Guid admin;
        await using (var platform = NewScope(tenant: null))
        {
            admin = (await platform.Users.CreateAsync("platform-admin", "pw")).UserId!.Value;
        }

        await using var s = NewScope(new TenantId("acme"), allowPlatformLogin: false);
        var identity = new ExternalIdentity("telegram", "tg-admin", null, false, null);

        Assert.Equal(ExternalLoginLinkOutcome.Linked, (await s.Linking.LinkAsync(admin, identity)).Outcome);
        Assert.Equal(ExternalLoginLinkOutcome.AlreadyLinkedToUser, (await s.Linking.LinkAsync(admin, identity)).Outcome);
        Assert.Equal("tg-admin", Assert.Single((await s.Linking.GetLoginsForUsersAsync([admin]))[admin]).Subject);
    }

    [Fact] // revoke-all without a token in hand: the path after unlinking a compromised channel
    public async Task Revoke_all_for_user_by_id_ends_every_session()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("rt-by-id", "pw")).UserId!.Value;
        var bystander = (await s.Users.CreateAsync("rt-by-id-bystander", "pw")).UserId!.Value;
        var first = await s.RefreshTokens.IssueAsync(user);
        var second = await s.RefreshTokens.IssueAsync(user);
        var theirs = await s.RefreshTokens.IssueAsync(bystander);

        var revoked = await s.RefreshTokens.RevokeAllForUserAsync(user);

        Assert.Equal(2, revoked);
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(first.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(theirs.RawToken)).Outcome);
    }

    [Fact] // a user id from another tenant revokes nothing
    public async Task Revoke_all_for_user_by_id_is_tenant_scoped()
    {
        await ResetAsync();
        Guid userInA;
        RefreshIssue tokenInA;
        await using (var a = NewScope(new TenantId("a")))
        {
            userInA = (await a.Users.CreateAsync("rt-iso-a", "pw")).UserId!.Value;
            tokenInA = await a.RefreshTokens.IssueAsync(userInA);
        }

        await using (var b = NewScope(new TenantId("b"), allowPlatformLogin: false))
        {
            Assert.Equal(0, await b.RefreshTokens.RevokeAllForUserAsync(userInA));
        }

        await using (var a = NewScope(new TenantId("a")))
        {
            Assert.Equal(RefreshOutcome.Success, (await a.RefreshTokens.ValidateAndRotateAsync(tokenInA.RawToken)).Outcome);
        }
    }

    [Fact] // PDPA erasure: the row stays as a tombstone, every personal child row goes, the provider id is free again
    public async Task Anonymise_scrubs_the_user_and_deletes_children()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("anon-me", "pw", "anon@x.com")).UserId!.Value;
        var bystander = (await s.Users.CreateAsync("anon-bystander", "pw", "by@x.com")).UserId!.Value;
        await s.Users.SetPhoneNumberAsync(user, "+66812345678");
        var role = (await s.Roles.CreateAsync("Editor"))!.Value;
        await s.Roles.AssignRoleAsync(user, role);
        await s.Claims.AddUserClaimAsync(user, "app:nickname", "Anon Me");
        var resetToken = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);
        await s.Linking.LinkAsync(user, new ExternalIdentity("LINE", "ln-anon", null, false, null));
        var first = await s.RefreshTokens.IssueAsync(user);
        var second = (await s.RefreshTokens.ValidateAndRotateAsync(first.RawToken)).TryGetSuccess(out _, out var r2) ? r2 : throw new InvalidOperationException();
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).TryGetSuccess(out _, out _));
        var theirs = await s.RefreshTokens.IssueAsync(bystander);
        var now = DateTimeOffset.UtcNow;
        SessionSecondFactor Proof(Guid owner) => new()
        {
            Id = Guid.NewGuid(), UserId = owner, Amr = "otp mfa", Strength = SessionProofStrength.Strong,
            AuthenticatedAt = now, Restriction = SessionRestriction.None, CreatedAt = now, UpdatedAt = now,
        };
        await s.SessionProofRows.AddAsync(Proof(user));
        await s.SessionProofRows.AddAsync(Proof(bystander));
        await s.UnitOfWork.SaveChangesAsync();

        var result = await s.Anonymiser.AnonymiseAsync(user);

        Assert.Equal(AnonymiseOutcome.Anonymised, result.Outcome);
        var row = await s.Users.FindByIdAsync(user);
        Assert.NotNull(row);
        Assert.Equal($"anonymised-{user:N}", row!.UserName);
        Assert.Null(row.Email);
        Assert.Null(row.PhoneNumber);
        Assert.Null(row.PasswordHash);
        Assert.False(row.IsActive);
        Assert.False(row.IsDeleted);
        Assert.Empty(await s.RefreshRows.ListAsync(new WhereSpec<RefreshToken>(t => t.UserId == user)));
        Assert.Empty(await s.SessionProofRows.ListAsync(new WhereSpec<SessionSecondFactor>(p => p.UserId == user)));
        Assert.Single(await s.SessionProofRows.ListAsync(new WhereSpec<SessionSecondFactor>(p => p.UserId == bystander)));
        Assert.Empty(await s.ClaimRows.ListAsync(new WhereSpec<UserClaim>(c => c.UserId == user)));
        Assert.Empty(await s.Linking.GetLoginsAsync(user));
        Assert.NotEqual(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(theirs.RawToken)).Outcome);
        Assert.Equal("by@x.com", (await s.Users.FindByIdAsync(bystander))!.Email);
        Assert.Equal(ExternalLoginLinkOutcome.Linked,
            (await s.Linking.LinkAsync(bystander, new ExternalIdentity("LINE", "ln-anon", null, false, null))).Outcome);
        _ = resetToken;
    }

    [Fact] // coord #0198: a password change kills the user's live reset links, through the DI-built IUserService
    public async Task Password_change_voids_live_reset_tokens_of_that_user_only()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("reset-me", "pw", "reset@x.com")).UserId!.Value;
        var other = (await s.Users.CreateAsync("reset-other", "pw", "other@x.com")).UserId!.Value;
        var resetA = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);
        var resetB = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);
        var confirm = await s.Tokens.GenerateAsync(user, TokenPurpose.EmailConfirm);
        var theirs = await s.Tokens.GenerateAsync(other, TokenPurpose.PasswordReset);

        Assert.True((await s.Users.SetPasswordAsync(user, "new-pw")).Succeeded);

        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, resetA));
        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, resetB));
        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(user, TokenPurpose.EmailConfirm, confirm));
        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(other, TokenPurpose.PasswordReset, theirs));
    }

    [Fact] // the reset endpoint consumes the presented link, then sets the password: that order must still work
    public async Task Consume_then_set_password_succeeds_and_kills_the_sibling_link()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("reset-flow", "pw", "flow@x.com")).UserId!.Value;
        var presented = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);
        var sibling = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);

        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, presented));
        Assert.True((await s.Users.SetPasswordAsync(user, "new-pw")).Succeeded);

        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, sibling));
        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, presented));
    }

    private const string AppBcryptHash = "$2a$11$abcdefghijklmnopqrstuuABCDEFGHIJKLMNOPQRSTUVWXYZ01234";

    [Fact] // coord #0202: the app's own hash is stored verbatim, and the same write kills that user's live reset links
    public async Task SetPasswordHash_stores_the_hash_verbatim_and_voids_live_reset_tokens_of_that_user_only()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        Assert.Same(s.Users, s.PasswordHashes);
        var user = (await s.Users.CreateAsync("mirror-me", "pw", "mirror@x.com")).UserId!.Value;
        var other = (await s.Users.CreateAsync("mirror-other", "pw", "mirror-other@x.com")).UserId!.Value;
        var reset = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);
        var confirm = await s.Tokens.GenerateAsync(user, TokenPurpose.EmailConfirm);
        var theirs = await s.Tokens.GenerateAsync(other, TokenPurpose.PasswordReset);
        var stamp = (await s.Users.FindByIdAsync(user))!.SecurityStamp;

        Assert.True((await s.PasswordHashes.SetPasswordHashAsync(user, AppBcryptHash)).Succeeded);

        var row = (await s.Users.FindByIdAsync(user))!;
        Assert.Equal(AppBcryptHash, row.PasswordHash);
        Assert.NotEqual(stamp, row.SecurityStamp);
        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, reset));
        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(user, TokenPurpose.EmailConfirm, confirm));
        Assert.Equal(TokenConsumeResult.Success, await s.Tokens.ConsumeAsync(other, TokenPurpose.PasswordReset, theirs));
    }

    [Fact] // coord #0202: a null hash clears the password and still kills the reset links
    public async Task SetPasswordHash_null_clears_the_password_and_voids_live_reset_tokens()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("clear-me", "pw", "clear@x.com")).UserId!.Value;
        var reset = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);

        Assert.True((await s.PasswordHashes.SetPasswordHashAsync(user, null)).Succeeded);

        Assert.Null((await s.Users.FindByIdAsync(user))!.PasswordHash);
        Assert.Equal(TokenConsumeResult.AlreadyConsumed, await s.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, reset));
    }

    [Fact] // coord #0202: inside the caller's transaction a rollback undoes the hash AND the void, so a failed sync loses nothing
    public async Task SetPasswordHash_rolled_back_with_the_callers_transaction_leaves_hash_and_token_untouched()
    {
        await ResetAsync();
        var seen = new MutationRecorder();
        await using var s = NewScope(
            new TenantId("acme"), configureServices: services => services.AddSingleton<IIdentityEventObserver>(seen));
        var user = (await s.Users.CreateAsync("rollback-me", "pw", "rollback@x.com")).UserId!.Value;
        var before = (await s.Users.FindByIdAsync(user))!.PasswordHash;
        var reset = await s.Tokens.GenerateAsync(user, TokenPurpose.PasswordReset);

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            Assert.True((await s.PasswordHashes.SetPasswordHashAsync(user, AppBcryptHash)).Succeeded);
            await tx.RollbackAsync();
        }

        // Pinned, not endorsed: observers are told when the call returns, before the caller's commit (see the XML doc).
        Assert.Contains((user, UserMutation.Password), seen.Mutations);
        await using var fresh = NewScope(new TenantId("acme"));
        Assert.Equal(before, (await fresh.Users.FindByIdAsync(user))!.PasswordHash);
        Assert.Equal(TokenConsumeResult.Success, await fresh.Tokens.ConsumeAsync(user, TokenPurpose.PasswordReset, reset));
    }

    [Fact] // coord #0202 plan review: another writer lands between the load and the save, inside the caller's transaction
    public async Task SetPasswordHash_inside_a_transaction_never_loses_a_concurrent_writers_column()
    {
        await ResetAsync();
        await using var setup = NewScope(new TenantId("acme"));
        var user = (await setup.Users.CreateAsync("race-me", "pw", "race@x.com")).UserId!.Value;
        var hooks = new BumpOnceHooks(async () =>
        {
            await using var other = NewScope(new TenantId("acme"));
            await other.Users.SetPhoneNumberAsync(user, "+66812345678");
        });
        await using var s = NewScope(new TenantId("acme"), configureServices: services =>
        {
            services.RemoveAll<IUserLifecycleHooks>();
            services.AddSingleton<IUserLifecycleHooks>(hooks);
        });

        UserMutationResult result;
        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            result = await s.PasswordHashes.SetPasswordHashAsync(user, AppBcryptHash);
            await tx.CommitAsync();
        }

        Assert.True(hooks.Passes >= 2, $"passes: {hooks.Passes}");   // the first save lost the race
        Assert.True(result.Succeeded, result.Outcome.ToString());   // one lost round, then the reload lands it
        await using var fresh = NewScope(new TenantId("acme"));
        var row = (await fresh.Users.FindByIdAsync(user))!;
        Assert.NotNull(row.PhoneNumber);   // the other writer's column survived
        Assert.Equal(AppBcryptHash, row.PasswordHash);
    }

    // Runs one side effect inside the first before-password hook, i.e. after the pass loaded the user.
    private sealed class BumpOnceHooks(Func<Task> bump) : IUserLifecycleHooks
    {
        private int fired;

        /// <summary>How many passes asked: more than one proves the stale save was retried.</summary>
        public int Passes { get; private set; }

        public async ValueTask<UserMutationDecision> OnBeforeSetPasswordAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            Passes++;
            if (Interlocked.Exchange(ref fired, 1) == 0)
            {
                await bump();
            }

            return UserMutationDecision.Allow();
        }
    }

    [Fact] // erasure must fire the password mutation (observers void reset/invite links on it) and a late redemption must not revive the row
    public async Task Anonymise_raises_the_password_mutation_and_the_tombstone_refuses_later_writes()
    {
        await ResetAsync();
        var seen = new MutationRecorder();
        await using var s = NewScope(
            new TenantId("acme"), configureServices: services => services.AddSingleton<IIdentityEventObserver>(seen));
        var user = (await s.Users.CreateAsync("erase-me", "pw", "erase@x.com")).UserId!.Value;
        await s.Users.SetPhoneNumberAsync(user, "+66812345678");

        Assert.Equal(AnonymiseOutcome.Anonymised, (await s.Anonymiser.AnonymiseAsync(user)).Outcome);

        Assert.Contains((user, UserMutation.Password | UserMutation.Anonymised), seen.Mutations);
        Assert.Equal(UserMutationOutcome.UserNotFound, (await s.Users.SetPasswordAsync(user, "revived")).Outcome);
        Assert.Equal(UserMutationOutcome.UserNotFound, (await s.Users.SetActiveAsync(user, true)).Outcome);
        Assert.Equal(UserMutationOutcome.UserNotFound, (await s.Users.SetEmailAsync(user, "back@x.com")).Outcome);
        Assert.Equal(UserMutationOutcome.UserNotFound, (await s.Users.SetPhoneNumberAsync(user, "+66899999999")).Outcome);
        var row = await s.Users.FindByIdAsync(user);
        Assert.Null(row!.PasswordHash);
        Assert.Null(row.Email);
        Assert.Null(row.PhoneNumber);
        Assert.False(row.IsActive);
    }

    [Fact] // a platform-scope challenge for the same phone is not the tenant user's: erasure must neither touch it nor fail on it
    public async Task Anonymise_leaves_a_global_challenge_with_the_same_phone_alone()
    {
        await ResetAsync();
        var phone = "+66899990000";
        Guid user;
        await using (var s = NewScope(new TenantId("acme")))
        {
            user = (await s.Users.CreateAsync("anon-global-otp", "pw")).UserId!.Value;
            await s.Users.SetPhoneNumberAsync(user, phone);
        }

        Guid globalRow = Guid.NewGuid();
        await using (var p = NewScope(null))
        {
            await p.OtpRows.AddAsync(new OtpLoginChallenge { Id = globalRow, TenantId = null, NormalizedPhoneNumber = phone, CodeHash = "x", CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) });
            await p.UnitOfWork.SaveChangesAsync();
        }

        await using (var s = NewScope(new TenantId("acme")))
        {
            Assert.Equal(AnonymiseOutcome.Anonymised, (await s.Anonymiser.AnonymiseAsync(user)).Outcome);
        }

        await using var check = NewScope(null);
        Assert.NotNull(await check.OtpRows.GetByIdAsync(globalRow));
    }

    [Fact] // a platform user (no tenant): the userless challenge of the platform scope goes with the phone, a tenant's challenge for the same phone stays
    public async Task Anonymise_of_a_platform_user_removes_the_platform_phone_challenge_and_keeps_a_tenants()
    {
        await ResetAsync();
        var phone = "+66899991111";
        Guid user;
        await using (var s = NewScope(null))
        {
            user = (await s.Users.CreateAsync("anon-platform-otp", "pw")).UserId!.Value;
            await s.Users.SetPhoneNumberAsync(user, phone);
        }

        Guid platformRow = Guid.NewGuid();
        Guid tenantRow = Guid.NewGuid();
        await using (var p = NewScope(null))
        {
            await p.OtpRows.AddAsync(new OtpLoginChallenge { Id = platformRow, TenantId = null, NormalizedPhoneNumber = phone, CodeHash = "x", CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) });
            await p.UnitOfWork.SaveChangesAsync();
        }

        await using (var t = NewScope(new TenantId("acme")))
        {
            await t.OtpRows.AddAsync(new OtpLoginChallenge { Id = tenantRow, TenantId = new TenantId("acme"), NormalizedPhoneNumber = phone, CodeHash = "x", CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) });
            await t.UnitOfWork.SaveChangesAsync();
        }

        await using (var s = NewScope(null))
        {
            Assert.Equal(AnonymiseOutcome.Anonymised, (await s.Anonymiser.AnonymiseAsync(user)).Outcome);
        }

        await using var checkPlatform = NewScope(null);
        Assert.Null(await checkPlatform.OtpRows.GetByIdAsync(platformRow));
        await using var checkTenant = NewScope(new TenantId("acme"));
        Assert.NotNull(await checkTenant.OtpRows.GetByIdAsync(tenantRow));
    }

    [Fact] // idempotent, and a concurrent double call leaves one clean tombstone either way
    public async Task Anonymise_is_idempotent_and_survives_a_concurrent_double_call()
    {
        await ResetAsync();
        Guid user;
        await using (var s = NewScope(new TenantId("acme")))
        {
            user = (await s.Users.CreateAsync("anon-twice", "pw", "twice@x.com")).UserId!.Value;
            await s.RefreshTokens.IssueAsync(user);
        }

        await using var a = NewScope(new TenantId("acme"));
        await using var b = NewScope(new TenantId("acme"));
        var both = await Task.WhenAll(a.Anonymiser.AnonymiseAsync(user), b.Anonymiser.AnonymiseAsync(user));

        Assert.All(both, r => Assert.True(r.Succeeded));
        await using var c = NewScope(new TenantId("acme"));
        Assert.Equal(AnonymiseOutcome.AlreadyAnonymised, (await c.Anonymiser.AnonymiseAsync(user)).Outcome);
        Assert.Equal($"anonymised-{user:N}", (await c.Users.FindByIdAsync(user))!.UserName);
    }

    [Fact] // another tenant's user and a platform user are invisible from the wrong scope; the platform user is erasable from its own
    public async Task Anonymise_is_tenant_scoped()
    {
        await ResetAsync();
        Guid inA;
        Guid platform;
        await using (var a = NewScope(new TenantId("a")))
        {
            inA = (await a.Users.CreateAsync("anon-iso-a", "pw", "a@x.com")).UserId!.Value;
        }

        await using (var p = NewScope(null))
        {
            platform = (await p.Users.CreateAsync("anon-root", "pw", "root@x.com")).UserId!.Value;
        }

        await using (var b = NewScope(new TenantId("b")))
        {
            Assert.Equal(AnonymiseOutcome.NotFound, (await b.Anonymiser.AnonymiseAsync(inA)).Outcome);
            Assert.Equal(AnonymiseOutcome.NotFound, (await b.Anonymiser.AnonymiseAsync(platform)).Outcome);
        }

        await using (var a = NewScope(new TenantId("a")))
        {
            Assert.Equal("a@x.com", (await a.Users.FindByIdAsync(inA))!.Email);
        }

        await using (var p = NewScope(null))
        {
            Assert.Equal(AnonymiseOutcome.Anonymised, (await p.Anonymiser.AnonymiseAsync(platform)).Outcome);
            Assert.Null((await p.Users.FindByIdAsync(platform))!.Email);
        }
    }

    [Fact] // a password reset ends sessions that predate it; the caller's own kept session follows the new stamp
    public async Task Refresh_follows_the_security_stamp_across_a_password_reset()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("stamp-user", "pw")).UserId!.Value;
        var kept = await s.RefreshTokens.IssueAsync(user);
        var other = await s.RefreshTokens.IssueAsync(user);
        var doomed = await s.RefreshTokens.IssueAsync(user);

        Assert.True((await s.Users.SetPasswordAsync(user, "new-pw")).Succeeded);
        Assert.False(await s.RefreshTokens.IsSessionLiveAsync(user, other.FamilyId));
        await s.Sessions.RevokeAllForUserExceptAsync(user, kept.FamilyId.ToString());

        Assert.Equal(RefreshOutcome.Success, (await s.RefreshTokens.ValidateAndRotateAsync(kept.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(other.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.ReuseDetected, (await s.RefreshTokens.ValidateAndRotateAsync(doomed.RawToken)).Outcome);
    }

    [Fact] // the swap that lost a race re-reads the CURRENT stamp even when this scope already tracks the user with the stale one
    public async Task A_stamp_swap_that_lost_a_race_swaps_again_from_the_current_stamp()
    {
        await ResetAsync();
        Guid user;
        RefreshIssue stale;
        await using (var setup = NewScope(new TenantId("acme")))
        {
            user = (await setup.Users.CreateAsync("stamp-race", "pw")).UserId!.Value;
            stale = await setup.RefreshTokens.IssueAsync(user);
        }

        await using var a = NewScope(new TenantId("acme"));
        var tracked = await a.UserRepo.GetByIdAsync(user);   // tracked with the stamp the role change read
        var readStamp = tracked!.SecurityStamp;

        RefreshIssue afterReset;
        await using (var b = NewScope(new TenantId("acme")))
        {
            Assert.True((await b.Users.SetPasswordAsync(user, "new-pw")).Succeeded);   // the competing commit
            afterReset = await b.RefreshTokens.IssueAsync(user);
        }

        await Themia.Modules.Identity.Services.RefreshStampBinding.RotateAndRebindAsync(
            a.UserRepo, a.RefreshRows, new Dictionary<Guid, string> { [user] = readStamp }, "swapped-stamp", CancellationToken.None);

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("swapped-stamp", (await check.UserRepo.GetByIdAsync(user))!.SecurityStamp);
        // Swapped from the current stamp (not forced): the session opened after the reset follows, the one the reset ended stays ended.
        Assert.Equal(RefreshOutcome.Success, (await check.RefreshTokens.ValidateAndRotateAsync(afterReset.RawToken)).Outcome);
        Assert.Equal(RefreshOutcome.Invalid, (await check.RefreshTokens.ValidateAndRotateAsync(stale.RawToken)).Outcome);
    }

    private async Task<Guid> SeedUserAsync(string name)
    {
        await using var setup = NewScope(new TenantId("acme"));
        return (await setup.Users.CreateAsync(name, "pw")).UserId!.Value;
    }

    [Fact] // the residual named in #415: a mutator loaded before an erasure must not restore PII onto the tombstone
    public async Task A_stale_save_after_an_erasure_conflicts_and_the_tombstone_stays_clean()
    {
        await ResetAsync();
        var user = await SeedUserAsync("stale-erased");
        await using var stale = NewScope(new TenantId("acme"));
        var loaded = (await stale.UserRepo.GetByIdAsync(user))!;

        await using (var eraser = NewScope(new TenantId("acme")))
        {
            Assert.Equal(AnonymiseOutcome.Anonymised, (await eraser.Anonymiser.AnonymiseAsync(user)).Outcome);
        }

        loaded.Email = "back@example.com";
        loaded.PasswordHash = "old-hash";
        loaded.IsActive = true;
        stale.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => stale.UnitOfWork.SaveChangesAsync());

        await using var check = NewScope(new TenantId("acme"));
        var row = (await check.UserRepo.GetByIdAsync(user))!;
        Assert.Equal($"anonymised-{user:N}", row.UserName);
        Assert.Null(row.Email);
        Assert.Null(row.PasswordHash);
        Assert.False(row.IsActive);
    }

    [Fact] // stamp revival: a stale full-row save after a bulk stamp rotation must not write the old stamp back
    public async Task A_stale_save_after_a_stamp_rotation_conflicts_and_the_new_stamp_stays()
    {
        await ResetAsync();
        var user = await SeedUserAsync("stale-stamp");
        await using var stale = NewScope(new TenantId("acme"));
        var loaded = (await stale.UserRepo.GetByIdAsync(user))!;
        var oldStamp = loaded.SecurityStamp;

        await using (var admin = NewScope(new TenantId("acme")))
        {
            await Themia.Modules.Identity.Services.RefreshStampBinding.RotateAndRebindAsync(
                admin.UserRepo, admin.RefreshRows, new Dictionary<Guid, string> { [user] = oldStamp }, "rotated-stamp", CancellationToken.None);
        }

        loaded.PhoneNumber = "+66811112222";
        stale.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => stale.UnitOfWork.SaveChangesAsync());

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("rotated-stamp", (await check.UserRepo.GetByIdAsync(user))!.SecurityStamp);
    }

    [Fact] // lock lifted: a stale save after the lockout CAS must not write lockout_end = NULL back
    public async Task A_stale_save_after_a_lockout_conflicts_and_the_lock_stays()
    {
        await ResetAsync();
        var user = await SeedUserAsync("stale-lock");
        await using var stale = NewScope(new TenantId("acme"));
        var loaded = (await stale.UserRepo.GetByIdAsync(user))!;

        var lockedUntil = DateTimeOffset.UtcNow.AddHours(1);
        await using (var attacker = NewScope(new TenantId("acme")))
        {
            var changed = await attacker.UserRepo.UpdateWhereAsync(
                new WhereSpec<User>(u => u.Id == user), set => set.Set(u => u.LockoutEnd, (DateTimeOffset?)lockedUntil));
            Assert.Equal(1, changed);
        }

        loaded.PhoneNumber = "+66811113333";
        stale.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => stale.UnitOfWork.SaveChangesAsync());

        await using var check = NewScope(new TenantId("acme"));
        Assert.NotNull((await check.UserRepo.GetByIdAsync(user))!.LockoutEnd);
    }

    [Fact] // after a Conflict the same scope can reload the user, see the current row and save the retry
    public async Task After_a_conflict_the_same_scope_reloads_the_current_row_and_the_retry_saves()
    {
        await ResetAsync();
        var user = await SeedUserAsync("conflict-reload");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (var other = NewScope(new TenantId("acme")))
        {
            await other.UserRepo.UpdateWhereAsync(
                new WhereSpec<User>(u => u.Id == user), set => set.Set(u => u.LockoutEnd, (DateTimeOffset?)DateTimeOffset.UtcNow.AddHours(1)));
        }

        var bystander = new User { UserName = "conflict-bystander", NormalizedUserName = "CONFLICT-BYSTANDER", PasswordHash = "x" };
        bystander.SetId(Guid.CreateVersion7());
        await s.UserRepo.AddAsync(bystander);   // staged in the same save that loses: it rolled back with it
        loaded.PhoneNumber = "+66811115555";
        s.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());

        var reloaded = (await s.UserRepo.GetByIdAsync(user))!;
        Assert.NotNull(reloaded.LockoutEnd);
        Assert.NotSame(loaded, reloaded);

        reloaded.PhoneNumber = "+66811115555";
        s.UserRepo.Update(reloaded);
        await s.UnitOfWork.SaveChangesAsync();

        await using var check = NewScope(new TenantId("acme"));
        var row = (await check.UserRepo.GetByIdAsync(user))!;
        Assert.Equal("+66811115555", row.PhoneNumber);
        Assert.NotNull(row.LockoutEnd);
        Assert.Null(await check.UserRepo.GetByIdAsync(bystander.Id));   // the failed save's other half did not leak into the retry
    }

    [Fact] // re-saving the SAME stale instance after a Conflict must conflict again, never overwrite the winner
    public async Task Re_saving_the_same_stale_instance_after_a_conflict_conflicts_again_and_the_winner_stays()
    {
        await ResetAsync();
        var user = await SeedUserAsync("conflict-same-instance");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (var winner = NewScope(new TenantId("acme")))
        {
            var won = (await winner.UserRepo.GetByIdAsync(user))!;
            won.PhoneNumber = "+66811116666";
            winner.UserRepo.Update(won);
            await winner.UnitOfWork.SaveChangesAsync();   // moves the row from the loaded version to loaded + 1
        }

        loaded.PhoneNumber = "+66811117777";
        s.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());

        s.UserRepo.Update(loaded);   // the caller retries with the instance it still holds
        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("+66811116666", (await check.UserRepo.GetByIdAsync(user))!.PhoneNumber);
    }

    /// <summary>
    /// A save inside a unit of work is accepted, a later step fails and the transaction rolls back: the row is
    /// still at the loaded version, so re-saving the held instance after a winner must conflict, not overwrite.
    /// The EF peers call this from a [Fact]; the Dapper peer is the residual named in the CHANGELOG.
    /// </summary>
    protected async Task Re_saving_a_held_instance_after_a_rolled_back_unit_of_work_conflicts_with_the_winner()
    {
        await ResetAsync();
        var user = await SeedUserAsync("rollback-held");
        await using var s = NewScope(new TenantId("acme"));
        var held = (await s.UserRepo.GetByIdAsync(user))!;

        await Assert.ThrowsAsync<InvalidOperationException>(() => s.UnitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            held.PhoneNumber = "+66811118888";
            s.UserRepo.Update(held);
            await s.UnitOfWork.SaveChangesAsync(ct);   // accepted: the instance is now one ahead of the row
            // A set-based write in the same transaction detaches the held instance from the tracker.
            await s.UserRepo.UpdateWhereAsync(new WhereSpec<User>(u => u.Id == user), set => set.Set(u => u.AccessFailedCount, 3), ct);
            throw new InvalidOperationException("a later step failed");
        }));

        await using (var winner = NewScope(new TenantId("acme")))
        {
            var won = (await winner.UserRepo.GetByIdAsync(user))!;
            Assert.Null(won.PhoneNumber);   // the rollback left the row as it was loaded
            won.PhoneNumber = "+66811119999";
            winner.UserRepo.Update(won);
            await winner.UnitOfWork.SaveChangesAsync();
        }

        s.UserRepo.Update(held);
        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("+66811119999", (await check.UserRepo.GetByIdAsync(user))!.PhoneNumber);
    }

    [Fact] // login bookkeeping must not keep an admin write losing its version check (incident response)
    public async Task Logins_do_not_move_the_version_so_a_user_loaded_before_them_still_saves()
    {
        await ResetAsync();
        var user = await SeedUserAsync("login-no-bump");
        await using var admin = NewScope(new TenantId("acme"));
        var loaded = (await admin.UserRepo.GetByIdAsync(user))!;

        await using (var login = NewScope(new TenantId("acme")))
        {
            Assert.Equal(PasswordVerificationResult.Failed, await login.Users.VerifyPasswordAsync("login-no-bump", "wrong"));
            Assert.Equal(PasswordVerificationResult.Success, await login.Users.VerifyPasswordAsync("login-no-bump", "pw"));
            Assert.Equal(PasswordVerificationResult.Success, await login.Users.VerifyPasswordAsync("login-no-bump", "pw"));
        }

        loaded.PhoneNumber = "+66811110000";
        admin.UserRepo.Update(loaded);
        await admin.UnitOfWork.SaveChangesAsync();   // would throw ConcurrencyException if the logins had moved the version

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("+66811110000", (await check.UserRepo.GetByIdAsync(user))!.PhoneNumber);
    }

    [Fact] // the contract documented on IVersionedEntity: a bulk write then an Update of an earlier load self-conflicts
    public async Task A_bulk_write_then_an_update_of_the_same_loaded_user_in_one_scope_conflicts()
    {
        await ResetAsync();
        var user = await SeedUserAsync("self-conflict");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await s.UserRepo.UpdateWhereAsync(new WhereSpec<User>(u => u.Id == user), set => set.Set(u => u.AccessFailedCount, 3));
        loaded.PhoneNumber = "+66811114444";
        s.UserRepo.Update(loaded);

        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());
    }

    [Fact] // the version moves by one per tracked update, starting at 0, and the same instance can be saved repeatedly
    public async Task Each_tracked_update_moves_the_version_by_one()
    {
        await ResetAsync();
        var user = await SeedUserAsync("version-steps");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;
        Assert.Equal(0, loaded.ConcurrencyVersion);

        loaded.PhoneNumber = "+66811115555";
        s.UserRepo.Update(loaded);
        await s.UnitOfWork.SaveChangesAsync();
        Assert.Equal(1, loaded.ConcurrencyVersion);

        loaded.PhoneNumber = "+66811116666";
        s.UserRepo.Update(loaded);
        await s.UnitOfWork.SaveChangesAsync();
        Assert.Equal(2, loaded.ConcurrencyVersion);

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal(2, (await check.UserRepo.GetByIdAsync(user))!.ConcurrencyVersion);
    }

    [Fact] // a caller-owned transaction that rolls back must leave the held instance at the version its row still has
    public async Task A_rolled_back_caller_transaction_puts_the_saved_instance_back_to_its_loaded_version()
    {
        await ResetAsync();
        var user = await SeedUserAsync("rollback-version");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            loaded.PhoneNumber = "+66811117777";
            s.UserRepo.Update(loaded);
            await s.UnitOfWork.SaveChangesAsync();
            Assert.Equal(1, loaded.ConcurrencyVersion);
            await tx.RollbackAsync();
        }

        Assert.Equal(0, loaded.ConcurrencyVersion);
        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal(0, (await check.UserRepo.GetByIdAsync(user))!.ConcurrencyVersion);
    }

    [Fact] // quality-security: a soft delete is bumped inside SaveChanges (Deleted becomes Modified); its rollback must restore too
    public async Task A_rolled_back_soft_delete_puts_the_instance_back_to_its_loaded_version()
    {
        await ResetAsync();
        var user = await SeedUserAsync("rollback-soft-delete");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            s.UserRepo.Remove(loaded);
            await s.UnitOfWork.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        Assert.Equal(0, loaded.ConcurrencyVersion);
    }

    [Fact] // same, for a scope that is only disposed: the safety-net rollback must restore too
    public async Task A_caller_transaction_disposed_without_commit_restores_the_version()
    {
        await ResetAsync();
        var user = await SeedUserAsync("dispose-version");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (await s.UnitOfWork.BeginTransactionAsync())
        {
            loaded.PhoneNumber = "+66811118888";
            s.UserRepo.Update(loaded);
            await s.UnitOfWork.SaveChangesAsync();
        }

        Assert.Equal(0, loaded.ConcurrencyVersion);
    }

    [Fact] // plan review: after a rollback a stale holder must conflict with a winner, not match its version and overwrite it
    public async Task A_stale_instance_from_a_rolled_back_transaction_conflicts_with_a_later_winner()
    {
        await ResetAsync();
        var user = await SeedUserAsync("rollback-stale");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;
        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            loaded.PhoneNumber = "+66811110001";
            s.UserRepo.Update(loaded);
            await s.UnitOfWork.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        await using (var winner = NewScope(new TenantId("acme")))
        {
            Assert.True((await winner.Users.SetPhoneNumberAsync(user, "+66811110002")).Succeeded);   // the row is now at version 1
        }

        loaded.PhoneNumber = "+66811110003";
        s.UserRepo.Update(loaded);
        await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());
        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal("+66811110002", (await check.UserRepo.GetByIdAsync(user))!.PhoneNumber);
    }

    [Fact] // plan review item 1: a service call after the rollback must not see (or re-write) the rolled-back values
    public async Task After_a_rolled_back_transaction_the_next_service_call_reloads_the_row_and_succeeds_first_pass()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("rollback-reload", "pw", "reload@x.com")).UserId!.Value;
        var before = (await s.Users.FindByIdAsync(user))!.PasswordHash;

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            Assert.True((await s.Users.SetPasswordAsync(user, "rolled-back-pw")).Succeeded);
            await tx.RollbackAsync();
        }

        Assert.True((await s.Users.SetActiveAsync(user, false)).Succeeded);
        await using var check = NewScope(new TenantId("acme"));
        var row = (await check.Users.FindByIdAsync(user))!;
        Assert.Equal(before, row.PasswordHash);   // the rolled-back credential did not come back
        Assert.False(row.IsActive);
        Assert.Equal(1, row.ConcurrencyVersion);   // exactly one committed write, so no round was burned on a self-conflict
    }

    [Fact] // plan review item 2: a save that fails inside the caller's transaction must not undo the saves made before it
    public async Task A_failed_save_in_a_caller_transaction_keeps_the_earlier_saved_instance_in_step_with_its_row()
    {
        await ResetAsync();
        var first = await SeedUserAsync("earlier-save");
        var second = await SeedUserAsync("later-conflict");
        await using var s = NewScope(new TenantId("acme"));
        var a = (await s.UserRepo.GetByIdAsync(first))!;
        var b = (await s.UserRepo.GetByIdAsync(second))!;
        await using (var other = NewScope(new TenantId("acme")))
        {
            Assert.True((await other.Users.SetPhoneNumberAsync(second, "+66811110004")).Succeeded);   // b is now stale
        }

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            a.PhoneNumber = "+66811110005";
            s.UserRepo.Update(a);
            await s.UnitOfWork.SaveChangesAsync();
            b.PhoneNumber = "+66811110006";
            s.UserRepo.Update(b);
            await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());
            await tx.CommitAsync();
        }

        await using var check = NewScope(new TenantId("acme"));
        var row = (await check.UserRepo.GetByIdAsync(first))!;
        Assert.Equal("+66811110005", row.PhoneNumber);
        Assert.Equal(row.ConcurrencyVersion, a.ConcurrencyVersion);
    }

    [Fact] // the same, with both writes in ONE batch: Dapper has no savepoint, so the first op stays in the transaction
    public async Task A_batch_whose_second_write_conflicts_leaves_the_first_instance_in_step_with_the_committed_row()
    {
        await ResetAsync();
        var first = await SeedUserAsync("batch-first");
        var second = await SeedUserAsync("batch-second");
        await using var s = NewScope(new TenantId("acme"));
        var a = (await s.UserRepo.GetByIdAsync(first))!;
        var b = (await s.UserRepo.GetByIdAsync(second))!;
        await using (var other = NewScope(new TenantId("acme")))
        {
            Assert.True((await other.Users.SetPhoneNumberAsync(second, "+66811110007")).Succeeded);
        }

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            a.PhoneNumber = "+66811110008";
            s.UserRepo.Update(a);
            b.PhoneNumber = "+66811110009";
            s.UserRepo.Update(b);
            await Assert.ThrowsAsync<ConcurrencyException>(() => s.UnitOfWork.SaveChangesAsync());
            await tx.CommitAsync();
        }

        await using var check = NewScope(new TenantId("acme"));
        Assert.Equal((await check.UserRepo.GetByIdAsync(first))!.ConcurrencyVersion, a.ConcurrencyVersion);
    }

    [Fact] // the commit path is unchanged: the instance stays at the version it was saved to
    public async Task A_committed_caller_transaction_leaves_the_instance_at_its_new_version()
    {
        await ResetAsync();
        var user = await SeedUserAsync("commit-version");
        await using var s = NewScope(new TenantId("acme"));
        var loaded = (await s.UserRepo.GetByIdAsync(user))!;

        await using (var tx = await s.UnitOfWork.BeginTransactionAsync())
        {
            loaded.PhoneNumber = "+66811110010";
            s.UserRepo.Update(loaded);
            await s.UnitOfWork.SaveChangesAsync();
            await tx.CommitAsync();
        }

        Assert.Equal(1, loaded.ConcurrencyVersion);
        loaded.PhoneNumber = "+66811110011";
        s.UserRepo.Update(loaded);
        await s.UnitOfWork.SaveChangesAsync();   // the same instance saves again without conflicting with itself
        Assert.Equal(2, loaded.ConcurrencyVersion);
    }

    [Fact] // without the keep-session call the old session simply ends at its next refresh
    public async Task Refresh_after_a_password_reset_is_Invalid()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("stamp-user-2", "pw")).UserId!.Value;
        var old = await s.RefreshTokens.IssueAsync(user);

        await s.Users.SetPasswordAsync(user, "new-pw");

        Assert.Equal(RefreshOutcome.Invalid, (await s.RefreshTokens.ValidateAndRotateAsync(old.RawToken)).Outcome);
    }

    [Fact] // a role or claim edit rotates the stamp for access tokens but must not end the holders' sessions
    public async Task Role_and_claim_edits_rebind_sessions_instead_of_ending_them()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));
        var user = (await s.Users.CreateAsync("stamp-role", "pw")).UserId!.Value;
        var role = (await s.Roles.CreateAsync("Agent"))!.Value;
        var issued = await s.RefreshTokens.IssueAsync(user);

        await s.Roles.AssignRoleAsync(user, role);
        await s.Claims.AddRoleClaimAsync(role, "perm", "read");
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(issued.RawToken)).TryGetSuccess(out _, out var second));

        await s.Roles.RemoveRoleAsync(user, role);
        Assert.True((await s.RefreshTokens.ValidateAndRotateAsync(second.RawToken)).TryGetSuccess(out _, out _));
        Assert.True(await s.RefreshTokens.IsSessionLiveAsync(user, issued.FamilyId));
    }

    [Fact] // a deactivated account is never auto-linked: returned un-linked for the flow gate to block
    public async Task External_auto_link_skipped_for_inactive_user()
    {
        await ResetAsync();
        await using var s = NewScope(new TenantId("acme"));

        var seeded = await s.Users.CreateAsync("inactiveowner", "pw", "inactive@acme.test");
        Assert.True(seeded.Succeeded);
        Assert.True((await s.Users.SetActiveAsync(seeded.UserId!.Value, false)).Succeeded);

        var result = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "sub-inactive", "inactive@acme.test", true, null));

        Assert.Equal(seeded.UserId, result.User.Id);   // matched the existing (deactivated) account
        Assert.False(result.WasCreated);
        Assert.False(result.WasLinked);                // but did NOT bind a link to it

        var link = await s.Links.FirstOrDefaultAsync(
            new Themia.Modules.Identity.Specifications.ExternalLoginByProviderKeySpec("google", "sub-inactive"));
        Assert.Null(link);
    }

    [Fact] // a user-name collision lost to a concurrent provision retries with a suffixed name, not a 500
    public async Task External_user_name_collision_race_retries_with_suffixed_name()
    {
        await ResetAsync();
        var tenant = new TenantId("acme");

        // The "winner" occupies the user name our identity's email local-part derives ("collide"),
        // committed mid-flight (after our name probe, before our insert) by the decorator below — forcing
        // the duplicate-name path that previously surfaced a 500.
        await using var s = NewScope(tenant, configureServices: ConfigureNameRaceWinner);

        var result = await s.ExternalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("Google", "collide-sub", "collide@acme.test", true, null));

        Assert.True(result.WasCreated);                       // provisioned a new user...
        Assert.True(result.WasLinked);
        Assert.StartsWith("collide_", result.User.UserName);  // ...with a disambiguated name

        static void ConfigureNameRaceWinner(IServiceCollection services)
        {
            services.Decorate<IUserService>((inner, sp) =>
                new RaceWinnerNameUserService(inner, sp, "collide"));
        }
    }

    [Fact] // a platform (global) user's repeated external login resolves the existing link, not a re-insert
    public async Task External_platform_user_relink_resolves_existing_link()
    {
        await ResetAsync();

        // Seed a platform (TenantId == null) user with an email.
        await using (var system = NewScope(tenant: null))
        {
            Assert.True((await system.Users.CreateAsync("padmin", "pw", "padmin@x.test")).Succeeded);
        }

        // First external login from a TENANT scope auto-links to the platform user (verified email).
        Guid platformUserId;
        await using (var t = NewScope(new TenantId("acme")))
        {
            var first = await t.ExternalLogins.ResolveOrProvisionAsync(
                new ExternalIdentity("Google", "psub", "padmin@x.test", true, null));
            Assert.False(first.WasCreated);
            Assert.True(first.WasLinked);
            Assert.Null(first.User.TenantId);          // resolved the platform user
            platformUserId = first.User.Id;
        }

        // Second login must resolve the existing platform link — not re-insert it and hit the platform
        // unique index (which, on a data layer that hides global rows from tenant scopes, was a 500).
        await using (var t = NewScope(new TenantId("acme")))
        {
            var second = await t.ExternalLogins.ResolveOrProvisionAsync(
                new ExternalIdentity("Google", "psub", "padmin@x.test", true, null));
            Assert.Equal(platformUserId, second.User.Id);
            Assert.False(second.WasCreated);
            Assert.False(second.WasLinked);
        }
    }

    [Fact] // coord #0268: RenameAsync isolates tenant vs platform names and keeps EF ChangeTracker clean on Duplicate
    public async Task RenameAsync_isolates_tenant_from_platform_and_recovers_after_duplicate()
    {
        await ResetAsync();

        await using (var system = NewScope(tenant: null))
        {
            Assert.True((await system.Users.CreateAsync("shared-name", "pw")).Succeeded);
        }

        Guid aliceId;
        await using (var acme = NewScope(new TenantId("acme")))
        {
            aliceId = (await acme.Users.CreateAsync("alice", "pw")).UserId!.Value;
            Assert.True((await acme.Users.CreateAsync("bob", "pw")).Succeeded);

            // Soft-deleted user still holds "deleted-bob" in ux_users_tenant_user_name (unfiltered by is_deleted).
            var deletedBobId = (await acme.Users.CreateAsync("deleted-bob", "pw")).UserId!.Value;
            Assert.Equal(UserMutationOutcome.Success, (await acme.Users.DeleteAsync(deletedBobId)).Outcome);

            // 1. Live duplicate in same tenant -> Duplicate.
            Assert.Equal(UserMutationOutcome.Duplicate, (await acme.Users.RenameAsync(aliceId, "BOB")).Outcome);

            // 2. Soft-deleted collision hits ux_users_tenant_user_name -> Duplicate without poisoning EF ChangeTracker.
            Assert.Equal(UserMutationOutcome.Duplicate, (await acme.Users.RenameAsync(aliceId, "deleted-bob")).Outcome);

            // 3. Name held by a platform user must NOT trigger a false-positive Duplicate on EF Core.
            var renameToPlatformShape = await acme.Users.RenameAsync(aliceId, "shared-name");
            Assert.Equal(UserMutationOutcome.Success, renameToPlatformShape.Outcome);

            var reloaded = await acme.Users.FindByIdAsync(aliceId);
            Assert.NotNull(reloaded);
            Assert.Equal("shared-name", reloaded!.UserName);
            Assert.Equal("SHARED-NAME", reloaded.NormalizedUserName);
        }
    }

    [Fact] // coord #0268: IExternalUserNamePolicy overrides default via TryAdd and adjusts before uniqueness probe
    public async Task ExternalLoginService_consults_registered_IExternalUserNamePolicy()
    {
        await ResetAsync();

        await using var sp = BuildProvider(
            new TenantId("acme"),
            extra: s => s.AddScoped<IExternalUserNamePolicy>(_ => new PrefixExternalUserNamePolicy("ext_")));
        await using var scope = sp.CreateAsyncScope();
        var externalLogins = scope.ServiceProvider.GetRequiredService<IExternalLoginService>();

        var result = await externalLogins.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-policy-1", "ezyassets-2-3@example.com", false, null));

        Assert.True(result.WasCreated);
        Assert.Equal("ext_ezyassets-2-3", result.User.UserName);
        Assert.Equal("EXT_EZYASSETS-2-3", result.User.NormalizedUserName);
    }

    private sealed class PrefixExternalUserNamePolicy(string prefix) : IExternalUserNamePolicy
    {
        public string Adjust(string provider, ExternalIdentity identity, string candidate) => $"{prefix}{candidate}";
    }
}

/// <summary>Test-only DI helper: replaces a registered <typeparamref name="T"/> with a decorator.</summary>
file static class DecorateExtensions
{
    public static void Decorate<T>(this IServiceCollection services, Func<T, IServiceProvider, T> decorate)
        where T : class
    {
        var descriptor = services.Last(d => d.ServiceType == typeof(T));
        services.Remove(descriptor);
        services.Add(ServiceDescriptor.Describe(
            typeof(T),
            sp => decorate((T)CreateInner(descriptor, sp), sp),
            descriptor.Lifetime));

        static object CreateInner(ServiceDescriptor d, IServiceProvider sp) =>
            d.ImplementationInstance
            ?? d.ImplementationFactory?.Invoke(sp)
            ?? ActivatorUtilities.CreateInstance(sp, d.ImplementationType!);
    }
}

/// <summary>Decorating <see cref="IUserService"/> that, on its first <see cref="CreateExternalUserAsync"/>
/// call, commits a conflicting external-login link in an independent scope (the concurrent winner), then
/// delegates. This deterministically forces the link-insert that follows to hit the filtered-unique index,
/// a stand-in for true parallelism (which would be flaky).</summary>
file sealed class RaceWinnerUserService(
    IUserService inner, IServiceProvider rootProvider, Guid winnerUserId, string provider, string subject)
    : IUserService
{
    private int raced;

    public async Task<UserCreationResult> CreateExternalUserAsync(
        string userName, string? email, bool emailVerified, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref raced, 1) == 0)
        {
            await CommitWinnerLinkAsync(cancellationToken);
        }

        return await inner.CreateExternalUserAsync(userName, email, emailVerified, cancellationToken);
    }

    private async Task CommitWinnerLinkAsync(CancellationToken cancellationToken)
    {
        // A fresh scope = a separate connection/transaction, so this link survives the rollback the
        // service's own transaction performs when its duplicate insert violates the unique index.
        await using var scope = rootProvider.CreateAsyncScope();
        var links = scope.ServiceProvider.GetRequiredService<IRepository<ExternalLoginLink, Guid>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var link = new ExternalLoginLink
        {
            UserId = winnerUserId,
            Provider = provider,
            ExternalId = subject,
            TenantId = scope.ServiceProvider.GetRequiredService<ITenantContext>().CurrentTenantId,
            CreatedAt = clock.GetUtcNow(),
        };
        link.SetId(Guid.CreateVersion7());
        await links.AddAsync(link, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<UserCreationResult> CreateAsync(string userName, string password, string? email = null, CancellationToken cancellationToken = default)
        => inner.CreateAsync(userName, password, email, cancellationToken);
    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => inner.FindByIdAsync(id, cancellationToken);
    public Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
        => inner.FindByUserNameAsync(userName, cancellationToken);
    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
        => inner.FindByEmailAsync(email, cancellationToken);
    public Task<User?> FindByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default)
        => inner.FindByPhoneAsync(phoneNumber, cancellationToken);
    public Task<UserMutationResult> SetEmailAsync(Guid userId, string? email, CancellationToken cancellationToken = default)
        => inner.SetEmailAsync(userId, email, cancellationToken);
    public Task<UserMutationResult> ConfirmEmailAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.ConfirmEmailAsync(userId, cancellationToken);
    public Task<UserMutationResult> SetPhoneNumberAsync(Guid userId, string? phoneNumber, CancellationToken cancellationToken = default)
        => inner.SetPhoneNumberAsync(userId, phoneNumber, cancellationToken);
    public Task<UserMutationResult> ConfirmPhoneNumberAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.ConfirmPhoneNumberAsync(userId, cancellationToken);
    public Task<UserMutationResult> SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default)
        => inner.SetPasswordAsync(userId, password, cancellationToken);
    public Task<PasswordVerificationResult> VerifyPasswordAsync(string userName, string password, CancellationToken cancellationToken = default)
        => inner.VerifyPasswordAsync(userName, password, cancellationToken);
    public Task<UserMutationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
        => inner.SetActiveAsync(userId, isActive, cancellationToken);
    public Task<UserMutationResult> RenameAsync(Guid userId, string userName, CancellationToken cancellationToken = default)
        => inner.RenameAsync(userId, userName, cancellationToken);
    public Task<UserMutationResult> DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.DeleteAsync(userId, cancellationToken);
}

/// <summary>Decorating <see cref="IUserService"/> that, on its first <see cref="CreateExternalUserAsync"/>
/// call, commits a conflicting user (occupying <paramref name="winnerUserName"/>) in an independent scope,
/// then delegates — so the service's own insert hits the filtered-unique name index. A deterministic
/// stand-in for a true concurrent provision racing the same derived user name.</summary>
file sealed class RaceWinnerNameUserService(
    IUserService inner, IServiceProvider rootProvider, string winnerUserName)
    : IUserService
{
    private int raced;

    public async Task<UserCreationResult> CreateExternalUserAsync(
        string userName, string? email, bool emailVerified, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref raced, 1) == 0)
        {
            await CommitWinnerUserAsync(cancellationToken);
        }

        return await inner.CreateExternalUserAsync(userName, email, emailVerified, cancellationToken);
    }

    private async Task CommitWinnerUserAsync(CancellationToken cancellationToken)
    {
        await using var scope = rootProvider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User, Guid>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().CurrentTenantId;

        var user = new User
        {
            UserName = winnerUserName,
            NormalizedUserName = Themia.Modules.Identity.Services.IdentityScope.Normalize(winnerUserName),
            TenantId = tenant,
            IsActive = true,
        };
        user.SetId(Guid.CreateVersion7());
        await users.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<UserCreationResult> CreateAsync(string userName, string password, string? email = null, CancellationToken cancellationToken = default)
        => inner.CreateAsync(userName, password, email, cancellationToken);
    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => inner.FindByIdAsync(id, cancellationToken);
    public Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
        => inner.FindByUserNameAsync(userName, cancellationToken);
    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
        => inner.FindByEmailAsync(email, cancellationToken);
    public Task<User?> FindByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default)
        => inner.FindByPhoneAsync(phoneNumber, cancellationToken);
    public Task<UserMutationResult> SetEmailAsync(Guid userId, string? email, CancellationToken cancellationToken = default)
        => inner.SetEmailAsync(userId, email, cancellationToken);
    public Task<UserMutationResult> ConfirmEmailAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.ConfirmEmailAsync(userId, cancellationToken);
    public Task<UserMutationResult> SetPhoneNumberAsync(Guid userId, string? phoneNumber, CancellationToken cancellationToken = default)
        => inner.SetPhoneNumberAsync(userId, phoneNumber, cancellationToken);
    public Task<UserMutationResult> ConfirmPhoneNumberAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.ConfirmPhoneNumberAsync(userId, cancellationToken);
    public Task<UserMutationResult> SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default)
        => inner.SetPasswordAsync(userId, password, cancellationToken);
    public Task<PasswordVerificationResult> VerifyPasswordAsync(string userName, string password, CancellationToken cancellationToken = default)
        => inner.VerifyPasswordAsync(userName, password, cancellationToken);
    public Task<UserMutationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
        => inner.SetActiveAsync(userId, isActive, cancellationToken);
    public Task<UserMutationResult> RenameAsync(Guid userId, string userName, CancellationToken cancellationToken = default)
        => inner.RenameAsync(userId, userName, cancellationToken);
    public Task<UserMutationResult> DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
        => inner.DeleteAsync(userId, cancellationToken);
}

/// <summary>Commits a winner's link for (provider, subject) in an independent scope the first time a link
/// is vetted — after the service's ownership check and before its insert — so the insert that follows
/// violates the real unique index. A stand-in for a truly concurrent second request.</summary>
file sealed class RaceInjectingHooks(IServiceProvider rootProvider, Guid winnerUserId, string provider, string subject)
    : IUserLifecycleHooks
{
    private int raced;

    public async ValueTask<UserMutationDecision> OnBeforeLinkExternalLoginAsync(
        Guid userId, string provider1, string subject1, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref raced, 1) == 0)
        {
            await using var scope = rootProvider.CreateAsyncScope();
            var links = scope.ServiceProvider.GetRequiredService<IRepository<ExternalLoginLink, Guid>>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var link = new ExternalLoginLink
            {
                UserId = winnerUserId,
                Provider = provider,
                ExternalId = subject,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            link.SetId(Guid.CreateVersion7());
            await links.AddAsync(link, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return UserMutationDecision.Allow();
    }
}

/// <summary>Lets a rival claimant commit its own swap of the same holder's link in an independent scope, once,
/// just before this unit of work's first save inside its transaction — after the service's in-transaction
/// re-read, before its DELETE. The DELETE then matches no row, which is the interleave a real race produces.</summary>
file sealed class SwapRivalUnitOfWork(
    IUnitOfWork inner, IServiceProvider rootProvider, Guid rivalUserId, ExternalIdentity identity, Guid holderId, int[] raced)
    : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref raced[0], 1) == 0)
        {
            await using var scope = rootProvider.CreateAsyncScope();
            var linking = scope.ServiceProvider.GetRequiredService<IExternalLoginLinkService>();
            var rival = await linking.LinkReplacingHolderAsync(rivalUserId, identity, holderId, cancellationToken);
            Assert.Equal(ExternalLoginLinkOutcome.Linked, rival.Outcome);
        }

        return await inner.SaveChangesAsync(cancellationToken);
    }

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        inner.BeginTransactionAsync(cancellationToken);

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) =>
        inner.ExecuteInTransactionAsync(work, cancellationToken);
}

/// <summary>Commits a revoke of the user's sessions in an independent scope, once, just before this unit of work opens its transaction:
/// after the refresh service read its parent, before it wrote anything. That is ordering 1 of coord #0245.</summary>
file sealed class RevokeBeforeTransactionUnitOfWork(IUnitOfWork inner, IServiceProvider rootProvider, Guid userId, int[] revoked) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => inner.SaveChangesAsync(cancellationToken);

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        inner.BeginTransactionAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref revoked[0], 1) == 0)
        {
            await using var scope = rootProvider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IRefreshTokenService>().RevokeAllForUserAsync(userId);
        }

        await inner.ExecuteInTransactionAsync(work, cancellationToken);
    }
}
