# Authentication & security audit

Read-only review of the existing authentication implementation, verified against
the code in this repository. **No second auth system was introduced.** Findings
are marked VERIFIED (read in code), TESTED (reproduced at runtime) or FOLLOW-UP.

## 1. Architecture (VERIFIED)

- ASP.NET Core Identity + JWT access token + refresh token in an **HttpOnly cookie**.
- The access token lives **in memory only** (`memoryAccessToken` in
  `frontend/src/api/client.ts`). It is never written to `localStorage` or
  `sessionStorage`.
- Refresh token travels only in the `dl.refresh` cookie; the server never renders
  it into JSON, URLs or logs (`AuthEndpoints.cs` header comment + `AuthCookies.cs`).
- Cookie-authenticated mutations require an antiforgery token:
  `GET /api/v1/auth/csrf` mints the pair; `ValidateCsrfAsync` rejects missing or
  invalid tokens on refresh / OTP-login paths. The SPA sends the
  `RequestVerificationToken` header on every state-changing call.

## 2. Cookie contract (VERIFIED)

`src/DentalLab.Api/Identity/AuthCookies.cs`

| Attribute | Value | Note |
| --- | --- | --- |
| `HttpOnly` | always | unreadable from JS |
| `Secure` | always, except local dev / TestServer | production is HTTPS-only |
| `SameSite` | `Strict` | same-origin SPA; no top-level navigation depends on it |
| `Path` | `/api/v1/auth` | the credential is never sent to business endpoints |
| Lifetime | session cookie (no `Expires`) | dies with the browser session |

## 3. Failure behaviour / enumeration (VERIFIED)

`AuthService.LoginAsync` returns the **same** `AuthenticationFailed()` for:

- unknown user,
- wrong password,
- locked-out account.

So an attacker cannot distinguish "no such account" from "wrong password" from
"locked". This is why the client no longer prints a static "account will be
locked" hint (AUTH-003): the copy contradicted the server's deliberate silence.

Registration does return `409` for a duplicate e-mail/username. That is accepted
product behaviour (the user must be told why sign-up failed); it is not used by
the sign-in path.

## 4. Brute force and abuse (TESTED at runtime)

Rate-limiter policies `auth-login` and `auth-register` are active — observed in
the API's OpenTelemetry counters during this session (`auth-login` /
`auth-register` leases and acquisitions), and a repeated bad login produced a
`499`/throttled path rather than unlimited attempts.

Lockout counters come from ASP.NET Identity (`IsLockedOutAsync` is consulted
before password verification). The exact thresholds are configuration, not
client copy; see FOLLOW-UP 1.

## 5. Registration validation (FIXED)

The client used to accept spaces in the username while Identity rejected them
(`InvalidUserName`, surfaced as a generic 422). The client rule now mirrors
Identity exactly: `^[A-Za-z0-9._@+-]{3,100}$`, with an inline hint in four
languages. Verified by submitting `Dr. Aylin Rahimi` (blocked client-side) and a
valid handle (created, 201).

## 6. Response hardening (VERIFIED)

`src/DentalLab.Api/Middleware/SecurityHeadersMiddleware.cs`:

- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `X-Frame-Options: SAMEORIGIN`
- `Permissions-Policy: camera=(), microphone=(), geolocation=()`
- `Cache-Control: no-store` + `Pragma: no-cache` for API responses

CSP is **intentionally** not set: it needs a per-environment policy (Vite dev
HMR uses `eval`) and page-by-page verification. That is documented in the
middleware itself as a tracked follow-up, not silently half-enforced.

## 7. OTP / verification

- Email confirmation: `/auth/email/request-confirm` + `/auth/email/confirm`,
  single-use token, dev inbox endpoint under `/api/v1/dev/confirmation/{id}`.
  Tested end-to-end: register → confirm link → login.
- Mobile sign-in (national code + OTP) exists and is backed by real endpoints;
  it is the secondary tab, not the default. No SMS provider is required for the
  primary e-mail path.
- Password reset: request + confirm endpoints exist and are wired in the SPA.

## 8. Remaining gaps (FOLLOW-UP, not silently "done")

1. **Lockout thresholds**: exact `MaxFailedAccessAttempts` / window values were
   not located in the reviewed DI code. They should be documented next to the
   Identity registration.
2. **CSP**: needs a per-environment policy and a dev/HMR exception.
3. **HSTS**: deployment concern (TLS terminates at the reverse proxy).
4. **OAuth providers**: no Google/Apple/Facebook provider is configured in this
   environment, so **no social buttons are rendered**. Adding them requires real
   client IDs/secrets and callback URLs; no fake provider is wired.
5. **Automated auth tests**: the repository has integration tests for cookies and
   sessions (`M36CookieSessionTests`), but this pass did not add new ones for the
   UI-level flows. They should be added with the E2E suite.

## 9. What was NOT changed

- Password hashing, token signing, claim shapes, tenant isolation and
  authorization rules were **not** modified. The audit found them consistent;
  changing them without a failing test would have been risk without evidence.
- No dependency was added to the backend or frontend for auth.
