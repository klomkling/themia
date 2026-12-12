namespace Themia.Telegram;

/// <summary>The Telegram user that signed <c>initData</c>. Only fields the signature covers.</summary>
public sealed class TelegramUser
{
    /// <summary>The Telegram user id. Always positive.</summary>
    public long Id { get; init; }

    /// <summary>The username without <c>@</c>, or <see langword="null"/> when the user has none.</summary>
    public string? Username { get; init; }

    /// <summary>The first name, or <see langword="null"/> when absent.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name, or <see langword="null"/> when absent.</summary>
    public string? LastName { get; init; }

    /// <summary>Prints no personal data, so a result passed to a logger does not leak it.</summary>
    public override string ToString() => nameof(TelegramUser);
}
