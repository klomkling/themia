using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Themia.Conversations.Internal;
using Xunit;

namespace Themia.Conversations.IntegrationTests;

/// <summary>A host job closing a room as a named system actor, on a real PostgreSQL, MySQL and SQL Server.</summary>
public abstract class ConversationSystemCloseTests(ConversationEngineFixture fixture)
{
    private const string Job = "opsezy-nightly-close";

    /// <summary>Members may do anything; a system actor only what its UserRef is granted.</summary>
    private sealed class JobPolicy(string? grantedJob, params ConversationAction[] granted) : IConversationAccessPolicy
    {
        public ValueTask<bool> CanAsync(ConversationActor actor, ConversationTarget target, ConversationAction action, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(actor.Kind != ConversationActorKind.System || (actor.UserRef == grantedJob && granted.Contains(action)));
    }

    private static string NewTenant() => "t-" + Guid.NewGuid().ToString("N");

    private static ConversationActor Member(string userRef) => new(ConversationActorKind.Member, userRef);

    private static ConversationActor System(string userRef) => new(ConversationActorKind.System, userRef);

    private ConversationService Store(IConversationAccessPolicy policy, TimeProvider? time = null, ConversationOptions? options = null) =>
        new(fixture.Dialect, options ?? new ConversationOptions(), policy, new DefaultConversationEventSink(TimeProvider.System), new RegexConversationMasker(), time ?? TimeProvider.System, NullLogger<ConversationService>.Instance);

    private async Task<Guid> RoomAsync(ConversationService store, string tenant, string subjectType = "booking")
    {
        var room = (await store.OpenAsync(Member("opener"), tenant, new ConversationSubject(subjectType, "S-" + Guid.NewGuid().ToString("N")))).ConversationId!.Value;
        await store.JoinAsync(Member("alice"), tenant, room, "Alice");
        return room;
    }

    private Task<int> ParticipantsAsync(Guid room) => fixture.ScalarAsync<int>("SELECT COUNT(*) FROM conversation_participants WHERE conversation_id = @Id;", new { Id = room });

    [Fact]
    public async Task CloseAsSystemAsync_ShouldCloseTheRoomWithoutAParticipant_WhenThePolicyGrantsTheJob()
    {
        var tenant = NewTenant();
        var store = Store(new JobPolicy(Job, ConversationAction.Close));
        var room = await RoomAsync(store, tenant);
        var before = await ParticipantsAsync(room);

        var result = await store.CloseAsSystemAsync(System(Job), tenant, room);

        Assert.Equal(CloseOutcome.Closed, result.Outcome);
        Assert.Equal(before, await ParticipantsAsync(room));
        Assert.Equal(1, await fixture.ScalarAsync<int>("SELECT state FROM conversations WHERE id = @Id;", new { Id = room }));
    }

    [Fact]
    public async Task CloseAsSystemAsync_ShouldSetRetentionFromTheSubjectType()
    {
        var tenant = NewTenant();
        var now = new DateTimeOffset(2026, 11, 1, 5, 0, 0, TimeSpan.Zero);
        var options = new ConversationOptions();
        options.RetentionBySubjectType["job"] = TimeSpan.FromDays(10);
        var store = Store(new JobPolicy(Job, ConversationAction.Close), new FixedTime(now), options);
        var room = await RoomAsync(store, tenant, "job");

        await store.CloseAsSystemAsync(System(Job), tenant, room);

        var until = await fixture.ScalarAsync<object>("SELECT retention_until FROM conversations WHERE id = @Id;", new { Id = room });
        Assert.Equal(now.AddDays(10), ConversationTime.ToUtc(until), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CloseAsSystemAsync_ShouldReportAlreadyClosed_WhenTheRoomIsClosed()
    {
        var tenant = NewTenant();
        var store = Store(new JobPolicy(Job, ConversationAction.Close));
        var room = await RoomAsync(store, tenant);
        await store.CloseAsSystemAsync(System(Job), tenant, room);

        var again = await store.CloseAsSystemAsync(System(Job), tenant, room);

        Assert.Equal(CloseOutcome.AlreadyClosed, again.Outcome);
    }

    [Theory]
    [InlineData("other-job", ConversationAction.Close)]
    [InlineData(Job, ConversationAction.Read)]
    public async Task CloseAsSystemAsync_ShouldRefuse_WhenThePolicyDoesNotGrantThisJobTheClose(string grantedJob, ConversationAction granted)
    {
        var tenant = NewTenant();
        var store = Store(new JobPolicy(grantedJob, granted));
        var room = await RoomAsync(store, tenant);

        var result = await store.CloseAsSystemAsync(System(Job), tenant, room);

        Assert.Equal(CloseOutcome.Refused, result.Outcome);
        Assert.Equal(0, await fixture.ScalarAsync<int>("SELECT state FROM conversations WHERE id = @Id;", new { Id = room }));
    }

    [Fact]
    public async Task CloseAsSystemAsync_ShouldRefuse_WhenTheDefaultPolicyIsRegistered()
    {
        var closer = fixture.Services.GetRequiredService<IConversationCloser>();

        var result = await closer.CloseAsSystemAsync(System(Job), NewTenant(), Guid.NewGuid());

        Assert.Equal(CloseOutcome.Refused, result.Outcome);
    }

    [Fact]
    public async Task CloseAsSystemAsync_ShouldRefuseWithoutThrowing_WhenTheIdIsUnknownOrBelongsToAnotherTenant()
    {
        var store = Store(new JobPolicy(Job, ConversationAction.Close));
        var room = await RoomAsync(store, NewTenant());

        var unknown = await store.CloseAsSystemAsync(System(Job), NewTenant(), Guid.NewGuid());
        var foreign = await store.CloseAsSystemAsync(System(Job), NewTenant(), room);

        Assert.Equal(CloseOutcome.Refused, unknown.Outcome);
        Assert.Equal(CloseOutcome.Refused, foreign.Outcome);
        Assert.Equal(0, await fixture.ScalarAsync<int>("SELECT state FROM conversations WHERE id = @Id;", new { Id = room }));
    }

    [Theory]
    [InlineData(ConversationActorKind.Member)]
    [InlineData(ConversationActorKind.Guest)]
    [InlineData(ConversationActorKind.Partner)]
    public async Task CloseAsSystemAsync_ShouldRejectAnActorThatIsNotSystem(ConversationActorKind kind)
    {
        var store = Store(new JobPolicy(Job, ConversationAction.Close));
        var room = await RoomAsync(store, NewTenant());

        await Assert.ThrowsAsync<ArgumentException>(() => store.CloseAsSystemAsync(new ConversationActor(kind, "alice"), "t", room));
    }

    [Fact]
    public async Task CloseAsync_ShouldStillRefuseASystemActor()
    {
        var tenant = NewTenant();
        var store = Store(new JobPolicy(Job, ConversationAction.Close));
        var room = await RoomAsync(store, tenant);

        var result = await store.CloseAsync(System(Job), tenant, room);

        Assert.Equal(CloseOutcome.Refused, result.Outcome);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

[Collection(PostgresConversationCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresConversationSystemCloseTests(PostgresConversationFixture fixture) : ConversationSystemCloseTests(fixture);

[Collection(MySqlConversationCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MySqlConversationSystemCloseTests(MySqlConversationFixture fixture) : ConversationSystemCloseTests(fixture);

[Collection(SqlServerConversationCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerConversationSystemCloseTests(SqlServerConversationFixture fixture) : ConversationSystemCloseTests(fixture);
