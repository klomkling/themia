namespace Themia.Conversations;

/// <summary>
/// Closes a conversation on behalf of a host job (a nightly close, a retention step), without the job joining the room as a participant.
/// Kept apart from <see cref="IConversationService"/> so an adopter's own implementation of that interface keeps compiling.
/// </summary>
/// <remarks>
/// The host's <see cref="IConversationAccessPolicy"/> is the only gate and is asked for <see cref="ConversationAction.Close"/> with the actor unchanged; the default
/// policy denies, so nothing closes until the host grants it. Grant it per job (<c>Kind == System</c> and a specific <see cref="ConversationActor.UserRef"/>), never to every
/// system actor. Never pass a conversation id taken from a request without your own authorization: the policy sees the job, not the requester.
/// </remarks>
public interface IConversationCloser
{
    /// <summary>
    /// Closes the conversation and starts its retention clock, exactly as <see cref="IConversationService.CloseAsync"/> does for a participant: no participant is created
    /// and no message is posted. An unknown conversation, or one of another tenant, is <see cref="CloseOutcome.Refused"/>.
    /// </summary>
    /// <param name="actor">The job: <see cref="ConversationActorKind.System"/> with a <see cref="ConversationActor.UserRef"/> naming it.</param>
    /// <param name="tenantId">The tenant that owns the conversation.</param>
    /// <param name="conversationId">The conversation to close.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="ArgumentException"><paramref name="actor"/> is not a system actor or has no <see cref="ConversationActor.UserRef"/>.</exception>
    Task<CloseResult> CloseAsSystemAsync(ConversationActor actor, string tenantId, Guid conversationId, CancellationToken cancellationToken = default);
}
