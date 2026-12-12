# Second-factor reset runbook

When a user has lost every second factor and cannot sign in. Two paths: the in-app admin reset (preferred) and the database break-glass reset (no app admin available).

Both wipe the user's methods, unused recovery codes, pending enrolments and user state in one transaction and write a `second_factor_audit` row. The user then signs in with their password and enrols again.

## 1. In-app admin reset

Call `ISecondFactorAdminService.ResetAsync(actor, actorProof, targetUserId, reason)`.

- The actor must hold a fresh strong proof (re-verify if `StepUpRequired`), cannot reset themselves and must be allowed to act on the target by the role-level rule (`RoleLevelPolicy.CanActOn`): a strictly lower level, or a Level1 actor on another Level1 user (`NotAllowed` otherwise).
- `reason` is required, at most 500 characters, and goes only into the audit row. **Do not put personal data in it.**
- `SessionsNotRevoked` means the reset was applied but a session observer failed. Repeat the call; it is idempotent.

## 2. Break-glass (SQL)

Run as a named operator role, never as the application role. Create that role `NOLOGIN` and grant it to a named operator only for the duration of an incident, then revoke it: the table grants below let a holder delete second-factor rows directly, without the audit row the function writes (the audit table itself is INSERT-only for it).

```sql
-- once, by a DBA: the operator role needs EXECUTE on BOTH functions (the wrapper calls the inner one,
-- and neither is SECURITY DEFINER, so the caller's own table privileges apply) plus these table rights.
-- Run it as a role that may grant them; if migrations ran as another owner, the application role needs
-- EXECUTE on second_factor_reset_user only (the application never calls the break-glass wrapper).
GRANT USAGE ON SCHEMA public TO ops_break_glass;
GRANT EXECUTE ON FUNCTION second_factor_break_glass_reset(text, text, text) TO ops_break_glass;
GRANT EXECUTE ON FUNCTION second_factor_reset_user(text, text, text, text, text, timestamptz) TO ops_break_glass;
GRANT SELECT, DELETE ON second_factor_methods, second_factor_recovery_codes,
    second_factor_webauthn_ceremonies, second_factor_user_state TO ops_break_glass;
GRANT INSERT ON second_factor_audit TO ops_break_glass;

-- as that role (tenant NULL for a platform user)
SELECT second_factor_break_glass_reset('<tenant-id>', '<user-id>', 'ticket 1234: lost phone and codes');
```

The audit actor is `db:<session_user>`. A blank reason raises. **Do not put personal data in the reason.**

### Wrapping the functions (SECURITY DEFINER)

`second_factor_reset_user` takes the audit actor from its caller (the in-app admin reset passes the staff member). Anyone who can call it can write any actor. With invoker rights that adds nothing, since the caller already needs INSERT on `second_factor_audit`. A `SECURITY DEFINER` wrapper changes that: its callers hold no table grants, so the wrapper decides what the audit says.

- A definer wrapper calls `second_factor_break_glass_reset`, which records `db:<session_user>` (the real login, even under `SECURITY DEFINER`), or derives the actor itself.
- It never passes a caller-supplied actor to `second_factor_reset_user`, and never grants EXECUTE on `second_factor_reset_user` to the wrapper's callers.

Both functions pin `search_path` to `pg_catalog`, the schema the tables were migrated into, then `pg_temp`, so a caller's temp table or a schema named after the caller cannot take the audit row or the wipe.

### Then revoke the user's sessions (same procedure, do not skip)

The SQL path cannot reach the application's token store. Revoke the user's refresh tokens right after, with the application's own tooling (an admin endpoint that calls `IRefreshTokenService.RevokeAllForUserAsync(userId)`), or directly:

```sql
UPDATE identity.refresh_tokens SET revoked_at = now()
WHERE user_id = '<user-id>' AND revoked_at IS NULL;
```

Check the table and column names against your deployed schema before running it.

## Limits

The restricted-session gate (`AddThemiaRestrictedSessionGate`) only guards endpoints that carry authorization metadata. An endpoint with none, or with `[AllowAnonymous]`, is not gated, and every `[AllowRestrictedSession]` endpoint is open to a restricted session, so keep that attribute to the enrolment endpoints. Check both in each app's review. A custom `IAuthorizationMiddlewareResultHandler` registered after the gate call replaces it.

Access tokens already issued stay valid until they expire (the configured access-token lifetime); only renewal is cut. Keep that lifetime short where it matters.
