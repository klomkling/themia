# Themia.Conversations

A per-object chat for members and guests: tenant-scoped conversations, participants, messages and attachments. Design:
`docs/superpowers/specs/2026-10-29-themia-conversations-design.md`.

**Status: the store and guests.** Schema, engine packages, options and the default-deny policy shipped first; this part adds `IConversationService` (open, join, post, list,
mark read, close) and the transaction-aware `IConversationEventSink`. Guest invites, the token exchange and read-time masking are in, and so are the retention sweep, legal hold and per-person erasure (see the last section); self-service re-invite, notification delivery, export and the ASP.NET Core
endpoints follow in later releases.

```csharp
services.AddThemiaConversations(o => o.DefaultRetention = TimeSpan.FromDays(180));   // limits + retention; default-deny policy
services.AddThemiaConversationsPostgres(connectionString);                           // dialect + runs the migration

var opened = await conversations.OpenAsync(actor, tenantId, new ConversationSubject("booking", "B-1"));
await conversations.JoinAsync(actor, tenantId, opened.ConversationId!.Value, "Somchai");
var posted = await conversations.PostAsync(actor, tenantId, opened.ConversationId.Value, new PostMessage(clientMessageId, "hello"));
```

- **Every call takes the `Actor` and the tenant.** Order inside a call: access policy, then the acting participant is resolved inside the transaction (this tenant
  and conversation, not left, kind matching the actor; a guest is proved by the hash of the `GuestSessionKey` it holds: unexpired, not revoked, participant not left, this tenant and conversation, checked inside the same transaction), then the idempotency read, the sequence counter, the inserts.
  A denied call, a stranger and another tenant's conversation all answer `Refused`.
- **Post is ordered and idempotent.** `Seq` is dense per conversation: the counter row lock serialises posters (PostgreSQL `RETURNING`, SQL Server `OUTPUT`, MySQL
  `LAST_INSERT_ID(expr)`). The same `ClientMessageId` returns `Duplicate` with the original message and overwrites nothing. A deadlock or lock timeout retries the whole
  transaction up to three times.
- **Events.** The default `IConversationEventSink` writes a `conversation_events` row (ids and `Seq`, never the text) in the post transaction, so a failed post leaves none;
  register your own sink to enlist elsewhere. Draining and debouncing the rows is a later part.
- **Padded keys are refused.** Tenant, subject, user reference and client message id with leading or trailing whitespace throw `ArgumentException`: MySQL and SQL Server
  compare strings without trailing spaces, PostgreSQL does not.
- **Member and partner references never collide.** `user_ref` is stored with a kind prefix (`m:` member, `p:` partner), so member 42 and partner 42 are two participants; a data-subject lookup by reference must use the same form. A reference may be at most 198 characters.
- **Limits.** The body cap counts `string.Length` (UTF-16 units). The per-participant post rate limit belongs to the ASP.NET Core part, with the other limits.
- **System actors** are not resolved to a participant yet (system lines arrive with the retention part).

- **Access policy.** `IConversationAccessPolicy` denies everything until you register your own; every later service call asks it first.
- **Tenant isolation is in the schema.** Every table carries `tenant_id`; each child binds its parent on `(tenant_id, conversation_id, ...)`, so a row cannot
  point at another tenant's, or another conversation's, participant or message. The compared string columns use a byte-exact collation on MySQL and SQL Server
  (`Acme` and `acme` are different tenants).
- **Retention is a setting, pending counsel review:** 180 days after the subject closes by default, per `SubjectType` if you list it. Do not treat the number as decided.
- **MariaDB is not supported**, like the rest of Themia.

## Guests

A guest is a participant invited by contact (e-mail, E.164 phone or LINE id). The app sends the link; the core only issues the token.

```csharp
services.AddThemiaChallenges(o => o.ConfigureConversationGuestPurpose(TimeSpan.FromHours(72)));   // + one Challenges engine registration
services.AddThemiaConversationGuests(o =>
{
    o.Peppers["2026-10"] = pepperBytes;      // >= 32 random bytes from your secret store
    o.CurrentPepperId = "2026-10";
});

var invite = await guests.InviteAsync(memberActor, tenantId, conversationId, new GuestContact(GuestContactKind.Email, "guest@example.com"), "Guest");
// hand invite.Token!.Reveal() to your sender; never store or log it (Token and the contact have no property that returns their text, so logging an invite or a contact does not write them out)
var session = await guestAccess.ExchangeAsync(tenantId, tokenFromThePostedForm);          // POST only
var actor = ConversationActor.ForGuest(new GuestSessionKey(cookieValue));
```

- **The session is the only way to act as a guest.** `ExchangeAsync` redeems the token (one use) and returns a 256-bit key once; the store keeps only its SHA-256. Every call
  with a guest actor re-proves the session in the same statement, so leaving the conversation, closing it, expiry or revocation end access at once. `GuestSessionKey` has
  no member that returns the text, so logging or serialising an actor does not leak it. Session length is `SessionLifetime` (default 7 days, an interim value).
- **Redeem from a POST, never a GET:** mail and chat link previewers fetch URLs and would spend the token. Move the token out of the URL, send `Cache-Control: no-store`
  and `Referrer-Policy: no-referrer`, and rate-limit the endpoint by address and tenant (the `.AspNetCore` part will).
- **Revocation is read-then-write.** A post already in flight can commit after a concurrent redeem revoked its key; the next call is refused.
- **One live link per guest.** A re-invite supersedes the earlier link ("the old link stopped working" is expected). The guest's earlier sessions end when the new link is
  redeemed, not when it is issued, so someone who only knows a contact cannot log the guest out. Every failed exchange is one `Refused`.
- **Limits are layered.** `Themia.Challenges` throttles per participant. The core adds `MaxGuestsPerConversation` (default 50). Per-contact and per-inviter delivery
  throttling (SMS pumping) belongs to the sender you write.
- **Contacts are hashed, never stored.** HMAC-SHA256 under a versioned pepper over `kind:value`; an e-mail is lower-cased, a phone must be E.164 (a national form would make
  one person two guests), a LINE id keeps its case. **Never remove a pepper id while any row carries it:** the guest would not be found, a re-invite would add a second
  participant and a data-subject lookup would miss the person. Rotate by adding an id and making it current; a guest is re-hashed when next invited.
- **Masking is a read-time projection** (`IConversationMasker`, default regex): for a guest viewer e-mail, phone numbers and handles in the text are replaced and staff show
  their role label (or "Staff"). Best effort, not a control. If the masker throws, the body is hidden (`[message hidden]`), never shown raw. The stored text stays whole.
- A guest who left is not re-added by an invite; a call to add them back arrives with the retention part.

## Retention, legal hold and erasure

```csharp
services.AddSingleton<ILegalHoldPort, MyHoldPort>();   // the app's authority on holds; or o.NoLegalHoldPort = true to opt out
services.AddSingleton<IStorageProvider>(storage);       // the attachment files; deleted before their rows

var swept = await retention.SweepAsync(tenantId, new SweepOptions(BatchSize: 100));   // schedule it per tenant
await retention.PlaceHoldAsync(staffActor, tenantId, conversationId);                // policy action Hold
var erased = await dataSubject.ErasePersonAsync(dsrActor, tenantId, PersonRef.ForMember("42"));   // policy action Erase
```

- **Sweep.** `IConversationRetention.SweepAsync` moves closed conversations past `retention_until` to `Expired` (`OpenAsync` already answers `PendingPurge` for them), then
  purges the expired ones, at most `BatchSize` purges per call (marking is one statement, and conversations that fail or are held do not use up the batch, so a stuck one cannot starve the rest): call again to continue. It returns `Expired`, `Purged`, `HeldSkipped` and `Failed` counts.
- **No hold port, no purge.** There is no default `ILegalHoldPort`: one that said "not held" would purge under a hold. Without a port the sweep still marks `Expired`, purges
  nothing, logs one warning and returns `SweepOutcome.HoldPortMissing`. Register a port, or set `ConversationOptions.NoLegalHoldPort` to say you have none. A port that throws
  counts as held-or-unknown: the conversation is kept and counted in `Failed`.
- **Purge protocol.** The port is asked just before the conversation is claimed (`Expired` to `Purging`; a port answer of "held" makes it `LegalHold` and skips it). The files
  are then deleted outside any transaction (`IStorageProvider.DeleteAsync` is idempotent; the key is the stored `storage_key` verbatim). One transaction then re-verifies
  `Purging`, writes the tombstone (subject, message and attachment counts), deletes attachments, guest sessions, messages, participants, events and finally the conversation (so
  the subject opens a new one), and raises `ConversationLifecycleKind.Purged`. A failed file delete or database step leaves the conversation `Purging`; the next sweep resumes it and asks the port again, so a hold placed in between
  stops the purge (files already deleted stay deleted). Do not run two sweeps of one tenant at the same time: the claim is re-verified before the files go, but the file deletes themselves are not under a lock. A `Purging` conversation cannot be reopened, joined or held (`HoldOutcome.PurgeInProgress`).
- **The accepted race.** A hold the app places between the port answering "not held" and the claim is not seen. The port is asked again after the claim, before any file is deleted, and once more before the rows are deleted, so a hold the port reports by then stops the purge. What stays open is a hold the port first reports after that last answer: it is not seen, and a hold the port never reports is never seen at all. Place holds through `PlaceHoldAsync` as well (it locks the row and
  sets `LegalHold`), and keep the port the source of truth at sweep time. `ReleaseHoldAsync` returns the conversation to `Active` and leaves `retention_until`, so the next sweep
  may expire it at once. The package never lifts a hold by itself.
- **Erasure.** `IConversationDataSubject.ErasePersonAsync` finds the person in the tenant (a member or partner by user reference, which keeps the `m:`/`p:` prefix apart; a guest
  by the hash of the contact they were invited with, trying every configured pepper) and, per conversation: deletes their attachment files, then in one transaction removes
  their attachment rows and guest sessions, redacts their messages (`body` NULL, `redacted_at` set; sequence numbers and the other participants' rows are unchanged) and
  anonymises the participant (display name `Erased participant`, user reference and contact hash cleared, marked left). It is idempotent: a second call erases nothing and
  returns `Erased`. A person who joins again afterwards is a new participant.
- **Listing a person's messages.** `IConversationDataSubject.ListPersonMessagesAsync(actor, tenantId, person, new PersonMessagesPage(cursor, limit))` returns the text the person posted, across the
  tenant's rooms ordered by conversation id then sequence, unmasked, with `NextCursor` to continue (null when done; the limit is clamped to `MaxListLimit`, each page is a point in time). It reads the same
  rows `ErasePersonAsync` redacts, so a file-only message is not listed, and rooms under hold or being purged are listed while their rows exist. Policy action `ReadPersonMessages` (separate from `ListPersonData`;
  not audited, so record the export in your own DSR log; grant it to the DSR actor only). Outcomes: `Listed`, `Refused`, `Invalid` (unknown person or a cursor this method did not issue).
- **Purging one room.** `IConversationDataSubject.PurgeConversationAsync(actor, tenantId, conversationId)` (or `PurgeConversationBySubjectAsync`, which never creates a room) deletes the whole
  conversation through the same purger as the retention sweep and returns counts only. Policy action `PurgeConversation` (deny by default if your policy does not know it). A legal hold (row state or
  `ILegalHoldPort`; without a port it defers unless `NoLegalHoldPort` is set) or an upload younger than `AttachmentUploadGrace` gives `Deferred` (`Held`) and deletes nothing. A file that cannot be deleted gives
  `Failed` and leaves the room `Purging`; call again to resume. `Failed` logs a warning with the id and the exception type only, never the exception text, so alert on the outcome in your own code. The
  upload guard only sees an upload whose staging row is younger than `AttachmentUploadGrace`: a `PutAsync` that runs longer than the grace can finish after the purge, so keep the grace above your slowest upload. The port is asked again after the claim, before any file is deleted and again before the rows: a hold that lands in between moves the room to `LegalHold` and the call (or the sweep) reports it held. A hold that lands during the file deletes keeps the messages, but the files already deleted stay gone. A repeat call gives `NotFound` with the counts from the tombstone. The tombstone has no actor: record who erased in your own audit.
- **Holds defer erasure.** A conversation under legal hold or being purged is reported in `DeferredConversationIds` (outcome `PartiallyErased` or `Deferred`) and untouched; the
  package keeps no queue, so the app's DSR record re-issues the call once the hold is lifted. A file that cannot be deleted lands in `FailedConversationIds`; its rows are untouched.
  If a hold lands after the files were deleted but before the transaction, the conversation is deferred with its files already gone (the accepted race again).
- **Lifecycle events.** `IConversationLifecycleSink` receives `Purged`, `ParticipantErased`, `HoldPlaced` and `HoldReleased` inside the transaction that made the change (ids and
  counts, never text, names or contacts). The default does nothing: `conversation_events` is not used, because a purge deletes it. Register your own sink for an audit trail;
  a sink that throws rolls the change back.
- **A post re-checks its participant** under the counter lock, so a person erased (or gone) while their post waited leaves no message behind; the post answers `Refused`.
- **Your policy must handle the new actions explicitly.** `ConversationAction.Hold`, `ReleaseHold` and `Erase` are new; the default policy denies them like everything else, but a policy that allows by exhaustive `switch` or by "any staff actor" needs a deliberate case. `Erase` is tenant-wide: its target has `ConversationId = null`, so decide it on the actor and tenant alone. `Hold` and `ReleaseHold` name the conversation.

## Attachments

`AddThemiaConversationAttachments()` registers `IConversationAttachments` (needs an `IStorageProvider` and an `IImageProcessor`, otherwise startup fails). `PostAsync(actor, tenantId, conversationId, message, files)` posts a message with files; `OpenAsync(actor, tenantId, conversationId, attachmentId)` returns a presigned URL (`AttachmentDownloadLifetime`, default 60 s, never above 15 min) that forces a download. `ListAsync` shows each message's `Attachments`. The body may be empty when there is a file.

- **Checks, before anything is stored:** count, per-message and per-conversation bytes, `AllowedAttachmentContentTypes` (default jpeg, png, webp, pdf; wildcards and SVG are refused when the options validate), and the file's magic bytes must match the declared type. Images are re-encoded by `IImageProcessor` (default options: 1600 px, WebP), which drops EXIF and GPS; an image that cannot be decoded rejects the message. The stored name is the sanitised leaf of the client's name.
- **Outcomes:** `AttachmentRejected` (any of the above), `QuotaExceeded` (the quota is re-checked under the counter lock, so racing posts cannot pass it together), plus the usual `Refused`, `Closed` and `InvalidMessage`. A refused or repeated post (same `ClientMessageId`) stores no second set of objects.
- **Write order:** staging row committed, object written, then one transaction inserts the message and the attachment rows and deletes the staging rows. Any other end deletes the objects (`CancellationToken.None`). `conversation_attachment_uploads` keeps every key that can exist in storage reachable from the database: erasure and purge delete the keys of their scope, and the retention sweep deletes entries older than `AttachmentUploadGrace` (1 h, keep it longer than your longest upload).
- **Download** needs `ConversationAction.Read` and participation, like `ListAsync`; another tenant's or conversation's id answers `Refused`. The URL is a bearer for its lifetime. The link signs a `Content-Disposition: attachment`; both S3 and the local provider (served by `MapThemiaLocalStorage`) honour it.
- **PDFs are stored as uploaded** (only images are re-encoded), so a PDF can carry active content or its own metadata; the forced attachment disposition is what keeps a browser from rendering it on your origin.
- **Documents:** the allow-list may also name DOCX, XLSX, PPTX (`application/vnd.openxmlformats-officedocument.*`), `text/plain` and `text/csv`; any other type fails when the options validate. An Office file must be an OOXML package (a zip with `[Content_Types].xml` and its main part, no `vbaProject.bin` or ActiveX part). This is a shape check, not a malware scan: embedded OLE objects, DDE fields and external relationships (remote templates, links) are not inspected, so an adopter that needs that scans in its storage layer; legacy `.doc/.xls/.ppt` and password-protected files (OLE2) are refused, so tell users to export to PDF or DOCX. Text must be UTF-8: Thai Excel's "CSV (Comma delimited)" (Windows-874) and "Unicode text" (UTF-16) are refused, so ask for "CSV UTF-8". The stored name always takes the extension of the stored type. A CSV can carry formulas (`=HYPERLINK(...)`); neutralising them is the reader's job. `MaxAttachmentBytesByContentType` sets a smaller cap per type.
- **Not covered:** virus scan. Redaction today happens only through erasure, which deletes the person's files with the message bodies (tested); there is no staff-redact call yet, and one added later must delete the files of the message it redacts. An erasure that races an upload still in flight can leave that one object only if the process also crashes before it finishes.

### Staff oversight open of a file

`IConversationOversightAttachments.OpenAsync(actor, tenantId, conversationId, attachmentId)` gives staff a short-lived download URL for a file in a room they are not in. It follows the same order as `ReadAsync`: member with a user reference, policy `OversightRead`, audit port present, then one transaction that checks the room is not `Purging`, finds the file in that room and tenant, writes the audit row (`OversightRead` with `AttachmentId` set, `Count` 1) and commits. The URL is signed only after the commit; if the audit fails the outcome is `AuditFailed` and no URL exists. The staff member does not become a participant and no read marker moves. The file name goes through the masker like for a member.

- **Not covered:** an erasure that deletes the file while the URL is being issued can hand out a URL to an object that is already gone (404 at fetch); member `OpenAsync` has the same race.

## Closing a room from a host job

`IConversationCloser.CloseAsSystemAsync(actor, tenantId, conversationId)` closes a room without the job joining it. The actor is `new ConversationActor(ConversationActorKind.System, "my-nightly-close")`; the `UserRef` is required and names the job. Your `IConversationAccessPolicy` decides, so grant `ConversationAction.Close` per job (`actor.Kind == System && actor.UserRef == "my-nightly-close"`), never to every system actor. The default policy denies. Never pass a conversation id taken from a request without your own authorization: the policy sees the job, not the requester. The room becomes read-only and its retention clock starts; no participant is created and no message is posted. An unknown or another tenant's id answers `Refused`; a closed room answers `AlreadyClosed`.

## Notification drain

`IConversationNotifications.DrainAsync(DrainOptions? options, ct)` batches unread messages into one notification per recipient and hands each to your `IConversationNotificationSubscriber`; the package sends nothing itself. Schedule the call from your own job (for example on `Themia.Scheduling`); several nodes may run it at once.

- **Debounce.** A recipient is notified once their oldest unread message is older than `ConversationOptions.NotifyDebounce` (default 2 minutes, a fixed window, not reset by later posts). 20 posts in the window become one notification with `UnreadCount` and `LastSeq`.
- **State** is the new `conversation_notify_cursors` table (migration `202611140001`, composite key, no id column). A recipient who read everything, left, or was erased gets nothing; redacted messages are not counted.
- **At-least-once.** The subscriber is called outside any transaction, then the cursor moves. A throw leaves the recipient due, is logged at Warning and counted in `DrainResult.Failed`; the next drain retries it. A drain that outlives `NotifyLeaseDuration` (default 5 minutes) loses its lease: counted in `LeaseLost`, the other drain owns the recipient. Dedupe on `ConversationNotification.BatchId` (stable for conversation, recipient and `LastSeq`) for at least the lease plus the debounce. Do not throw for a permanent failure.
- **No subscriber registered:** `DrainOutcome.SubscriberMissing`, nothing claimed.
- **Needs the default `IConversationEventSink`.** An app that replaces it writes no events, so the drain finds nothing.
- Notifications carry ids and counts only, never message text or contact data; the app resolves the contact and channel from `ParticipantId`.
- `BatchSize` is 1 to 1000 per call; call again to continue. Lock hints are per engine (`SKIP LOCKED` on PostgreSQL and MySQL 8, `UPDLOCK, READPAST` on SQL Server) on the cursor row only, so `MarkRead` and posts are never blocked.

## Staff oversight read

`IConversationOversight.ReadAsync(actor, tenantId, conversationId, afterSeq, limit)` lets staff read a room they are not a participant of. It does not join the reader and does not move any read marker.

- Only a **member with a user reference** can use it; a partner, guest or system actor is refused inside the package, whatever the policy says. The policy must also allow `ConversationAction.OversightRead` (the default policy denies it, like every action). Allow it narrowly: bodies are shown as they are to a member participant (through the masker), so the policy is what decides who may read customer conversations.
- **Every read is audited, or nothing is returned.** Register an `IConversationReadAudit`; there is no default. Without one the call answers `OversightReadOutcome.AuditPortMissing` before it touches any conversation. The port is called inside the read transaction (same connection), so what it writes commits with the read; if it throws, the read is rolled back and the call answers `AuditFailed` with no messages (cancellation is rethrown).
- The audit entry carries ids, the reader's kind and user reference, the number of messages in the page (0 for an empty page: the room was still opened) and the read time. Never message text, names or contacts.
- The port must let a failure propagate and be safe for concurrent use (one registration serves every read). A port that catches its own SQL error and carries on can leave the transaction unusable (PostgreSQL aborts it); the read then answers `AuditFailed` and returns nothing.
- Deduplication (for example one row per reader and conversation per 15 minutes, bucketing on `ReadAt`) and the retention of the audit trail belong to the app's port; the package keeps no table for it.
- A conversation on legal hold or past its retention date is readable; one being purged (`Purging`) is refused, as is an unknown conversation or another tenant's (the same answer, so the call is not an existence check). A refusal is not audited by the package; the policy saw it.
- The audit row and the page are committed together, then the page is returned. A crash between the commit and the return leaves an audited read with no data delivered, which is the safe direction.
- The state check and the page select are separate statements without a lock: a purge that claims the conversation in between can leave a partial page, which is audited with its count. Accepted (the purge deletes the room right after).
