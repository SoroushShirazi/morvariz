# Email OTP login (M37) — security & operations note

Passwordless sign-in with a 6-digit code delivered to the user's *registered*
email address. Existing accounts only — email OTP never creates users
(registration stays explicit via `/auth/register` + confirmation).

## Security model

- **Challenge storage**: SHA-256(salt + code) with per-challenge 128-bit salt.
  Raw codes exist only in transit (API → sender) and in the recipient inbox.
  The DB row contains `CodeHash` + `CodeSalt` only (verified by M37 tests:
  hash is 64 hex chars, never equals the code).
- **Single-use**: `ConsumedAtUtc` + `RowVersion` optimistic concurrency. Two
  simultaneous verifies: exactly one wins; the loser fails closed with the
  same uniform message (no oracle).
- **Time-boxed**: `TtlMinutes` (default 5). Expired challenges fail closed.
- **Attempt-capped**: `MaxAttempts` (default 5), then locked until expiry.
- **Cooldown**: `ResendCooldownSeconds` (default 60) per (email, purpose).
- **Purpose-bound**: `email-login` challenges never verify as `login`/`link`/`recovery`.
- **Uniform failure**: every verification failure (unknown address, wrong code,
  expired, consumed, capped) returns the same `authentication-failed` shape.
  Request always returns 200 for well-formed input (anti-enumeration), even
  when no account holds the address.
- **Lockout honored**: `IsLockedOutAsync` is checked after a valid code; a
  locked account cannot ride an OTP past Identity lockout.
- **Confirmed-email convergence**: a successful OTP marks `EmailConfirmed`
  (idempotent) since the code itself is proof of ownership.
- **Transport**: codes travel API → SMTP only; never logged (masked
  `j***@domain` in logs/audit), never in URLs, never in localStorage,
  never in API responses. Audit uses `auth.email-otp.request/login`
  actions with masked identifiers.

## Configuration (`Smtp` section + `Otp:AllowedPurposes`)

| Key | Purpose | Production value |
|---|---|---|
| `Smtp:Provider` | `Smtp` = real delivery · `File` = dev file inbox · unset/other = **disabled (fail-closed 503)** | `Smtp` |
| `Smtp:Host` / `Smtp:Port` | SMTP relay (default port 587) | org relay |
| `Smtp:User` / `Smtp:Password` | relay credentials — **secret store / env only, never committed** | secret |
| `Smtp:From` / `Smtp:DisplayName` | envelope sender identity (must align with SPF/DKIM domain) | verified sender |
| `Smtp:EnableSsl` | STARTTLS (default true) | true |
| `Smtp:TimeoutMilliseconds` | per-send timeout (default 15000) | 15000 |
| `Otp:AllowedPurposes` | must include `email-login` | as deployed |

Without `Smtp:Provider=Smtp`, `/auth/email-otp/request` returns
`503 dependency-unavailable` (`email` detail) — it never pretends to send.

## Deliverability operations (when wiring a real provider)

- SPF, DKIM and DMARC must cover the `From` domain before enabling prod traffic.
- Start with the resend cooldown + attempt caps at defaults; raise only with
  abuse monitoring on `auth.email-otp.login failure` audit volume.
- Keep the file sender (`File`) for dev/E2E only; it writes raw codes to a
  gitignored local dir (`dev-inbox/emailotp-*.txt`).
- Templates are bilingual plain-text + responsive HTML, inline styles only,
  no external resources, no JavaScript.

## Explicitly out of scope here

- Social providers (Google/Facebook/Apple): no OAuth credentials exist in
  any environment. Integration code must land behind per-provider config
  flags with UI hidden until configured; no fake buttons.
- Email change / account recovery workflows: designed against the same
  challenge primitive when approved (see identity lifecycle doc).
