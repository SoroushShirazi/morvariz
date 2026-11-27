# API Contracts — Conventions (verified) + Patient Additions (planned)

## Verified conventions (follow exactly for new endpoints)

- Versioned group `/api/v1/...`; org-scoped groups `MapGroup("/api/v1/orgs")` with
  `RequireAuthorization()`; per-endpoint `RequireAuthorization("perm:...")`.
- `MembershipContext? Ctx(http)` null-check pattern: unauthenticated/foreign org
  → generic 401/403 via `ProblemFactory` (no oracle differences).
- Blind 404s for foreign IDs (never confirm/deny existence across tenants).
- `POST` returns `201 Created` with `{ id }`-shaped body + Location; validation via
  `ValidationFilter<T>` (422 problem+json, translated client-side, never raw).
- Antiforgery on cookie-authenticated mutations (refresh/logout); CSRF pair from
  `GET /auth/csrf`; refresh token HttpOnly (`dl.refresh`), never in JSON/URLs.
- Rate limits: `auth-register`, `auth-login` (120/min); setup helpers retry 429 with
  capped waits and never mask non-429 failures.
- File upload/download via dedicated endpoints with content validation; dev inbox
  (`dev-inbox/`) stands in for email in Development only.

## Patient API surface (NEW — naming follows the portal precedent)

All under `/api/v1/patient`, `RequireAuthorization()` + patient scope (not `perm:*`
unless the caller is staff acting for the patient):

- `POST /patient/register`, `POST /patient/email/confirm` (reuse token sender infra)
- `GET|PATCH /patient/profile`, `POST /patient/connections` (request), `GET /patient/connections`
- `GET /patient/cases`, `GET /patient/cases/{id}` (visibility-flagged subset only)
- `GET /patient/timeline`, `GET /patient/documents`, `GET /patient/documents/{id}/content` (grant-checked, expiring)
- `GET /patient/appointments`, `POST /patient/appointments/requests`, `POST /patient/appointments/{id}/cancel`
- `GET|POST /patient/messages/threads`, `POST /patient/messages/threads/{id}/messages`
- `GET /patient/invoices`, `GET /patient/payments`, `POST /patient/payments/intents` (provider-validated only)
- `GET /patient/tracking` (authorized lab-stage subset, server-filtered)
- `POST /patient/consents`, `GET /patient/consents`, `POST /patient/consents/{id}/withdraw`
- `POST /patient/ai/ask` (scoped RAG, audited, deterministic fallback)
- `GET /patient/notifications`, `PATCH /patient/notifications/{id}/read`

Rules: no EF entities cross the wire; paginate lists; every collection supports the
same `page/pageSize` contract; mutating calls are idempotent where retried.
