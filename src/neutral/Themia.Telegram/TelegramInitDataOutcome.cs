namespace Themia.Telegram;

/// <summary>Why <see cref="ITelegramInitDataValidator.Validate"/> accepted or refused an <c>initData</c> string.</summary>
/// <remarks>
/// Log the outcome, never the input: <c>initData</c> is a bearer credential until it expires. Answer a refused login with one
/// uniform response whatever the outcome, so the outcome does not tell a caller which check failed.
/// </remarks>
public enum TelegramInitDataOutcome
{
    /// <summary>Signed with this bot's token, fresh, and carries a valid user.</summary>
    Valid,

    /// <summary>Telegram is not enabled or no bot token is set. Nothing was checked.</summary>
    Disabled,

    /// <summary>Not a well-formed <c>initData</c> string: empty, too long, bad escapes, a raw line break in a field, a malformed or out-of-range <c>auth_date</c>, a bad <c>hash</c>, or an oversize <c>start_param</c>.</summary>
    Malformed,

    /// <summary>A field name appears twice. A signed value could otherwise be shadowed.</summary>
    DuplicateKey,

    /// <summary><c>hash</c>, <c>auth_date</c> or <c>user</c> is missing.</summary>
    MissingField,

    /// <summary>The signature does not match this bot's token.</summary>
    SignatureMismatch,

    /// <summary>Correctly signed, but <c>auth_date</c> is older than <see cref="TelegramOptions.InitDataMaxAge"/>.</summary>
    Expired,

    /// <summary>Correctly signed, but <c>auth_date</c> is more than a minute ahead of this host's clock.</summary>
    FutureDated,

    /// <summary>Correctly signed, but <c>user</c> is not a JSON object with a positive numeric <c>id</c>.</summary>
    InvalidUser,
}
