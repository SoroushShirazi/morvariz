# Attack Surface Inventory

Classification: VERIFIED | INFORMATIONAL

18 endpoint files in `src/DentalLab.Api/Endpoints/*.cs`. Baseline: `MapGroup(...).RequireAuthorization()` + per-endpoint `RequireAuthorization("perm:xxx")` + org-anchor (`ctx.OrgId != orgId → 403`) on `/orgs/{orgId}` routes or `ctx null → 401` + service blind-404 on `/{id}` routes. Pagination near-universal `pageSize>200→50`.

## Public (anonymous) — VERIFIED

- Auth: `POST /auth/register|login|refresh(cookie+CSRF)|logout(cookie+CSRF)|password-reset/request(always 200)|password-reset/confirm|email/request-confirm|email/confirm|otp/request(503 no provider)|otp/verify`, `GET /auth/csrf`, `POST /otp/link` (authenticated sub-claim), `POST /invitations/accept` (token body, rate-limited). Login/Register rate-limited 120/min/IP.
- Probes: `GET /api/v1/info` (service/version/environment/framework/utcNow — INFORMATIONAL version disclosure, ops-needed), `/health/live|ready` (no auth, probe-only), dev-only `GET /dev/confirmation/{userId}` (dev env + flag, else 404).
- No public registration beyond self-register+confirm; no webhooks/external callbacks exist (UNSUPPORTED — zero routes).

## Authenticated

Org admin/membership (`perm:users.*|roles.*|branches.manage|audit.read|audit.export`), cases/tasks/tickets/quality (`cases.*|tasks.*|support.*|quality.*|orders.approve`), portal (no orgId in path; server-side `PortalClinicId`, `portal.read|portal.orders.create`; note-post under `portal.read` — by design clinic thread, see §4 POTENTIAL), files (`assets.*`; upload `assets.upload`, download `assets.download`), studio (`design.*`), shipments (`shipping.*`), procurement (`procurement.*`), inventory (`inventory.*`), imports (`catalog.manage` upload+execute), finance (`finance.*`; PDF server-rendered, `SanitizeFileName`), exceptions (no extra perm; service filters by caller), ops health (`audit.read`), AI read-only (`ai.read|ai.execute`, never mutates).

## Internal execution

`JobRunner` (poll 5s/batch 50, optimistic claim, `Count==1` handler, exp backoff, dead-letter; at-least-once, handlers must be idempotent — zero `IJobHandler` impls in tree), `OutboxRelay` (same-UoW enqueue, multi-handler, unknown→dead-letter), `AuditLogHandler` (insert-only, EventId dedupe), no schedulers, no notification workers (notifications don't exist), no external workers.

For each surface: entry point + authN/Z + tenant scope + inputs + sensitive data + controls + test evidence are detailed in §§3–13; limitations and gaps feed `security-findings-register.md`.
