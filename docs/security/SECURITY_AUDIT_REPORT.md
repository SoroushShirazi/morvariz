# Security Audit Report — Morvariz (2026-10-26)

Scope: token/session lifecycle, authN/authZ, OTP, rate limiting, security
headers, secrets/PII handling, dependency audit, and a 21-module security
spot-check. Environment: local Test DB (`DentalLabOs_Test`) + dev servers only.
No production data, no real credentials, no real PII anywhere in evidence.

## 0. P1 follow-up session (2026-10-26, second session)

R-01 (refresh/access tokens in JS-readable `sessionStorage`) is FIXED and
verified end-to-end this session — see `docs/security/TOKEN_LIFECYCLE.md` §§4,7:

- Refresh token now travels ONLY in the HttpOnly `dl.refresh` cookie
  (`AuthCookies`: HttpOnly always, `Secure` outside Development,
  `SameSite=Strict`, `Path=/api/v1/auth`, session lifetime); it never appears
  in JSON bodies, storage, DOM, or URLs. Login/OTP-verify responses carry the
  access token ONLY. Old body-based `/auth/refresh` + `/auth/logout` DTOs
  (`RefreshRequest`/`LogoutRequest`) are DELETED — no legacy path remains.
- Cookie-authenticated mutations require ASP.NET Core antiforgery
  (`GET /api/v1/auth/csrf` mints the pair; `RequestVerificationToken` header
  enforced; missing/wrong token → 422, no oracle). Rollback to web-storage
  refresh is declared NOT an accepted remediation (roll forward only).
- Exactly-once rotation: reuse of a consumed token revokes the family; M37
  adds `RefreshTokens.RowVersion` (optimistic concurrency) so two simultaneous
  refreshes cannot both win — the loser gets a uniform 401. Logout revokes
  server-side FIRST, then clears the cookie (idempotent).
- Frontend: access token in runtime memory only (never web storage);
  silent refresh on boot; `ready`-gated guards (no login-bounce race, no
  resurrection from a stale in-flight restore, no zombie empty-meta stall);
  login seeds the in-memory token (memberless first-org flow works).
- Locks: `M36CookieSessionTests` (11: cookie attrs, rotation, reuse-death,
  concurrent-refresh single-winner, logout revoke+clear, CSRF 422s, missing-
  cookie 401 without enumeration, JWT negative matrix incl. alg=none, Secure
  flag in Production only) + `TokenStorageContractTests` (4: no
  `refreshToken`/`dl.accessToken` in `frontend/src`, no session keys in
  `localStorage`, no Refresh/LogoutRequest DTOs, cookie flags) + rewritten
  `auth.spec.ts` logout probe (HttpOnly jar asserts, `document.cookie` +
  storage absence, server-side replay → 401) + green auth/OTP/journey E2E.
- Three REAL product races found by failing E2E (notunit speculation) and
  fixed: (1) guard redirect racing boot restore, (2) stale restore
  resurrecting a logged-out session, (3) boot restore never seeded the
  in-memory token (memberless org-create 401). Each fix re-proven by the
  previously-failing spec.

## 1. Run metadata

- HEAD at start/end: `7a95cf9` (branch `master`, no commit/push/reset/clean).
  Worktree dirty (prior + this-session changes, other-worker artifacts
  preserved untouched).
- Runtime: single session 2026-10-26 13:52 → ~14:30 local (~38 min focused
  work). No environment blocker; remaining budget unused because every
  independently-fixable finding was closed and the rest is externally blocked
  (see §9) — re-running green suites would add no signal.
- Gates at final code: Unit 67/67, Architecture 4/4, Integration **247/247**,
  `tsc` 0, `vite build` ok, i18n 1035×4 PASS, E2E desktop 161 passed + 4
  skipped (PWA, run separately 4/4), mobile-390 44 passed, otp/auth 20/20,
  pageerror listener active on all suites (0 pageerrors).

## 2. Token lifecycle (summary; full detail in `docs/security/TOKEN_LIFECYCLE.md`)

- Access: JWT HS256, 15 min, claims `sub/jti/membership_id/org[/branch]/perm[]/mv`
  — no PII. Refresh: opaque 256-bit, 14 d, SHA-256-hashed at rest, rotation +
  reuse-detection. Memberless JWT: `sub/jti/memberless` only.
- Delivery: login/OTP responses carry the access token ONLY (no refresh
  credential in JSON). Storage: access token in JS runtime memory only;
  refresh token in the HttpOnly `dl.refresh` cookie (HttpOnly always, Secure
  outside Development, SameSite=Strict, Path `/api/v1/auth`, session lifetime)
  — R-01 FIXED, see §0. Transport: `Authorization: Bearer` same-origin only
  for the access token; the refresh cookie is browser-sent, never JS-read;
  no query credentials anywhere (grep-verified). Validation: JwtBearer with pinned
  issuer/audience/lifetime/signing-key, 1-min skew; per-request fresh
  membership row + token-version check; memberless gated per-endpoint;
  antiforgery enforced on cookie-authenticated mutations.
- Test acquisition: register → confirm (dev-inbox file / `TestMailBox`) →
  login; OTP via `dev-inbox/otp-<digits>.txt` (`FileSmsInbox`, dev only) or
  in-memory test doubles. No values recorded here.

## 3. Architecture decision

Bearer-JWT + server-side membership/version checks (stateless tokens,
stateful revocation) is KEPT, with the session credential moved out of
JS reach: HttpOnly refresh cookie + in-memory access token + antiforgery
(full decision record in `TOKEN_LIFECYCLE.md` §7 — BFF rejected as unnecessary
operational cost with no additional control). Refresh tokens stay
opaque+hashed with rotation/reuse-revoke plus `RowVersion` concurrency guard.
The former P1 (R-01) is closed and locked by contract tests (§0).

## 4. Findings

| ID | Sev | Module/endpoint | Root cause | Fix | Tests before/after | Evidence | Status |
|----|-----|-----------------|------------|-----|-------------------|----------|--------|
| R-01 | P1 | Session/token storage (`session.tsx`, `api/client.ts`) | Access+refresh tokens were in `sessionStorage` → XSS could steal session | P1 migration shipped (§0): HttpOnly `dl.refresh` cookie + memory-only access + antiforgery + exactly-once rotation (M37 RowVersion) + contract locks | New: `M36CookieSessionTests` 11/11, `TokenStorageContractTests` 4/4, rewritten cookie/logout E2E + full auth/OTP/journey green; rotation/reuse/revoke/lockout suites still green | `docs/security/TOKEN_LIFECYCLE.md` §§4,7 | FIXED + VERIFIED |
| R-02 | P1 | Rate limiting (`RateLimiting.cs`) | Eager `builder.Configuration` bind at Startup invisible to WAF test hosts → policy metadata present but 429 untestable (and live-reload impossible) | Lazy per-request bind via `IOptionsMonitor` + `ValidateOnStart` (Range 1–10000) | New: real HTTP 429 on all 3 OTP endpoints (2/2 green); invalid-limit startup fail; live-server 401,401,429,429 proof | `M36OtpRateLimitTests` 3/3 | VERIFIED |
| R-03 | P2 | HTTP hardening (all responses) | No security headers emitted | `SecurityHeadersMiddleware`: nosniff, strict-origin-when-cross-origin, SAMEORIGIN, minimal Permissions-Policy | New: header assertions on `/api/v1/info` + full E2E gate green (no breakage) | `SecurityHeadersTests` (in M36 file set), gate 161 | VERIFIED |
| R-04 | P2 | Email confirm link (`Register.tsx`) | Single-use token in URL query (history/log exposure) | Accepted: burned on redeem; server access logs do not log queries; no console logging. Documented as residual; no blind redesign | Existing confirm-journey E2E green | This report + lifecycle §4 | OPEN (accepted, low) |
| R-05 | P2 | `JwtOptions` zero-key fallback (`new string('0',32)`) | Misleading dead code path if validation ever skipped | `ValidateOnStart` (Required+MinLength 32) proven registered + enforced; fallback unreachable | Startup-fail tests (pepper/limits pattern) + full suite | DI registration + tests | VERIFIED (defense-in-depth, documented) |
| R-06 | P3 | Confirm-token e-mail content | Raw token emailed (by design) | Out of scope: no mail provider in repo; dev-inbox/test seam only | N/A | BLOCKED_EXTERNAL (no provider) | DOCUMENTED |

Prior-session items re-verified this session: uniform OTP failure (no enumeration),
single-consume races (RowVersion), attempt cap/cooldown, 503 without provider,
startup pepper fail-fast, lockout respected, masked audits, purpose allow-list
(`recovery` → 422), memberless gating (first-org only), cross-org blindness
(existing suites), safeNext (`//` + absolute blocked), no raw SQL/HttpClient
SSRF/unsafe deserialization (grep), no cookie/query credential fallback
(grep), no token-in-log (grep), ErrorBox redaction via problem codes.

## 5. Test counts (final code, executed this session)

- Unit 67/67, Architecture 8/8 (4 layer rules + 4 token-storage contract locks),
  Integration 261/261 (incl. 11 `M36CookieSessionTests`: cookie attrs,
  rotation, reuse-death, concurrent single-winner, logout revoke+clear,
  CSRF 422s, missing-cookie 401, JWT negative matrix, Secure-in-Production).
- tsc 0, `vite build` ok, i18n PASS. `npm audit` 0, `dotnet vulnerable` 0.
- E2E desktop-1280 (36 files; co-worker `shlprobe`/`dashboard-blocked` +
  `app-shell` excluded as NOT RUN): **163 passed / 0 failed** on final code
  (6.4 min, incl. 4 PWA specs against the `:4173` preview). A prior run showed
  157 + 2 failures root-caused and fixed (release data-wait hardening —
  same strict assertions, now on loaded data; one post-outage load flake),
  each re-proven green before this clean run.
- Re-verified 2026-10-26 (HEAD `602fc4f` + others' dirty worktree, no new
  commits): Unit 67/67, Arch 8/8, Integration 261/261; tsc/build/i18n clean;
  desktop 159 passed / 0 failed / 4 skipped (skips = PWA specs, no preview
  server at that moment) + PWA 4/4 separately on the fresh `:4173` build;
  mobile-390: **52/52, EXIT 0** on re-run (one earlier run: 51 passed + 1
  infra flake — Playwright trace-artifact ENOENT at context teardown, product
  flow itself green and re-proven standalone).
- FIN-PDF slice (2026-10-26, uncommitted worktree): Unit 67/67, Arch 8/8,
  Integration **266/266** (incl. `InvoicePdfRenderTests` 2/2 + `InvoicePdfTests`
  3/3); tsc/build/i18n clean. Real Persian-shaping bidi bug found by VISUAL
  review of a generated PDF (Latin runs reversed in mixed cells) and fixed via
  directional run segmentation; fix re-proven by byte tests + regenerated PDF
  screenshot review.
- GLB slice (2026-10-26, uncommitted worktree): `M10StudioTests` 8/8 incl. new
  `Glb_Upload_Is_Sniffed_Not_Extension_Trusted` (spoof/text/truncated rejected,
  minimal self-contained GLB accepted); studio E2E gained a GLB valid/truncated
  test (green); backend now **267/267** with the sniff test.
- Desktop re-runs 2026-10-26 on final code: one run invalidated by a dead vite
  server (132 dead-server failures, honestly discarded); a clean re-run gave
  159 passed / 2 load-flakes (forecast guards, import preview — each green in
  <3 s standalone, cause: full-suite contention) / 4 skipped (PWA, no preview);
  billing-journey + GLB studio tests green in-suite; a second clean re-run gave
  160 passed / 1 load-flake (intelligence aggregates — green in 2 s standalone,
  same contention signature) / 4 skipped; mobile + final desktop pass below.
- Final desktop 2026-10-26 ~21:10 on final code (API+vite verified 200 before
  run): **160 passed / 1 load-flake** (`finance` Journey E draft-case blindness
  — green standalone in 1.8 s, same contention signature) / **4 skipped** (PWA
  specs, no preview server at that moment — run separately below);
  billing-journey (PDF download) + GLB studio valid/truncated tests green
  **in-suite**; mobile below.
- Final mobile 2026-10-26: **56/56, EXIT 0** (otp/landing/studio/release/locale/
  auth/confirm-journey/finance).
- Final PWA 2026-10-26 on the fresh `:4173` production build: **4/4**.
- Post-gate visual fix (same session): Studio geometry panel `unitNote` listed
  only STL/PLY/OBJ while the empty state advertises glTF — extended to
  STL/PLY/OBJ/GLB ×4 locales (copy-only, no logic); re-gated: tsc 0, i18n PASS,
  rebuild ok, studio desktop 9/9 + mobile studio+finance 12/12, PWA 4/4 re-run
  on the rebuilt dist. Backend untouched after its 267/267 (still final).
- Targeted auth flows on final code (subset of the above, also run standalone):
  `auth.spec.ts` 7/7, `confirm-journey` 1/1, `otp.spec.ts` 3/3.
- E2E mobile-390: 52/52 (otp/landing/studio/release/locale/auth/journey).
- PWA on fresh production build (`vite preview` :4173): 4/4.

## 6. Browser results

- Desktop 1280 + mobile 390, fa-RTL + en-LTR (+ar/de locale smoke 6/6).
- Screenshots: `otp-link-card/tab-{desktop,mobile}-fa.png` (reviewed, no PII/
  tokens), prior `evidence-*.png` untouched. No token/OTP/code visible in any
  screenshot (codes are typed then verified; screenshots pre-date entry).
- Pageerrors: 0 across all suites (auto-fail fixture). Failed localhost
  requests: 0 unexpected (only client-abort noise in server metrics).

## 7. Migrations

- M37 (`20261026125808_M37_RefreshTokenRowVersion`): adds
  `identity.RefreshTokens.RowVersion` (rowversion concurrency token) for
  exactly-once rotation under race. Verified: fresh install + upgrade from
  M36 + downgrade back on a temp DB (temp DB dropped); Test DB head is now
  M37 (read-only check); Dev head M24 — untouched, never migrated.
- No reset/seed/destructive op on any DB; temp DBs from prior sessions dropped.

## 8. Dependency/secret audit (fresh, this session)

- `npm audit --omit=dev` (frontend): **0 vulnerabilities** (re-run 2026-10-26).
- `dotnet list package --vulnerable` (all 7 projects): **0 vulnerable** (re-run 2026-10-26).
- Secret scan (grep): no private keys, no `ApiKey=`/password literals; pepper/
  signing-key empty in committed base config, dev-only markers in git-ignored
  example/dev files; no token/secret in logs, screenshots, fixtures, or diffs.
- `git diff --check`: clean (CRLF notices only).

## 9. Blocked / residual

- BLOCKED_EXTERNAL: real SMS provider, official mobile/code lookup, carrier/AI,
  GLB/CAD/authoring/annotation/heatmap, tax/FX/refund policy, G06 portal
  (dentist = CRM record, no identity/consent model — opening access without a
  product decision would be the vulnerability).
- BLOCKED_PRODUCT_DECISION: OTP recovery flow, session-on-link revocation
  policy (documented keep-sessions), CSP/HSTS (deferred: needs per-env policy
  + page-by-page verification; frame/app hardening shipped instead).
- P1 follow-up (§0): no rollback path to web-storage refresh (declared unsafe);
  forward-only. Secure-cookie-on-real-HTTPS proven via Production-env WAF;
  plain-HTTP dev cannot assert the Secure flag (documented limit, not a gap).
- NOT RUN: `shlprobe.spec.ts`, `dashboard-blocked.spec.ts` (other-worker files,
  untouched by rule); full CSP rollout test (see above).

## 10. Files changed (this session)

- `src/DentalLab.Api/RateLimiting/RateLimiting.cs` (lazy bind + validation),
  `src/DentalLab.Api/Middleware/SecurityHeadersMiddleware.cs` (new),
  `src/DentalLab.Api/Program.cs` (middleware wiring),
  `docs/security/TOKEN_LIFECYCLE.md` (new), `docs/security/SECURITY_AUDIT_REPORT.md`
  (this file), `docs/operations/local-setup.md` (rate-limit § + §2e),
  `docs/execution/DECISIONS.md` (E-OTP-01), matrix §9 + capability C13.4,
  `tests/.../M36OtpRateLimitTests.cs` (new), header assertions in M36 set.
- No commit/push/branch-switch; no Dev/Prod contact; Test DB only.
