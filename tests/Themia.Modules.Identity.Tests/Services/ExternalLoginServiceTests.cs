using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Filtering;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Authentication;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.DependencyInjection;
using Themia.Modules.Identity.Hashing;
using Themia.Modules.Identity.Services;
using Themia.Modules.Identity.Tests.Fakes;
using Xunit;

namespace Themia.Modules.Identity.Tests.Services;

public class ExternalLoginServiceTests
{
    private static readonly TenantId Tenant = new("acme");
    private readonly List<User> userStore = [];
    private readonly List<ExternalLoginLink> linkStore = [];
    private readonly FakeRepository<User> userRepo;
    private readonly FakeRepository<ExternalLoginLink> linkRepo;
    private readonly FakeUnitOfWork uow = new();
    private readonly FakeTimeProvider clock = new(DateTimeOffset.Parse("2026-12-29T00:00:00Z"));
    private readonly IdentityModuleOptions options = new();
    private readonly UserService userService;

    public ExternalLoginServiceTests()
    {
        userRepo = new FakeRepository<User>(userStore, u => u.Id) { AmbientTenant = Tenant };
        linkRepo = new FakeRepository<ExternalLoginLink>(linkStore, l => l.Id) { AmbientTenant = Tenant };
        userService = new UserService(
            userRepo, uow, new Argon2idPasswordHasher(), clock, options,
            new DataFilterScope(), new FormattingOnlyPhoneNumberNormalizer(), new RecordingUserLifecycleHooks());
    }

    private ExternalLoginService CreateSut(IExternalUserNamePolicy? policy = null) =>
        new(userRepo, linkRepo, userService, uow, clock, new DataFilterScope(), options, policy);

    [Fact]
    public async Task ResolveOrProvisionAsync_consults_policy_before_uniqueness_probe()
    {
        // Even if the reserved name is free, the policy rewrites it before any user is probed or created.
        var policy = new RecordingPolicy((_, _, candidate) =>
            candidate.StartsWith("ezyassets-", StringComparison.OrdinalIgnoreCase) ? $"ext_{candidate}" : candidate);
        var sut = CreateSut(policy);

        var result = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-1", "ezyassets-2-3@example.com", EmailVerified: false, DisplayName: null));

        Assert.True(result.WasCreated);
        Assert.Equal("ezyassets-2-3", policy.LastCandidate);
        Assert.Equal("ext_ezyassets-2-3", result.User.UserName);
        Assert.Equal("EXT_EZYASSETS-2-3", result.User.NormalizedUserName);
    }

    [Fact]
    public async Task ResolveOrProvisionAsync_disambiguates_when_adjusted_name_already_exists()
    {
        await userService.CreateAsync("ext_ezyassets-2-3", "pw");
        var policy = new RecordingPolicy((_, _, candidate) => $"ext_{candidate}");
        var sut = CreateSut(policy);

        var result = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-2", "ezyassets-2-3@example.com", EmailVerified: false, DisplayName: null));

        Assert.True(result.WasCreated);
        Assert.StartsWith("ext_ezyassets-2-3_", result.User.UserName, StringComparison.Ordinal);
        Assert.Equal("ext_ezyassets-2-3_".Length + 4, result.User.UserName.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("anonymised-123")]
    [InlineData("ANONYMISED-abc")]
    public async Task ResolveOrProvisionAsync_fails_closed_when_policy_returns_blank_or_reserved_name(string adjusted)
    {
        var sut = CreateSut(new RecordingPolicy((_, _, _) => adjusted));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sut.ResolveOrProvisionAsync(new ExternalIdentity("LINE", "sub-3", "alice@example.com", false, null)));

        Assert.Empty(userStore);
        Assert.Empty(linkStore);
    }

    [Fact]
    public async Task ResolveOrProvisionAsync_fails_closed_when_policy_returns_over_256_chars()
    {
        var sut = CreateSut(new RecordingPolicy((_, _, _) => new string('a', 257)));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            sut.ResolveOrProvisionAsync(new ExternalIdentity("LINE", "sub-4", "alice@example.com", false, null)));

        Assert.Empty(userStore);
        Assert.Empty(linkStore);
    }

    [Fact]
    public async Task ResolveOrProvisionAsync_clamps_long_adjusted_name_on_collision_without_splitting_surrogate_pair()
    {
        // Place a surrogate pair spanning indices 250..251 so a 251-char prefix clamp (256 - 5) hits the split boundary.
        var longBase = new string('a', 250) + "\U0001F600" + "bbbb";
        Assert.Equal(256, longBase.Length);
        await userService.CreateAsync(longBase, "pw");

        var sut = CreateSut(new RecordingPolicy((_, _, _) => longBase));
        var result = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-5", "alice@example.com", EmailVerified: false, DisplayName: null));

        Assert.Equal(255, result.User.UserName.Length);
        Assert.True(result.User.NormalizedUserName.Length <= 256);
        Assert.False(char.IsSurrogate(result.User.UserName[249]));
        Assert.StartsWith(new string('a', 250) + "_", result.User.UserName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveOrProvisionAsync_clamps_256_char_base_name_on_collision()
    {
        var baseName = new string('x', 256);
        await userService.CreateAsync(baseName, "pw");

        var sut = CreateSut(new RecordingPolicy((_, _, _) => baseName));
        var result = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-6", "alice@example.com", EmailVerified: false, DisplayName: null));

        Assert.Equal(256, result.User.UserName.Length);
        Assert.Equal(256, result.User.NormalizedUserName.Length);
        Assert.StartsWith(new string('x', 251) + "_", result.User.UserName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveOrProvisionAsync_falls_back_to_provider_subject_when_email_local_part_is_reserved_or_too_long()
    {
        var sut = CreateSut();

        var reserved = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-777777", "anonymised-123@example.com", EmailVerified: false, DisplayName: null));
        var tooLong = await sut.ResolveOrProvisionAsync(
            new ExternalIdentity("LINE", "sub-888888", $"{new string('x', 257)}@example.com", EmailVerified: false, DisplayName: null));

        Assert.Equal("line_sub-7777", reserved.User.UserName);
        Assert.Equal("line_sub-8888", tooLong.User.UserName);
    }

    [Fact]
    public void AddThemiaIdentityCore_registers_default_policy_via_TryAdd_and_preserves_consumer_policy()
    {
        var defaultServices = new ServiceCollection();
        AddFakeDataDeps(defaultServices);
        defaultServices.AddThemiaIdentityCore();
        using var defaultSp = defaultServices.BuildServiceProvider();
        using var defaultScope = defaultSp.CreateScope();
        var defaultPolicy = defaultScope.ServiceProvider.GetRequiredService<IExternalUserNamePolicy>();
        Assert.Equal("alice", defaultPolicy.Adjust("line", new ExternalIdentity("line", "s", null, false, null), "alice"));

        var customServices = new ServiceCollection();
        AddFakeDataDeps(customServices);
        customServices.AddScoped<IExternalUserNamePolicy>(_ => new RecordingPolicy((_, _, c) => $"custom_{c}"));
        customServices.AddThemiaIdentityCore();
        using var customSp = customServices.BuildServiceProvider();
        using var customScope = customSp.CreateScope();
        var customPolicy = customScope.ServiceProvider.GetRequiredService<IExternalUserNamePolicy>();
        Assert.Equal("custom_alice", customPolicy.Adjust("line", new ExternalIdentity("line", "s", null, false, null), "alice"));
    }

    private void AddFakeDataDeps(IServiceCollection services)
    {
        services.AddSingleton<IRepository<User, Guid>>(userRepo);
        services.AddSingleton<IRepository<ExternalLoginLink, Guid>>(linkRepo);
        services.AddSingleton<IUnitOfWork>(uow);
        services.AddSingleton<IDataFilterScope>(new DataFilterScope());
        services.AddSingleton<IRepository<Role, Guid>>(new FakeRepository<Role>([], r => r.Id));
        services.AddSingleton<IRepository<UserRole, Guid>>(new FakeRepository<UserRole>([], m => m.Id));
        services.AddSingleton<IRepository<UserClaim, Guid>>(new FakeRepository<UserClaim>([], c => c.Id));
        services.AddSingleton<IRepository<RoleClaim, Guid>>(new FakeRepository<RoleClaim>([], c => c.Id));
        services.AddSingleton<IRepository<UserToken, Guid>>(new FakeRepository<UserToken>([], t => t.Id));
        services.AddSingleton<IRepository<RefreshToken, Guid>>(new FakeRepository<RefreshToken>([], t => t.Id));
        services.AddSingleton<IRepository<OtpLoginChallenge, Guid>>(new FakeRepository<OtpLoginChallenge>([], c => c.Id));
        services.AddSingleton<IRepository<SessionSecondFactor, Guid>>(new FakeRepository<SessionSecondFactor>([], p => p.Id));
        services.AddSingleton<ITenantContext>(new TenantContext(Tenant));
    }

    private sealed class RecordingPolicy(Func<string, ExternalIdentity, string, string> adjust) : IExternalUserNamePolicy
    {
        public string? LastCandidate { get; private set; }

        public string Adjust(string provider, ExternalIdentity identity, string candidate)
        {
            LastCandidate = candidate;
            return adjust(provider, identity, candidate);
        }
    }
}
