namespace Themia.Conversations;

/// <summary>How <see cref="IConversationDataSubject.ListPersonMessagesAsync"/> ended.</summary>
public enum PersonMessagesOutcome
{
    /// <summary>The messages found were listed; none is a valid answer (the person has written nothing with text here, or was already erased).</summary>
    Listed = 0,

    /// <summary>The access policy refused <see cref="ConversationAction.ReadPersonMessages"/>; the list is empty because nothing was read, not because there are no messages.</summary>
    Refused = 1,

    /// <summary>The person reference is not valid, a guest was named but guest access is not configured, or the page cursor is not one this method returned.</summary>
    Invalid = 2,
}

/// <summary>One message a person posted, with its stored text.</summary>
/// <param name="ConversationId">The conversation it belongs to.</param>
/// <param name="Seq">Its sequence number in that conversation.</param>
/// <param name="CreatedAt">When it was posted (UTC).</param>
/// <param name="Body">The stored text, unmasked; never empty.</param>
public sealed record PersonMessage(Guid ConversationId, long Seq, DateTimeOffset CreatedAt, string Body);

/// <summary>Which page of a person's messages to read.</summary>
/// <param name="Cursor"><see langword="null"/> for the first page, otherwise the <see cref="PersonMessagesResult.NextCursor"/> of the previous page.</param>
/// <param name="Limit">The page size, at least 1; values above <see cref="ConversationOptions.MaxListLimit"/> are lowered to it.</param>
public sealed record PersonMessagesPage(string? Cursor, int Limit);

/// <summary>The result of <see cref="IConversationDataSubject.ListPersonMessagesAsync"/>.</summary>
/// <param name="Outcome">How the call ended.</param>
/// <param name="Messages">The messages, ordered by conversation id then sequence; empty, never <see langword="null"/>, unless <paramref name="Outcome"/> is <see cref="PersonMessagesOutcome.Listed"/> with messages found.</param>
/// <param name="NextCursor">The cursor of the next page, or <see langword="null"/> when this was the last one. Never compare the message count with the limit: keep reading until this is <see langword="null"/>.</param>
public sealed record PersonMessagesResult(PersonMessagesOutcome Outcome, IReadOnlyList<PersonMessage> Messages, string? NextCursor)
{
    /// <summary>Whether the call was allowed and the input valid, so an empty list means the person has no messages with text.</summary>
    public bool Listed => Outcome == PersonMessagesOutcome.Listed;
}
