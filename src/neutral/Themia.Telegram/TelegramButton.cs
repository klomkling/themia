namespace Themia.Telegram;

/// <summary>One inline keyboard button. Create it with <see cref="Url"/> or <see cref="WebApp"/>.</summary>
public sealed class TelegramButton
{
    private TelegramButton(string text, Uri url, bool isWebApp)
    {
        Text = text;
        Address = url;
        IsWebApp = isWebApp;
    }

    /// <summary>The label.</summary>
    public string Text { get; }

    /// <summary>The link the button opens.</summary>
    public Uri Address { get; }

    /// <summary><see langword="true"/> for a Mini App button.</summary>
    public bool IsWebApp { get; }

    /// <summary>A button that opens a web page. Works in every chat, groups included.</summary>
    /// <param name="text">The label. Not empty.</param>
    /// <param name="url">An absolute http or https address.</param>
    /// <returns>The button.</returns>
    /// <exception cref="ArgumentException">The label is empty or the address is not an absolute http(s) address.</exception>
    public static TelegramButton Url(string text, string url) => Create(text, url, isWebApp: false, requireHttps: false);

    /// <summary>
    /// A button that opens a Mini App. Telegram allows it only in private chats: a group alert needs <see cref="Url"/> buttons.
    /// </summary>
    /// <param name="text">The label. Not empty.</param>
    /// <param name="url">An absolute https address.</param>
    /// <returns>The button.</returns>
    /// <exception cref="ArgumentException">The label is empty or the address is not an absolute https address.</exception>
    public static TelegramButton WebApp(string text, string url) => Create(text, url, isWebApp: true, requireHttps: true);

    /// <summary>Prints no label or address.</summary>
    public override string ToString() => nameof(TelegramButton);

    private static TelegramButton Create(string text, string url, bool isWebApp, bool requireHttps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        var parsed = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri : null;
        var schemeOk = parsed is not null && (parsed.Scheme == Uri.UriSchemeHttps || (!requireHttps && parsed.Scheme == Uri.UriSchemeHttp));
        if (!schemeOk)
        {
            throw new ArgumentException(requireHttps ? "The address must be an absolute https address." : "The address must be an absolute http or https address.", nameof(url));
        }

        return new TelegramButton(text, parsed!, isWebApp);
    }
}
