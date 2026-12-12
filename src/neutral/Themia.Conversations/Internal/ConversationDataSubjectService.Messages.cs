using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using Microsoft.Extensions.Logging;

namespace Themia.Conversations.Internal;

internal sealed partial class ConversationDataSubjectService
{
    private const char CursorSeparator = ':';

    /// <summary>A cursor this service issues is at most 76 characters (a GUID, a separator and a 19-digit sequence, base64url); anything longer is refused before it is decoded.</summary>
    private const int MaxCursorLength = 128;

    /// <summary>Text only: a message with files and no text is stored as an empty string, and erasure redacts it but there is nothing to export.</summary>
    private const string ListMessagesSql = "SELECT seq AS Seq, body AS Body, created_at AS CreatedAt FROM conversation_messages WHERE " + PersonMessages + " AND body <> '' AND seq > @AfterSeq ORDER BY seq ";

    /// <inheritdoc />
    public async Task<PersonMessagesResult> ListPersonMessagesAsync(ConversationActor actor, string tenantId, PersonRef person, PersonMessagesPage page, CancellationToken cancellationToken = default)
    {
        ConversationInput.Actor(actor);
        ConversationInput.Tenant(tenantId, nameof(tenantId));
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentOutOfRangeException.ThrowIfLessThan(page.Limit, 1);

        if (!await policy.CanAsync(actor, new ConversationTarget(tenantId, null), ConversationAction.ReadPersonMessages, cancellationToken))
        {
            return new PersonMessagesResult(PersonMessagesOutcome.Refused, [], null);
        }

        (Guid ConversationId, long Seq)? after = null;
        if (page.Cursor is not null)
        {
            if (!TryParseCursor(page.Cursor, out var parsed))
            {
                return new PersonMessagesResult(PersonMessagesOutcome.Invalid, [], null);
            }

            after = parsed;
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        if (await FindParticipantsAsync(connection, tenantId, person, cancellationToken) is not { } found)
        {
            return new PersonMessagesResult(PersonMessagesOutcome.Invalid, [], null);
        }

        var limit = Math.Min(page.Limit, (options ?? new ConversationOptions()).MaxListLimit);
        var rows = new List<PersonMessage>();
        var rooms = 0;
        foreach (var room in found.GroupBy(static f => f.ConversationId, static f => f.ParticipantId).OrderBy(static g => g.Key))
        {
            // The cursor is a position, not a lookup: its room may be gone, so rooms that sort before it are skipped and later ones start at the beginning.
            var order = after is { } cursor ? room.Key.CompareTo(cursor.ConversationId) : 1;
            if (order < 0)
            {
                continue;
            }

            rooms++;
            rows.AddRange(await ReadRoomAsync(connection, tenantId, room.Key, room.ToList(), order == 0 ? after!.Value.Seq : 0, limit + 1 - rows.Count, cancellationToken));
            if (rows.Count > limit)
            {
                break;
            }
        }

        var more = rows.Count > limit;
        if (more)
        {
            rows.RemoveAt(limit);
        }

        logger.LogInformation("Listed {Messages} messages in {Conversations} conversations ({More} more)", rows.Count, rooms, more);
        return new PersonMessagesResult(PersonMessagesOutcome.Listed, rows, more ? EncodeCursor(rows[^1]) : null);
    }

    /// <summary>
    /// The next messages of one room after a sequence. A room can hold two participant rows of one guest (two peppers), so each is read for at most <paramref name="need"/> rows
    /// and the results are merged by sequence.
    /// </summary>
    private async Task<IEnumerable<PersonMessage>> ReadRoomAsync(DbConnection connection, string tenantId, Guid conversationId, List<Guid> participants, long afterSeq, int need, CancellationToken cancellationToken)
    {
        var rows = new List<PersonMessage>();
        foreach (var participantId in participants)
        {
            var read = await connection.QueryAsync<PersonMessageRow>(new CommandDefinition(
                ListMessagesSql + dialect.LimitClause + ";",
                new { TenantId = tenantId, ConversationId = conversationId, ParticipantId = participantId, AfterSeq = afterSeq, Limit = need },
                cancellationToken: cancellationToken));
            rows.AddRange(read.Select(r => new PersonMessage(conversationId, r.Seq, ConversationTime.ToUtc(r.CreatedAt), r.Body)));
        }

        return rows.OrderBy(static m => m.Seq).Take(need);
    }

    private static string EncodeCursor(PersonMessage last)
    {
        var raw = string.Create(CultureInfo.InvariantCulture, $"{last.ConversationId:D}{CursorSeparator}{last.Seq}");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Strict: only a string <see cref="EncodeCursor"/> can produce is accepted.</summary>
    private static bool TryParseCursor(string cursor, out (Guid ConversationId, long Seq) parsed)
    {
        parsed = default;
        if (cursor.Length > MaxCursorLength)
        {
            return false;
        }

        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '=');
            var raw = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(padded));
            var parts = raw.Split(CursorSeparator);
            if (parts.Length != 2
                || !Guid.TryParseExact(parts[0], "D", out var conversationId)
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var seq))
            {
                return false;
            }

            parsed = (conversationId, seq);
            return EncodeCursor(new PersonMessage(conversationId, seq, default, string.Empty)) == cursor;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }

    private sealed class PersonMessageRow
    {
        public long Seq { get; set; }

        public string Body { get; set; } = string.Empty;

        public object CreatedAt { get; set; } = null!;
    }
}
