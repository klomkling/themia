# Themia.Telegram

Building blocks for a Telegram bot and Mini App host: verify the `initData` a Mini App page hands to your API, and check the secret
Telegram echoes on webhook calls. `net8.0;net10.0`, no ASP.NET dependency. (A Bot API send client follows in a later release.)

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

## Rules a caller must follow

- **`initData` is a bearer credential until it expires.** The package keeps no record of used values: one-time use is your job
  (store the `hash` field, which is always 64 lowercase hex digits, or the `query_id`, for the maximum age). Never log the input.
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
