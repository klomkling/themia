using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Filtering;
using Themia.Modules.Identity.Abstractions;
using Themia.Modules.Identity.Abstractions.Entities;
using Themia.Modules.Identity.Hashing;
using Themia.Modules.Identity.Services;
using Themia.Modules.Identity.Tests.Fakes;
using Xunit;

namespace Themia.Modules.Identity.Tests.Services;

public class UserServiceRenameTests
{
    private static readonly TenantId Acme = new("acme");
    private readonly List<User> store = [];
    private readonly FakeRepository<User> repo;
    private readonly FakeUnitOfWork uow = new();
    private readonly FakeTimeProvider clock = new(DateTimeOffset.Parse("2026-12-29T00:00:00Z"));
    private readonly IdentityModuleOptions options = new();
    private readonly RecordingUserLifecycleHooks hooks = new();
    private readonly MemoryCache stampCache = new(new MemoryCacheOptions());
    private readonly UserService sut;

    public UserServiceRenameTests()
    {
        repo = new FakeRepository<User>(store, u => u.Id) { AmbientTenant = Acme };
        sut = new UserService(
            repo, uow, new Argon2idPasswordHasher(), clock, options,
            new DataFilterScope(), new FormattingOnlyPhoneNumberNormalizer(), hooks, [], null, stampCache);
    }

    [Fact]
    public async Task RenameAsync_updates_name_normalizes_rotates_stamp_evicts_cache_and_fires_hook()
    {
        var created = await sut.CreateAsync("ezyassets-2-3", "pw");
        var user = Assert.Single(store);
        var oldStamp = user.SecurityStamp;
        var validator = new SecurityStampValidator(repo, stampCache, new IdentityModuleOptions { SecurityStampCacheDuration = TimeSpan.FromMinutes(5) });
        Assert.True(await validator.IsCurrentAsync(user.Id, oldStamp));
        hooks.Observed.Clear();
        hooks.Asked.Clear();

        var result = await sut.RenameAsync(created.UserId!.Value, "  agent-three  ");

        Assert.Equal(UserMutationOutcome.Success, result.Outcome);
        Assert.Equal("agent-three", user.UserName);
        Assert.Equal("AGENT-THREE", user.NormalizedUserName);
        Assert.NotEqual(oldStamp, user.SecurityStamp);
        Assert.False(await validator.IsCurrentAsync(user.Id, oldStamp));
        Assert.Equal([nameof(IUserLifecycleHooks.OnBeforeRenameAsync)], hooks.Asked);
        Assert.Equal("agent-three", hooks.LastProposedUserName);
        Assert.Equal([UserMutation.UserName], hooks.Observed);
    }

    [Fact]
    public async Task RenameAsync_allows_case_only_rename_on_the_same_user()
    {
        var created = await sut.CreateAsync("alice", "pw");

        var result = await sut.RenameAsync(created.UserId!.Value, "Alice");

        Assert.Equal(UserMutationOutcome.Success, result.Outcome);
        Assert.Equal("Alice", Assert.Single(store).UserName);
    }

    [Fact]
    public async Task RenameAsync_returns_duplicate_when_another_user_in_same_tenant_holds_name()
    {
        var u1 = (await sut.CreateAsync("alice", "pw")).UserId!.Value;
        await sut.CreateAsync("bob", "pw");
        hooks.Observed.Clear();

        var result = await sut.RenameAsync(u1, "BOB");

        Assert.Equal(UserMutationOutcome.Duplicate, result.Outcome);
        Assert.Equal("alice", store.Single(u => u.Id == u1).UserName);
        Assert.Empty(hooks.Observed);
    }

    [Fact]
    public async Task RenameAsync_allows_name_held_by_platform_user_when_renaming_tenant_user()
    {
        var platform = new User { UserName = "shared", NormalizedUserName = "SHARED", TenantId = null, IsActive = true };
        platform.SetId(Guid.NewGuid());
        store.Add(platform);
        var tenantUserId = (await sut.CreateAsync("alice", "pw")).UserId!.Value;

        var result = await sut.RenameAsync(tenantUserId, "shared");

        Assert.Equal(UserMutationOutcome.Success, result.Outcome);
        Assert.Equal("shared", store.Single(u => u.Id == tenantUserId).UserName);
    }

    [Fact]
    public async Task RenameAsync_supports_platform_user_and_enforces_platform_uniqueness()
    {
        var p1 = new User { UserName = "p1", NormalizedUserName = "P1", TenantId = null, IsActive = true };
        p1.SetId(Guid.NewGuid());
        var p2 = new User { UserName = "p2", NormalizedUserName = "P2", TenantId = null, IsActive = true };
        p2.SetId(Guid.NewGuid());
        store.AddRange([p1, p2]);

        var dup = await sut.RenameAsync(p1.Id, "P2");
        Assert.Equal(UserMutationOutcome.Duplicate, dup.Outcome);

        var ok = await sut.RenameAsync(p1.Id, "p1-renamed");
        Assert.Equal(UserMutationOutcome.Success, ok.Outcome);
        Assert.Equal("p1-renamed", p1.UserName);
    }

    [Fact]
    public async Task RenameAsync_returns_not_found_for_missing_cross_tenant_or_tombstone_user()
    {
        Assert.Equal(UserMutationOutcome.UserNotFound, (await sut.RenameAsync(Guid.NewGuid(), "x")).Outcome);

        var otherTenant = new User { UserName = "other", NormalizedUserName = "OTHER", TenantId = new TenantId("beta"), IsActive = true };
        otherTenant.SetId(Guid.NewGuid());
        store.Add(otherTenant);
        Assert.Equal(UserMutationOutcome.UserNotFound, (await sut.RenameAsync(otherTenant.Id, "x")).Outcome);

        var erasedId = (await sut.CreateAsync("victim", "pw")).UserId!.Value;
        var erased = store.Single(u => u.Id == erasedId);
        erased.UserName = $"anonymised-{erased.Id:N}";
        erased.NormalizedUserName = erased.UserName.ToUpperInvariant();
        Assert.Equal(UserMutationOutcome.UserNotFound, (await sut.RenameAsync(erasedId, "revived")).Outcome);
    }

    [Fact]
    public async Task RenameAsync_consults_hook_before_duplicate_probe_and_honours_refusal()
    {
        var u1 = (await sut.CreateAsync("alice", "pw")).UserId!.Value;
        await sut.CreateAsync("bob", "pw");
        hooks.Observed.Clear();
        hooks.RefuseRename = "reserved pattern";
        hooks.RefusalCode = "reserved_name";

        var result = await sut.RenameAsync(u1, "bob");

        Assert.Equal(UserMutationOutcome.Refused, result.Outcome);
        Assert.Equal("reserved pattern", result.Reason);
        Assert.Equal("reserved_name", result.RefusalCode);
        Assert.Empty(hooks.Observed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("anonymised-abc")]
    [InlineData("ANONYMISED-123")]
    public async Task RenameAsync_rejects_blank_or_tombstone_prefix_fail_closed(string bad)
    {
        var u1 = (await sut.CreateAsync("alice", "pw")).UserId!.Value;

        await Assert.ThrowsAsync<ArgumentException>(() => sut.RenameAsync(u1, bad));
    }

    [Fact]
    public async Task RenameAsync_rejects_names_exceeding_256_chars_and_accepts_256_chars()
    {
        var u1 = (await sut.CreateAsync("alice", "pw")).UserId!.Value;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => sut.RenameAsync(u1, new string('a', 257)));
        var ok = await sut.RenameAsync(u1, new string('a', 256));
        Assert.Equal(UserMutationOutcome.Success, ok.Outcome);
    }

    [Fact]
    public async Task RenameAsync_retries_on_concurrency_conflict_and_returns_conflict_when_exhausted()
    {
        var u1 = (await sut.CreateAsync("alice", "pw")).UserId!.Value;
        uow.ConcurrencyFailures = 2;

        var ok = await sut.RenameAsync(u1, "alice2");
        Assert.Equal(UserMutationOutcome.Success, ok.Outcome);

        uow.ConcurrencyFailures = 10;
        var conflict = await sut.RenameAsync(u1, "alice3");
        Assert.Equal(UserMutationOutcome.Conflict, conflict.Outcome);
    }
}
