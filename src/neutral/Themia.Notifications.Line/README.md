# Themia.Notifications.Line

LINE Messaging API sender: push a text message with an optional link, and probe whether a user is
reachable. `net8.0;net10.0`, no framework dependency, one channel access token per host.

## Use

```csharp
services.AddThemiaLineMessaging(o =>
{
    o.Enabled = configuration.GetValue<bool>("Line:Enabled");
    o.ChannelAccessToken = configuration["Line:ChannelAccessToken"] ?? string.Empty;
    o.MaxRetries = 0; // when the caller has its own outbox
});

var result = await line.PushAsync(userId, text, link, retryKey, cancellationToken);
```

## Rules a caller must follow

- **One retry key per message and recipient.** Do not use a business record id alone. If two
  recipients share a key, LINE answers the second push with a conflict, which reads as `Accepted`,
  and that person receives nothing. Store one key per outbox row, or derive it from both ids.
- **Retry with the same key, recipient and content, within 24 hours** of the first request. Later,
  LINE can send the message a second time.
- **`Accepted` is not delivery.** LINE accepts pushes to users who blocked the account, are not
  friends or deleted their account.
- **Do not record a message as sent on `Disabled`.**
- **Reachability is advisory.** `Unreachable` covers not a friend, blocked, an unknown id and a friend
  who has not consented to profile access. `Reachable` does not prove friendship. Do not skip a send
  that matters only because of the probe; use it for status display.
- **`RateLimited`** also covers an exhausted monthly quota, which does not clear by retrying.
- **`LineAuthorizationException`** (HTTP 401 or 403) is a deployment error. Do not count it as a failed
  message.

## Retries and time limits

The client retries a server error (except 501 and 505), a network failure or a timeout, `MaxRetries`
times. One call, push or probe, can take:

| Options | Worst case |
|---|---|
| Default (2 retries, 10 s per attempt) | about 33 s |
| Limits (5 retries, 5 min per attempt) | more than 30 min |

A resilience handler added to all HttpClients (for example through `ConfigureHttpClientDefaults`, as
service-default templates do) retries on top of the client's own attempts and applies its own time
limits, so these figures no longer hold. A push keeps its retry key across those repeats.

## Privacy

The package writes no logs, and its HttpClient has request logging and HTTP tracing turned off,
because the profile URL carries the user id. Handlers you add to all clients and `System.Net` event
listeners are not covered.
