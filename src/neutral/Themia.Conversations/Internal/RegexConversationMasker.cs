using System.Text.RegularExpressions;

namespace Themia.Conversations.Internal;

/// <summary>
/// The default masker: for a guest viewer, e-mail addresses, phone numbers and chat handles in the text are replaced. Best effort. The work is bounded by
/// linear-time patterns and an input length cap, not by a wall-clock timeout (which fires on a busy machine, whatever the input). Text over the cap throws,
/// and the store treats that, like any other exception, as a failure to mask (the body is hidden). <c>\d</c> matches every Unicode digit, so Thai digits are masked too.
/// </summary>
internal sealed class RegexConversationMasker : IConversationMasker
{
    // The column holds BodyColumnWidth characters, which can be twice as many UTF-16 units.
    private const int MaxInputLength = 2 * ConversationOptions.BodyColumnWidth;

    // NonBacktracking makes the engine guarantee linear time; every pattern must keep it (it rejects lookarounds and backreferences).
    private const RegexOptions Linear = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking;

    internal static readonly (Regex Pattern, string Replacement)[] Rules =
    [
        (new Regex(@"[^\s@<>]+@[^\s@<>]+\.[^\s@<>]+", Linear), "[email hidden]"),
        (new Regex(@"\+?\d(?:[\s().\-]?\d){6,}", Linear), "[phone hidden]"),
        (new Regex(@"\bline(?:\s+id)?\s*[:=]\s*\S+", Linear), "[handle hidden]"),
        (new Regex(@"(?<pre>^|[^\w@])@\w{2,}", Linear), "${pre}[handle hidden]"),
    ];

    public ConversationMessage Mask(ConversationActorKind viewer, ConversationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (viewer != ConversationActorKind.Guest || message.Body is null)
        {
            return message;
        }

        var body = message.Body;
        if (body.Length > MaxInputLength)
        {
            throw new InvalidOperationException("The text is too long to mask.");
        }

        foreach (var (pattern, replacement) in Rules)
        {
            body = pattern.Replace(body, replacement);
        }

        return message with { Body = body };
    }
}
