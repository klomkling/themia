# Themia.Telegram

Building blocks for a Telegram bot and Mini App host: verify the `initData` a Mini App page hands to your API, and check the secret
Telegram echoes on webhook calls. `net8.0;net10.0`, no ASP.NET dependency. A `sendMessage` client (`ITelegramBotClient`) sends the alerts and replies.

## Use

```csharp
services.AddThemiaTelegram(o =>
{
    o.Enabled = configuration.GetValue<bool>("Telegram:Enabled");
    o.BotToken = configuration["Telegram:BotToken"] ?? string.Empty;      // secret store, never source control
    o.InitDataMaxAge = TimeSpan.FromMinutes(5);
});
services.AddThemiaTelegramWebhook(); // only a host that receives webhooks; needs Telegram:WebhookSecret when enabled
```

```csharp
var result = validator.Validate(rawInitData);   // Telegram.WebApp.initData, never initDataUnsafe
if (!result.Succeeded) return Unauthorized();   // one uniform answer; log result.Outcome, never the input
var telegramUserId = result.User!.Id;
```

## Sending

```csharp
services.AddThemiaTelegramClient();   // after AddThemiaTelegram

var result = await bot.SendMessageAsync(new TelegramMessage
{
    ChatId = chatId,
    Text = "<b>Order paid</b>",
    ParseMode = TelegramParseMode.Html,
    Buttons = [TelegramButton.Url("Open", "https://admin.example.test/orders/1")],
}, ct);
```

One attempt per call. The client never retries and never sleeps: `sendMessage` has no idempotency key, so a retry after an unclear
failure can send twice. Act on `result.Outcome`:

| Outcome | Meaning | Do |
|---|---|---|
| `Sent` | Telegram accepted it. `MessageId` is `null` when the reply body was unreadable: it is still sent, do not resend. | Mark sent. |
| `Disabled` | Not enabled or no token. Nothing was sent. | Do not mark sent. |
| `Transient` | Network fault, timeout, 5xx or 429. `RetryAfter` is Telegram's own value, uncapped. | Retry later, with your own cap. |
| `RecipientUnreachable` | Blocked the bot, never started it, or chat not found. | Stop sending to this recipient. |
| `Terminal` | Refused for good: bad token, bad markup, text too long, migrated chat. `MigratedToChatId` is set when a group became a supergroup. | Fix the cause; for a migrated chat, store the new id and send again. |

Things to know:

- The status code decides the outcome, the body only adds detail. A `2xx` with a broken body is still `Sent`.
- The text is not length-checked here. Telegram counts 4096 characters after parsing markup, so it decides; an over-long text comes
  back `Terminal`.
- `ParseMode.Html`: escape `<`, `>` and `&` in any user data yourself, or Telegram refuses the whole message.
- A `TelegramButton.WebApp` button works in private chats only. A group or channel alert needs `TelegramButton.Url` buttons.
- `Description` can quote part of the message text. `ToString()` on results and messages prints no text, chat id or description.
- The bot token is part of the request URL. The client removes the built-in HTTP loggers and turns off `System.Net.Http` activity
  and header propagation on its own handler. A host that adds a handler to every client with `ConfigureHttpClientDefaults` takes
  that off its hands: a standard resilience handler there would also retry `sendMessage` and can send duplicates, and a logging or
  tracing handler there sees the URL. Exclude the `Themia.Telegram` client from such defaults.
- `Themia.Exceptional` keeps its own small Telegram sender for exception alerts; the two do not share state.

## Rules a caller must follow

- **`initData` is a bearer credential until it expires.** The package keeps no record of used values: one-time use is your job
  (store `result.Hash`, the verified signature as 64 lowercase hex digits, not the raw text: `%39` and `9` decode to the same digit).
  Keep each key until `AuthDate + InitDataMaxAge` plus the 60 s of future skew the check allows, so no accepted value can come back
  after its key is gone. Never log the input.
- **`user` is required.** A string without it is refused (`MissingField`); a Mini App opened from an inline button or attachment menu
  can lack it, so such a launch cannot sign a user in.
- **A null `BotToken` (when enabled) or a null or malformed `WebhookSecret` fails start with the options message**, not an exception from inside the check.
- **Show one answer for every refusal.** `Outcome` is for your logs, not the client.
- **`StartParam` is untrusted text** chosen by whoever built the link; when it carries a linking token, treat it as a one-time secret.
- **`User`, `StartParam` and `AuthDate` are `null` unless the outcome is `Valid`**, `Expired` included.
- **A webhook controller must answer 401 with no body.** Under `[ApiController]`, `Unauthorized()` becomes a ProblemDetails body.
  Use:

  ```csharp
  if (!verifier.IsValid(Request.Headers["X-Telegram-Bot-Api-Secret-Token"])) { Response.StatusCode = 401; return new EmptyResult(); }
  ```

- **`WebhookSecret`** is 16 to 256 characters of `A-Z a-z 0-9 _ -`. A send-only host leaves it empty; the verifier then refuses all.

## Migrating from a hand-rolled authenticator

`InitDataMaxAgeSeconds` (int) becomes `InitDataMaxAge` (`TimeSpan`). The old key is ignored silently, and a bare `300` bound to a
`TimeSpan` means 300 days: the one-hour cap refuses it at host start. A duplicated field, a raw line break in a value, an
out-of-range `auth_date` and a `user` without a positive numeric `id` are all refused with a typed outcome, never an exception.
