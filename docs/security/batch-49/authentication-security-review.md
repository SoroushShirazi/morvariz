# Authentication and Session Security Review

Classification: VERIFIED | INFORMATIONAL

- Passwords: ASP.NET Identity PBKDF2 (`UserManager`), `RequiredLength 10 + digit/lower/upper`, `Lockout 5 fails/10 min`, `RequireConfirmedEmail`, `RequireUniqueEmail` (`DependencyInjection.cs:103-114`); API mirror validators. VERIFIED — no weak-default finding; policy changes need approval (none proposed).
- OTP: 6-digit CSPRNG per-digit, 16B salt, SHA256(salt:code) stored, constant-time compare, TTL 5m, max 5 attempts, 60s resend cooldown, purposes `[login,link]` (recovery allowlisted-off), pepper `MinLength(16)` env-only `ValidateOnStart`; verify uniform `Validation("Code is invalid or expired")` for all causes; `RowVersion` race fails closed. Delivery fail-closed (`DisabledSmsSender` → 503 unless Test/dev). VERIFIED.
- Account recovery: reset always-200 request + generic confirm error (no enumeration); single-use token rotation; confirm revokes all refresh (`AuthService:316-341`). VERIFIED.
- Tokens: JWT HS256, `Issuer=dentallab/Audience=dentallab-api`, key `MinLength(32)` config-only fail-fast, access 15m, `ClockSkew 1m`, full issuer/audience/lifetime/key validation (`Program.cs:77-92`). Refresh 14d server-side: 32B random, SHA256 stored, single-use rotation, reuse → revoke family + `audit auth.refresh-reuse` → 401; logout idempotent single revoke. Memberless 15m token (`sub+jti+memberless:true` only) usable solely on `POST /orgs/` via `[AllowMemberless]`. VERIFIED.
- Cookies: `dl.refresh`, `HttpOnly`, `SameSite=Strict`, `Path=/api/v1/auth`, `Secure=!IsDevelopment`, session cookie; no `Refresh|LogoutRequest` JSON DTOs (contract tests); antiforgery `ValidateRequestAsync` → 422 on cookie endpoints. VERIFIED.
- Invalidation: `Status/TokenVersion` fresh-row check → generic 401; suspend/remove/role/branch changes bump `TokenVersion`; refresh rotation races fail closed. Tests: `M04ApiTests Suspended_Member_Token_Rejected_Over_Wire`, `M36*` suites, Batch 48 removal/bump tests. VERIFIED.
- INFORMATIONAL: rate limits generous (120/min/IP auth-only); `AllowedHosts:*` is Kestrel host filter, not auth boundary; no MFA/SSO (no requirement evidenced — decision-gated).
