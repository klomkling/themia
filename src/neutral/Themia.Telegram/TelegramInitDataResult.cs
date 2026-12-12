namespace Themia.Telegram;

/// <summary>The answer of <see cref="ITelegramInitDataValidator.Validate"/>.</summary>
/// <remarks>
/// <see cref="User"/>, <see cref="StartParam"/> and <see cref="AuthDate"/> are <see langword="null"/> on every outcome except
/// <see cref="TelegramInitDataOutcome.Valid"/>, including <see cref="TelegramInitDataOutcome.Expired"/>: nothing from a refused
/// string is handed back.
/// </remarks>
public sealed class TelegramInitDataResult
{
    /// <summary>What the check decided.</summary>
    public TelegramInitDataOutcome Outcome { get; init; }

    /// <summary><see langword="true"/> only for <see cref="TelegramInitDataOutcome.Valid"/>.</summary>
    public bool Succeeded => Outcome == TelegramInitDataOutcome.Valid;

    /// <summary>The verified user, when <see cref="Succeeded"/>.</summary>
    public TelegramUser? User { get; init; }

    /// <summary>
    /// The <c>start_param</c> of the Mini App link, when present. Signed by Telegram, but chosen by whoever built the link: treat it
    /// as untrusted text, and as a one-time secret when it carries a linking token (do not log it).
    /// </summary>
    public string? StartParam { get; init; }

    /// <summary>When Telegram signed the data, when <see cref="Succeeded"/>.</summary>
    public DateTimeOffset? AuthDate { get; init; }

    /// <summary>
    /// The verified signature, as 64 lowercase hex digits, when <see cref="Succeeded"/>. Key a replay store on this value, not on the raw
    /// text of the input: <c>%39</c> and <c>9</c> are the same digit once decoded.
    /// </summary>
    public string? Hash { get; init; }

    /// <summary>Prints the outcome only: the user and the start parameter must not reach a log through a result.</summary>
    public override string ToString() => $"{nameof(TelegramInitDataResult)}({Outcome})";
}
