# Token & Session Lifecycle — Morvariz

Authoritative description of how authentication tokens are issued, delivered,
stored, sent, validated, rotated and revoked. No secrets, tokens, or PII in
this document — only mechanism names, file paths, and test entry points.

## 1. Token types

| Token | Kind | Issuer | Lifetime | Storage of verifier |
|-------|------|--------|----------|---------------------|
| Access token | JWT, HS256, signed only (NOT encrypted) | `JwtIssuer` (`src/DentalLab.Infrastructure/Identity/Jwt.cs`) | 15 min (`Jwt:AccessMinutes`, Range 1–120) | HMAC key from config (`Jwt:SigningKey`, min 32 chars, `ValidateOnStart`) |
| Memberless token | JWT, HS256 | Same issuer | 15 min | Same key; carries ONLY `sub` + `jti` + `memberless:true` |
| Refresh token | Opaque 256-bit random (Base64) | `AuthService.IssueAsync` | 14 days | SHA-256 hash in `identity.RefreshTokens` (never the raw value) |
| Email confirm / password reset | Opaque random via ASP.NET Identity token infra | `UserAccounts` (`IUserTokenSender` delivery seam) | confirm 2 days / reset 1 hour | Hashed, single-use, expiring rows (`identity.SecurityTokens`) |
| OTP codes | 6-digit crypto-random | `OtpService` | 5 min TTL, single-use, attempt-capped, cooldown | Salted SHA-256 hash + per-challenge salt (`identity.OtpChallenges`) |

JWT claims on the access token: `sub` (user id), `jti`, `membership_id`,
`org`, optional `branch`, `perm[]`, `mv` (membership token version). No names,
emails, phone numbers, national codes, clinical data, or secrets are embedded.
The payload is signed but readable — clients must treat it as non-confidential.

## 2. Issuance

- Password login: `POST /api/v1/auth/login` → `AuthService.LoginAsync`. Selects
  the account, checks lockout/confirmation/password, then issues through the
  shared `IssueForUserAsync` tail: exactly-one-membership → full token pair;
  zero → memberless pair; many → `requiresSelection` list (no tokens).
- OTP login: `POST /api/v1/auth/otp/verify` (purpose `login`) →
  `VerifyOtpLoginAsync`: challenge verify → resolve account by VERIFIED mobile
  binding → national-code HMAC match → lockout check → SAME `IssueForUserAsync`
  tail (server-driven membership selection; a foreign `organizationId` is 403).
- Link: `POST /api/v1/auth/otp/link` (authorized) binds mobile + code hash
  after a purpose=`link` challenge. Linking keeps existing sessions (documented
  in code: it adds a factor via a fresh OTP + full session).

## 3. Validation (server side, every request)

- `JwtBearer` (`Program.cs`): `ValidateIssuer/ValidateAudience/ValidateLifetime/
  ValidateIssuerSigningKey = true`, pinned issuer/audience from config,
  symmetric key (HMAC family only — `none`/RSA confusion rejected),
  `ClockSkew` 1 minute. `RequireSignedTokens` default true.
- `MembershipScopeMiddleware` (runs after auth, before authorization): reads
  `membership_id` + `mv` claims, loads the FRESH membership row; missing,
  non-active, or version-mismatched → generic 401. Suspend/revoke = bump
  `TokenVersion` (instant invalidation). Memberless tokens pass ONLY on
  endpoints marked `[AllowMemberless]` (first-organization creation).
- Credential transport is split by design: business endpoints accept the access
  token ONLY as an `Authorization: Bearer` header (no cookie, no query string —
  verified by grep, no `Request.Cookies`/`access_token`-in-URL handling there);
  the session endpoints `POST /auth/refresh` + `POST /auth/logout` accept the
  refresh credential ONLY from the HttpOnly `dl.refresh` cookie PLUS a valid
  antiforgery header (never from a JSON body or URL).

## 4. Browser storage & transport (P1 FIXED — M36-remediation + M37)

- Access token lives ONLY in JS runtime memory (`memoryAccessToken` in
  `frontend/src/api/client.ts`); it is NEVER written to `localStorage`,
  `sessionStorage`, cookies, DOM, or URLs. Locked by
  `TokenStorageContractTests` (ArchitectureTests) + the `auth.spec.ts` logout
  probe (`document.cookie` + storage assertions).
- Refresh token lives ONLY in the HttpOnly `dl.refresh` cookie
  (`src/DentalLab.Api/Identity/AuthCookies.cs`): `HttpOnly` always,
  `Secure` in every environment except local Development (plain-HTTP
  `127.0.0.1`/TestServer), `SameSite=Strict` (same-origin SPA), `Path`
  limited to `/api/v1/auth` (never sent to business endpoints), session
  lifetime (dies with the browser session, matching the previous tab-scoped
  semantics; server-side expiry 14 days still enforced).
- Transport: `Authorization: Bearer` header on same-origin `fetch` (with
  `credentials: 'include'`) for the access token; the refresh cookie is sent
  automatically by the browser and is NEVER read from JS, put in a body, or
  placed in a URL. Login/OTP-verify responses contain the access token ONLY
  (no `refreshToken`/`refresh_token` in JSON — asserted in
  `M36CookieSessionTests.Login_Sets_HttpOnly_Cookie_And_No_Refresh_In_Body`).
- Cookie-authenticated mutations (`POST /auth/refresh`, `POST /auth/logout`)
  require ASP.NET Core antiforgery: `GET /api/v1/auth/csrf` mints the pair
  (HttpOnly antiforgery cookie + `requestToken`); the client sends the token
  in the `RequestVerificationToken` header. Missing/wrong token → 422
  (uniform validation shape, no oracle). Stale pairs (server restart rotates
  data-protection keys) are re-minted once and retried by the client.
- Refresh rotation is exactly-once with reuse detection (reuse of a consumed
  token revokes the family; `M37` adds a `RowVersion` concurrency token so two
  simultaneous refreshes cannot both win — the loser gets a uniform 401).
  Logout revokes server-side FIRST, then clears the cookie (idempotent; no
  rotation-before-revoke orphan). Silent refresh on boot restores the session
  from the cookie (no stored credential); logged-out visitors make no request.
- Residual risk: sessionStorage still holds NON-credential UI metadata
  (`dl.session` = memberships/selection/activeOrgId, re-validated server-side
  on every request and granting nothing alone). The emailed confirm link still
  carries single-use `userId`+`token` query params (burned on redeem; see R-04).

## 5. Local test acquisition (no real credentials)

1. Register via `POST /api/v1/auth/register`, confirm via the dev-inbox file
   (`FileDevInbox`, Development only) or `TestMailBox` (WAF tests).
2. Login via `POST /api/v1/auth/login` (or UI `/login`); OTP via
   `POST /api/v1/auth/otp/request|verify|link` with codes from
   `dev-inbox/otp-<digits>.txt` (`FileSmsInbox`, Development only) or the
   in-memory `TestSmsOutbox`/`CaptureSmsSender` (tests only).
3. Production has NO test sender: `DisabledSmsSender` fails closed (503
   `dependency-unavailable`); `Sms:Provider=Test` is honored only outside
   Production. A missing `Otp:NationalCodePepper` fails startup.

## 6. What is intentionally NOT done

- No SMS provider and no official identity-lookup are wired (BLOCKED_EXTERNAL).
- No recovery-via-OTP flow (`recovery` purpose is allow-listed off → 422).
- No BFF/server-side session store: evaluated and rejected as unnecessary
  operational cost — the opaque refresh hash + revocation + rotation +
  concurrency token already give server-side control with a stateless edge
  (see §7). A full BFF would add a session backend without removing any
  remaining risk (XSS can still drive the browser).
- CSP/HSTS are not enforced by the app (documented deployment concern; a
  same-origin nosniff/referrer/frame-ancestors/Permissions-Policy middleware IS
  enforced — see `SecurityHeadersMiddleware`).

## 7. Architecture decision (why cookie + memory, not BFF)

Chosen: HttpOnly refresh cookie + in-memory access token + antiforgery,
against the two candidate designs:

| Option | Verdict | Reason (real architecture, not generic) |
|--------|---------|------------------------------------------|
| A. HttpOnly refresh cookie + memory access token + CSRF (CHOSEN) | Adopted | Same-origin SPA + API (`credentials: 'include'`, no cross-site need) → `SameSite=Strict` works with zero top-level-navigation dependency; refresh rows already server-revocable (hash store + `RevokedAtUtc`), so no new session backend is needed; rotation + reuse-revoke + `RowVersion` race guard close the replay window; Path-scoping keeps the credential off business endpoints. |
| B. Backend-for-frontend session proxy | Rejected | Would require a new stateful session tier (store, sticky routing, lifecycle ops) for no additional control: revocation/rotation/expiry are already server-side; XSS with code execution can still ride the proxy; CORS is already same-origin. Revisit only if a genuine cross-site or third-party-cookie consumer appears. |

Rollback rule: rolling back to web-storage refresh tokens is NOT an accepted
remediation path (it re-opens P1). Roll forward only.
