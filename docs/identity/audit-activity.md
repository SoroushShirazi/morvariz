# Audit Center activity history + event detail (Phase 11, slice 1)

## Reused (verified, not rebuilt)

- Append-only `AuditEvents` sink, unique by `EventId` (exactly-once relay
  effect; duplicate delivery is success, not an error).
- Outbox writer in the same unit of work as the business mutation; relay
  consumer `OutboxRelay.DispatchDueBatchAsync` with per-batch processing.
- Write-time redaction: values containing `password`/`token`/`secret`/`key=`
  become `[redacted]`; detail capped at 2000 chars.
- Tenant-scoped `EfAuditReader` (`IgnoreQueryFilters` + `TenantId == orgId`),
  CSV export with formula-injection guard and 2000-row truncation headers.
- Audit Center UI (`/org/:orgId/audit`, `perm:audit.read`): filters, table +
  timeline views, server-side pagination, CSV + full-history export.
- Serilog + OpenTelemetry + 4 health checks (`self`, `sql`, `filestore`,
  `outbox-lag`) with live/ready endpoints.

## New

- `GET /api/v1/me/activity?page=&pageSize=` — my own security history across
  tenants. The actor is always the token subject; no actor parameter exists,
  so cross-user readout is structurally impossible. Page size clamped to
  1..100 (default 25). No schema change (`IAuditReader.QueryByActorAsync`
  over existing rows).
- Identity Center "Security activity" section (latest 10): action, localized
  outcome pill, localized timestamp, masked detail suffix. Loading/error/empty
  states; no fake entries.
- Audit Center row detail: `detail`/`reason`/`correlationId` were returned
  by the API but dropped by the row type. Now an inline native `<details>`
  expander on table rows and mobile cards (keyboard-accessible, no layout
  shift when closed).

## Tests

- `ActivityHistoryTests` (2, WAF + isolated DB, relay drained explicitly):
  only-own-events (A sees no B rows and vice versa), anonymous 401,
  `pageSize=500` clamps to 25.
- E2E `identity-center.spec.ts`: relay-polled `auth.login` rows render in
  Security activity. E2E `workspace.spec.ts` audit export: detail expander
  opens, correlation ID visible, both CSV downloads intact.
- Regression: unit 604/604; integration audit slice green; frontend `verify`
  (4901 keys x 4 locales) + `build` green.

## Explicitly out of scope

- Hash-chained tamper evidence: no key-management story exists; append-only
  + no update/delete path + restricted export is the current integrity story.
- Structured before/after diffs: `detail`/`reason` are free text; no
  per-field change capture is claimed.
- User-facing health center: health endpoints are a plain-text ops surface;
  no authenticated panel was added.
- Pre-org `TenantId=Empty` rows stay invisible to org reads (documented M21
  gap); they DO appear in `/me/activity` (actor match, tenant-agnostic).
- No regulatory certification is claimed.
