# Batch 72 Baseline & Plan (reads `bacb410`, detached, 106 entries)

Batch71 verified intact (Overview + members/roles/invitation/audit improvements, suspended-org
gates, duplicate-invite guard, 13 docs). Ports: `:5173` foreign, `:5190`/`:5199` free.
No commits/push/clean; narrow patches; Dev read-only; Test via isolated harness.

## Track decisions (reuse-first; no second engines)
- **T1 Global Search**: palette exists (cases/clinics/items + keyboard nav). ADD tickets
  (`q`), invoices (`number`), assets (existing `q`) groups. Members deferred (no roster search
  contract — added server-side member search instead, see T7). Tasks deferred (no q contract;
  queue filters remain the path; documented).
- **T2 Clinic 360°**: `ClinicDetail.tsx` exists (details/dentists/overrides/intelligence/
  onboarding/statement). ADD: case distribution + recent cases + related tickets + related
  invoices (all existing clinic-scoped searches), all perm-gated.
- **T3 Exceptions**: `ExceptionService` already covers 13 groups (verified source); frontend
  coverage is thin. ADD a dedicated Exceptions page with all groups + drill-downs + nav entry.
- **T4 Reporting**: Reports.tsx exists (needs-attention/statements/stock). ADD 2 bounded
  org-wide summaries (production by status, tickets by status) reusing existing searches.
- **T5 Bulk**: `POST /tasks/bulk` + full Queue bulk UI already exist (assign/start/block/
  unblock/complete/cancel + per-item results). ADD eligibility preview (client-side from the
  loaded page) + extend bulk-assign reach? Keep server untouched; document.
- **T6 Saved views**: server-persisted task views + Queue UI exist (no rename — acceptable).
  ADD device-local saved filter sets for Cases + Desk + Finance (prefs.ts, documented local-only).
- **T7 Backend queries**: members search (new `SearchAsync` w/ join), audit actor/resourceKind/
  resourceId filters, ticket title `q`, invoice number `q`. No schema changes; indexes only if
  evidenced (deferred — small-org bounded sets).
- **T8 Audit V2**: server filters above + UI actor (roster-resolved id) + resourceKind/Id
  inputs + case deep links (Batch71) + export honors the same filters.
- **T9 Data quality**: read-only checks reusing existing endpoints/stores: expired pending
  invitations; tasks assigned to non-active members (bounded); QC fail without rework
  (bounded via ListRecentFails + rework search); duplicate pending invitations by email;
  dead-letter count visibility (Ops health contract — display only, no new endpoint unless one exists).
- **T10**: mocked interaction specs for all new UI; a11y labels on new controls; no new deps.

## Explicitly out of scope (blocked with reason)
No second search index/provider; no task full-text (no contract); no member server paging
(list endpoint keeps legacy full shape — added `q`/status filters instead); no retention/
digest/push/external channels (prior batches' boundaries stand); no ML scoring anywhere.
