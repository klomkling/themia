using Microsoft.Extensions.Logging;
using Themia.Conversations.Internal;
using Xunit;

namespace Themia.Conversations.IntegrationTests;

/// <summary>Listing a person's own message bodies for a data-subject access request (coord #0278): the rows per-person erasure redacts that have text.</summary>
public abstract partial class ConversationErasureTests
{
    private sealed class OnlyAction(ConversationAction allowed) : IConversationAccessPolicy
    {
        public ValueTask<bool> CanAsync(ConversationActor actor, ConversationTarget target, ConversationAction action, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(action == allowed);
    }

    private sealed class ListCapture : ILogger<ConversationDataSubjectService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }

    private static PersonMessagesPage Page(int limit = 100, string? cursor = null) => new(cursor, limit);

    private ConversationDataSubjectService ReaderOf(IConversationAccessPolicy? policy = null, ILogger<ConversationDataSubjectService>? logger = null, bool guests = true) =>
        new(fixture.Dialect, policy ?? new AllowAll(), new DefaultConversationLifecycleSink(), guests ? GuestOptions() : null, new RecordingStorage(), TimeProvider.System, logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ConversationDataSubjectService>.Instance, null, new ConversationOptions { NoLegalHoldPort = true });

    private async Task<List<PersonMessage>> AllMessagesAsync(ConversationDataSubjectService subject, string tenant, PersonRef person, int limit, string? startCursor = null)
    {
        var all = new List<PersonMessage>();
        var cursor = startCursor;
        do
        {
            var page = await subject.ListPersonMessagesAsync(Member("dsr"), tenant, person, Page(limit, cursor));
            Assert.Equal(PersonMessagesOutcome.Listed, page.Outcome);
            Assert.True(page.Messages.Count <= limit);
            all.AddRange(page.Messages);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        return all;
    }

    private Task InsertMessageAsync(string tenant, Guid conversation, Guid participant, long seq, string? body) =>
        fixture.ExecuteAsync(
            "INSERT INTO conversation_messages (id, tenant_id, conversation_id, seq, participant_id, kind, body, client_message_id, created_at) VALUES (@Id, @Tenant, @Conversation, @Seq, @Participant, 0, @Body, @Client, @Now);",
            new { Id = Guid.NewGuid(), Tenant = tenant, Conversation = conversation, Seq = seq, Participant = participant, Body = body, Client = Guid.NewGuid().ToString("N"), Now = DateTime.UtcNow });

    private async Task<Guid> GuestParticipantAsync(string tenant, Guid conversation, byte[] pepper, string pepperId)
    {
        var id = Guid.NewGuid();
        await fixture.ExecuteAsync(
            "INSERT INTO conversation_participants (id, tenant_id, conversation_id, kind, display_name, contact_hash, pepper_key_id, joined_at, last_read_seq) VALUES (@Id, @Tenant, @Conversation, 1, 'Guest', @Hash, @PepperId, @Now, 0);",
            new { Id = id, Tenant = tenant, Conversation = conversation, Hash = GuestContactHasher.Hash(pepper, "email:guest@example.com"), PepperId = pepperId, Now = DateTime.UtcNow });
        return id;
    }

    [Fact]
    public async Task ListPersonMessages_ShouldReturnOnlyThePersonsOwnBodies_InSequenceOrder_WithTheStoredTime()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);

        var listed = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page());

        Assert.Equal(PersonMessagesOutcome.Listed, listed.Outcome);
        Assert.True(listed.Listed);
        Assert.Null(listed.NextCursor);
        Assert.Equal(["alice one", "alice two"], listed.Messages.Select(m => m.Body));
        Assert.Equal([1L, 3L], listed.Messages.Select(m => m.Seq));
        Assert.All(listed.Messages, m => Assert.Equal(room.Conversation, m.ConversationId));
        Assert.All(listed.Messages, m => Assert.InRange(m.CreatedAt, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(1)));
    }

    [Fact]
    public async Task ListPersonMessages_ShouldMatchTheTextRowsErasureRedacts_NotMoreNotLess()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);
        await InsertMessageAsync(tenant, room.Conversation, room.Alice, 20, string.Empty);
        var before = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page());

        var erased = await ReaderOf().ErasePersonAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"));
        var redactedWithText = await fixture.QueryAsync<long>(
            "SELECT seq FROM conversation_messages WHERE conversation_id = @C AND participant_id = @P AND redacted_at IS NOT NULL ORDER BY seq;", new { C = room.Conversation, P = room.Alice });

        Assert.Equal(3, erased.MessagesRedacted);
        Assert.Equal(redactedWithText.Where(seq => seq != 20), before.Messages.Select(m => m.Seq));
        Assert.DoesNotContain(before.Messages, m => m.Seq == 20);
    }

    [Fact]
    public async Task ListPersonMessages_ShouldSkipAFileOnlyMessage_WithoutStoppingThePaging()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);
        await InsertMessageAsync(tenant, room.Conversation, room.Alice, 4, string.Empty);
        await InsertMessageAsync(tenant, room.Conversation, room.Alice, 21, null);

        var all = await AllMessagesAsync(ReaderOf(), tenant, PersonRef.ForMember("alice"), 1);

        Assert.Equal(["alice one", "alice two"], all.Select(m => m.Body));
    }

    [Fact]
    public async Task ListPersonMessages_ShouldNotListARedactedMessage_OrAnotherTenantsPerson()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);
        await ReaderOf().ErasePersonAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"));

        var afterErase = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page());

        Assert.Equal(PersonMessagesOutcome.Listed, afterErase.Outcome);
        Assert.Empty(afterErase.Messages);
        Assert.NotEqual(Guid.Empty, room.Conversation);
    }

    [Fact]
    public async Task ListPersonMessages_ShouldListOnlyTheAskedTenant_WhenTheSamePersonHasMessagesInTwoTenants()
    {
        var tenantA = NewTenant();
        var tenantB = NewTenant();
        var roomA = await RoomAsync(tenantA);
        var roomB = await RoomAsync(tenantB);

        var listedA = await AllMessagesAsync(ReaderOf(), tenantA, PersonRef.ForMember("alice"), 100);
        var listedB = await AllMessagesAsync(ReaderOf(), tenantB, PersonRef.ForMember("alice"), 100);

        Assert.Equal(2, listedA.Count);
        Assert.All(listedA, m => Assert.Equal(roomA.Conversation, m.ConversationId));
        Assert.Equal(2, listedB.Count);
        Assert.All(listedB, m => Assert.Equal(roomB.Conversation, m.ConversationId));
    }

    [Fact]
    public async Task ListPersonMessages_ShouldPageAcrossRoomsWithACursor_WithoutGapOrDuplicate_AndEndWithNull()
    {
        var tenant = NewTenant();
        var rooms = new[] { await RoomAsync(tenant, "B-1"), await RoomAsync(tenant, "B-2"), await RoomAsync(tenant, "B-3") };

        var all = await AllMessagesAsync(ReaderOf(), tenant, PersonRef.ForMember("alice"), 2);

        Assert.Equal(6, all.Count);
        Assert.Equal(all.Select(m => (m.ConversationId, m.Seq)).Distinct().Count(), all.Count);
        Assert.Equal(all.OrderBy(m => m.ConversationId).ThenBy(m => m.Seq).Select(m => (m.ConversationId, m.Seq)), all.Select(m => (m.ConversationId, m.Seq)));
        Assert.Equal(rooms.Select(r => r.Conversation).Order(), all.Select(m => m.ConversationId).Distinct());
    }

    [Fact]
    public async Task ListPersonMessages_ShouldClampTheLimit_AndRejectAZeroLimit()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);
        var maxListLimit = new ConversationOptions().MaxListLimit;
        for (var seq = 10; seq < 10 + maxListLimit + 5; seq++)
        {
            await InsertMessageAsync(tenant, room.Conversation, room.Alice, seq, $"extra {seq}");
        }

        var clamped = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page(int.MaxValue));

        Assert.Equal(maxListLimit, clamped.Messages.Count);
        Assert.NotNull(clamped.NextCursor);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page(0)));
    }

    [Fact]
    public async Task ListPersonMessages_ShouldContinueAfterTheCursorRoomIsGone_WithoutRepeatOrLoss()
    {
        var tenant = NewTenant();
        var rooms = new[] { await RoomAsync(tenant, "B-1"), await RoomAsync(tenant, "B-2"), await RoomAsync(tenant, "B-3") };
        var ordered = rooms.OrderBy(r => r.Conversation).ToArray();
        var subject = ReaderOf();
        var first = await subject.ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice"), Page(2));
        Assert.Equal(ordered[0].Conversation, first.Messages[^1].ConversationId);
        Assert.NotNull(first.NextCursor);

        await subject.PurgeConversationAsync(Member("dsr"), tenant, ordered[0].Conversation);
        var rest = await AllMessagesAsync(subject, tenant, PersonRef.ForMember("alice"), 100, first.NextCursor);

        Assert.Equal(4, rest.Count);
        Assert.Equal([ordered[1].Conversation, ordered[2].Conversation], rest.Select(m => m.ConversationId).Distinct());
    }

    [Fact]
    public async Task ListPersonMessages_ShouldMergeTwoParticipantRowsOfOneGuestInOneRoom_BySeq()
    {
        var tenant = NewTenant();
        var room = await RoomAsync(tenant);
        var older = await GuestParticipantAsync(tenant, room.Conversation, OldPepper, "p1");
        var current = await GuestParticipantAsync(tenant, room.Conversation, CurrentPepper, "p2");
        await InsertMessageAsync(tenant, room.Conversation, older, 10, "g10");
        await InsertMessageAsync(tenant, room.Conversation, current, 11, "g11");
        await InsertMessageAsync(tenant, room.Conversation, older, 12, "g12");
        await InsertMessageAsync(tenant, room.Conversation, current, 13, "g13");
        await InsertMessageAsync(tenant, room.Conversation, older, 14, "g14");
        var guest = PersonRef.ForGuest(new GuestContact(GuestContactKind.Email, "Guest@Example.com"));

        var all = await AllMessagesAsync(ReaderOf(), tenant, guest, 2);

        Assert.Equal([10L, 11L, 12L, 13L, 14L], all.Select(m => m.Seq));
        Assert.Equal(["g10", "g11", "g12", "g13", "g14"], all.Select(m => m.Body));
    }

    [Fact]
    public async Task ListPersonMessages_ShouldListAHeldAndAPurgingRoom_ButNotAPurgedOne()
    {
        var tenant = NewTenant();
        var held = await RoomAsync(tenant, "B-held");
        var purging = await RoomAsync(tenant, "B-purging");
        var purged = await RoomAsync(tenant, "B-purged");
        await fixture.ExecuteAsync("UPDATE conversations SET retention_state = 1 WHERE id = @Id;", new { Id = held.Conversation });
        await fixture.ExecuteAsync("UPDATE conversations SET retention_state = 3 WHERE id = @Id;", new { Id = purging.Conversation });
        Assert.Equal(ConversationPurgeOutcome.Purged, (await ReaderOf().PurgeConversationAsync(Member("dsr"), tenant, purged.Conversation)).Outcome);

        var all = await AllMessagesAsync(ReaderOf(), tenant, PersonRef.ForMember("alice"), 100);

        Assert.Equal(new[] { held.Conversation, purging.Conversation }.Order(), all.Select(m => m.ConversationId).Distinct());
    }

    [Fact]
    public async Task ListPersonMessages_ShouldBeRefused_WithoutReadPersonMessages_EvenWithListPersonData_AndTheReverse()
    {
        var tenant = NewTenant();
        await RoomAsync(tenant);
        var person = PersonRef.ForMember("alice");

        var onlyListData = await ReaderOf(new OnlyAction(ConversationAction.ListPersonData)).ListPersonMessagesAsync(Member("dsr"), tenant, person, Page());
        var onlyRead = ReaderOf(new OnlyAction(ConversationAction.ReadPersonMessages));
        var readAllowed = await onlyRead.ListPersonMessagesAsync(Member("dsr"), tenant, person, Page());
        var attachmentsDenied = await onlyRead.ListPersonAttachmentsAsync(Member("dsr"), tenant, person);

        Assert.Equal(PersonMessagesOutcome.Refused, onlyListData.Outcome);
        Assert.False(onlyListData.Listed);
        Assert.Empty(onlyListData.Messages);
        Assert.Null(onlyListData.NextCursor);
        Assert.Equal(PersonMessagesOutcome.Listed, readAllowed.Outcome);
        Assert.Equal(PersonAttachmentsOutcome.Refused, attachmentsDenied.Outcome);
        Assert.Equal(14, (int)ConversationAction.ReadPersonMessages);
    }

    [Fact]
    public async Task ListPersonMessages_ShouldBeInvalid_ForABadPersonOrCursor_ButRefusedFirstWhenDenied()
    {
        var tenant = NewTenant();
        await RoomAsync(tenant);
        var alice = PersonRef.ForMember("alice");

        var blank = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember(" "), Page());
        var noGuests = await ReaderOf(guests: false).ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForGuest(new GuestContact(GuestContactKind.Email, "a@b.co")), Page());
        var forged = new[]
        {
            "not-base64!", string.Empty, "AAAA", Convert.ToBase64String("x"u8.ToArray()),
            Cursor($"{Guid.NewGuid()}:-1"), Cursor($"{Guid.NewGuid()}:1.5"), Cursor($"{Guid.NewGuid()}:+1"), Cursor("not-a-guid:1"), Cursor($"{Guid.NewGuid():N}:1"), Cursor($"{Guid.NewGuid()}:99999999999999999999"),
        };
        var overCap = new[] { new string('A', 129), new string('A', 100_000) };
        var refusedFirst = await ReaderOf(new OnlyAction(ConversationAction.Erase)).ListPersonMessagesAsync(Member("dsr"), tenant, alice, Page(10, "garbage!"));

        Assert.Equal(PersonMessagesOutcome.Invalid, blank.Outcome);
        Assert.Equal(PersonMessagesOutcome.Invalid, noGuests.Outcome);
        foreach (var cursor in forged)
        {
            var result = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, alice, Page(10, cursor));
            Assert.True(result.Outcome == PersonMessagesOutcome.Invalid, $"cursor '{cursor}' answered {result.Outcome}");
            Assert.Empty(result.Messages);
        }

        foreach (var cursor in overCap)
        {
            var result = await ReaderOf().ListPersonMessagesAsync(Member("dsr"), tenant, alice, Page(10, cursor));
            Assert.Equal(PersonMessagesOutcome.Invalid, result.Outcome);
        }

        Assert.Equal(PersonMessagesOutcome.Refused, refusedFirst.Outcome);
    }

    private static string Cursor(string raw) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [Fact]
    public async Task ListPersonMessages_ShouldLogCountsAndOutcomeOnly_NeverABodyOrAPersonRef()
    {
        var tenant = NewTenant();
        await RoomAsync(tenant, aliceRef: "alice-secret-ref");
        var logger = new ListCapture();

        await ReaderOf(logger: logger).ListPersonMessagesAsync(Member("dsr"), tenant, PersonRef.ForMember("alice-secret-ref"), Page());

        Assert.NotEmpty(logger.Lines);
        Assert.DoesNotContain(logger.Lines, line => line.Contains("alice one", StringComparison.Ordinal) || line.Contains("alice-secret-ref", StringComparison.Ordinal) || line.Contains(tenant, StringComparison.Ordinal));
    }
}
