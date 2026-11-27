# Frontend and Browser Security Review

Classification: VERIFIED | POTENTIAL (CSP/HSTS deferred) | FIXED (no-store)

- XSS: zero `dangerouslySetInnerHTML` in `frontend/src` (grep-verified); React escaping by default; user content (case notes, annotation threads, clinic notes, filenames, AI summaries — no copilot UI exists yet, `C-AI-02 NOT_SUPPORTED`) rendered as text; errors keyed by stable `code` (never raw transport text); CSV formula guard in `utils/csv.ts`. AI validator rejects `<script|iframe|object|embed|form|style>` + `javascript:` (defense before any future renderer, which must still treat AI output as untrusted + sanitize).
- CSRF: bearer-in-memory (`client.ts` memory token, `credentials:include`) + `DisableAntiforgery` on uploads is correct; cookie-only `refresh/logout` enforce `IAntiforgery.ValidateRequestAsync` → 422, minted by `GET /auth/csrf`. No state-changing GETs.
- Storage: access token memory-only; refresh in `HttpOnly;Secure!Dev;SameSite=Strict;Path=/api/v1/auth` session cookie; `sessionStorage` holds UI meta only (`dl.session/signedOut/logoutDirty`); `localStorage` holds prefs/lang/theme — locked by `TokenStorageContractTests` + `M36CookieSessionTests` + e2e. No token in URLs or logs.
- Redirects: `safeNext` rejects non-`/` and `//`; `RequireSession` encodes `next`. No open-redirect finding.
- Caching: FIXED Batch 49 — `Cache-Control: no-store, max-age=0` + `Pragma: no-cache` on all middleware-passed responses (API + errors + SPA fallback; static bundles served pre-routing, unaffected; no `ResponseCache/ETag` usage repo-wide). Tests assert on `/info`, 404, 422.
- Headers/CORS: `nosniff`, `strict-origin-when-cross-origin`, `SAMEORIGIN`, minimal `Permissions-Policy` on every API response incl. errors (tests); CORS unconfigured = fail-closed; `AllowedHosts:*` is host filter, not CORS.
- POTENTIAL (P3, deferred by design, not silently skipped): no CSP (Vite dev HMR eval; needs per-env policy + page verification), no HSTS (TLS at reverse proxy). Tracked follow-up; adding blindly risks breakage.
- INFORMATIONAL: no source maps (`vite build.sourcemap` unset → false); error pages preserve `problem+json` (fallback never swallows `/api|/health`).
