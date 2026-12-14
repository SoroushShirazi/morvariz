# Security Matrix — Controls (verified) + Patient Additions

## Verified controls (2026-11-15, code-read; some live-tested)

| Control | State | Evidence |
|---|---|---|
| JWT bearer (15 min) + HttpOnly refresh + rotation + reuse-revoke | EXISTS | AuthService.RefreshWithReuseDetectionAsync; live login/refresh/logout flows |
| Antiforgery on cookie mutations + CSRF pair endpoint | EXISTS | Program.cs:74-77; AuthEndpoints ValidateCsrf |
| Rate limiting auth endpoints | EXISTS | RateLimiting.cs; e2e 429-retry helpers |
| Lockout 5 attempts / 10 min; no lockout burn on unconfirmed accounts | EXISTS | DependencyInjection.cs:118; AuthService.cs:73-85 |
| Anti-enumeration (register/login/reset/OTP uniform responses) | EXISTS | AuthService + Validate* paths; e2e asserts generic errors |
| Permission policies `perm:*` + per-request scope re-check (incl. portal) | EXISTS | PermissionPolicyProvider; MembershipScopeMiddleware re-reads store |
| Memberless gate (first-org only via AllowMemberless) | EXISTS | Live-tested: works on installed build; blocked everywhere else |
| Audit log (auth, cases, copilot, org changes) with correlation IDs | EXISTS | Observed live in DB + metrics |
| No CORS policy (same-origin only) | EXISTS (by absence) | No AddCors/UseCors anywhere; correct for installed single-host |
| File upload validation + no public storage URLs | EXISTS | Asset endpoints; dev-inbox is dev-only |

## Patient-specific additions (NOT implemented)

| Control | Requirement | Gate |
|---|---|---|
| Patient scope re-check per request (mirror portal pattern) | `PatientScope` store row, never trust claims | P2 gate before any patient endpoint ships |
| Cross-patient/cross-clinic negative tests | each patient endpoint × foreign ids → 403/404 blind | same gate as above |
| Document grant expiry + revocation enforcement | shares checked on EVERY content request, not just listing | endpoint + e2e |
| Delegation boundaries (guardian ≠ full access; adolescent privacy) | scoped grants + audit; explicit deny tests | before Family ships |
| AI context isolation tests (no cross-patient leakage, prompt-injection corpus) | per the AI quality list | before patient AI ships |
| Payment callback validation + idempotency (no trust in frontend success) | signed provider callbacks, dedupe keys | before any real-money flow |
| No secrets in logs/responses (sweeps) | automated grep in CI + review checklist | ongoing |

## Explicit non-claims

No TOTP (decision pending); no social login (no credentials — stays unadvertised);
no real email/SMS provider (sandbox/file only); no legal-compliance badge of any
kind without documented expert review.
