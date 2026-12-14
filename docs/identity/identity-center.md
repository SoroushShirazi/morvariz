# Identity Center (Phase 10, slice 1) — security & operations note

User-scoped account management over the existing Phase 7/8/9 primitives. No new
tables, no new auth mechanism: overview, sessions and email change are thin
slices over `RefreshToken` rows, `OtpChallenge` rows and ASP.NET Core Identity.

## What exists (verified)

- `GET /api/v1/me/overview` — user name/email/confirmed/lockout, active
  memberships with org names + role names, live refresh-token count,
  `connectedProviders: []`. All values are live DB reads; nothing is invented.
- `GET /api/v1/me/sessions` — my refresh-token rows, newest first. The response
  carries metadata only (`sessionId`, `membershipId`, `orgId`, timestamps,
  `revokedAtUtc`, `isCurrent`); token hashes never leave the server. `isCurrent`
  is derived by comparing the request's `dl.refresh` cookie hash — no cookie,
  no marker (honest, never guessed).
- `POST /api/v1/me/sessions/{id}/revoke` — revokes exactly one owned row.
  Unknown or other-user ids return 404 (no cross-user oracle).
- `POST /api/v1/me/sessions/revoke-others` — revokes every row except the one
  matching the request cookie, then bumps `TokenVersion` on all my memberships
  so already-issued 15-minute access tokens stop authorizing promptly. Audited
  as `identity.sessions.revoked-others`.
- `POST /api/v1/me/email-change/request|verify` — code to the NEW address
  (`email-change` purpose on the shared challenge primitive: salted-hash,
  single-use, 5-minute TTL, 5 attempts, 60s cooldown). The address is replaced
  only after a successful verify; taken addresses conflict (409); the verify
  revokes ALL sessions, so the caller re-authenticates with the new address.
  Audited as `identity.email-change.requested|verified` with masked addresses.
- Frontend: Identity Center panels inside the org account page (overview,
  sessions, email change, connected accounts). Loading/error/empty/success
  states; 13 new strings in fa/en/ar/de; RTL verified in-browser.

## What is intentionally absent (no fakes)

- Connected providers: `ExternalIdentity` entity exists but its migration
  (M129) is not written and no OAuth credentials exist. The API returns `[]`
  and the UI states this plainly — no demo buttons, no simulated linking.
- Login activity history: no audit-READ port exists yet; audit writes cover
  every new action, but there is no user-facing history endpoint (BLOCKED
  until a tenant-safe reader is designed).
- Account recovery beyond password reset, data export, deactivation/deletion:
  not started. Email change deliberately preserves business records (only the
  login identifier moves; memberships, cases, finance untouched).
- Old-address takeover notice: no templated-notify sender exists; the verify
  audit row is the record until one does (no fake email is sent).

## Configuration

`Otp:AllowedPurposes` must include `email-change` (default list and
`appsettings.json` updated). SMTP configuration is unchanged from the email-OTP
doc: without a provider, email-change requests fail closed (503), never fake.

## Tests

- `IdentityCenterTests` (4, WAF + isolated DB + in-memory OTP capture):
  overview shape, session revoke + cross-user 404, email-change happy
  path + wrong-code + replay, taken-address 409.
- E2E `identity-center.spec.ts` (2, real browser): overview/sessions render,
  email change end to end. `auth.spec.ts` resend-form locator scoped to the
  resend `<details>` (the login page now hosts two email inputs: resend form
  + email-code tab).
- Regression on the final tree: unit 604/604, integration slice green,
  frontend `verify` + `build` green, email-code/auth E2E green.
