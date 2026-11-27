# Morvariz — Product Maturity Roadmap (Phase 41+)

Status ledger for real-world gaps found by hands-on role walkthroughs
(owner/manager/technician/QC/dentist). Only items verified against the actual
domain and API are listed. Last updated 2026-10-31, HEAD `462e091`
(typography + portal-orders slices committed, unpushed).

## P0 — Security, data integrity, operational correctness

None open. Verified this window:
- Portal ceiling is `portal.read` + `portal.orders.create` (Phase 45,
  `462e091`): DentistPortalScope + `portal_clinic` claim + per-request
  re-check; orders are own-clinic only, other-clinic cases are blind 404s.
  A `portal.read`-only member gets 403 on order endpoints.
- Tenant isolation, file authorization, internal-note privacy: covered by
  portal.spec / files.spec / task-comments E2E (all green).
- Backend: Unit 68 + Architecture 8 + Integration 338 (incl. the new
  pending-inspections test and the portal order lifecycle test) — 0 failures.

## P1 — Major workflow incompleteness

### P1-1 QC "awaiting inspection" queue — IMPLEMENTED 2026-10-31
- Problem: QC staff could see failures after the fact (fail rate, defects,
  recent failures) but had no queue of accepted cases with zero inspections.
- Implemented: `GET /orgs/{orgId}/quality/pending-inspections` (quality.read;
  accepted-only, inspected-set excluded, due-sorted 200-window, paged),
  `IQualityInspectionStore.ListInspectedCaseIdsAsync` (read-only DISTINCT
  query — no migration, no model change), Home Quality section block with
  case links. Empty queue hides the block (no noise); zero-inspection orgs
  still show the queue when non-empty (fixed during implementation: the
  `inspected === 0` early return hid it).
- Verified: backend integration test (listed/excluded/gated/blind) +
  dashboard E2E (appears, drains on inspection, URL stable) desktop+mobile +
  after-shot `41-qc-pending-after-*`.
- Limitation (documented): accepted-set window is 200 due-sorted cases, same
  convention as the quality summary's recent window and the board's case join.

### P1-2 Dentist portal order creation — IMPLEMENTED 2026-10-31 (`462e091`)
- Implemented: `portal.orders.create` permission + ceiling (Dentist role keeps
  exactly the ceiling; pre-existing Dentist roles backfilled additively on the
  invite path); `CanPortalIntake` gate on Create/UpdateDraft/Submit
  (own-scope-clinic only, clinic always server-derived); price-stripped
  `GET /portal/catalog/items`; `POST+PUT /portal/orders`,
  `POST /portal/orders/{id}/submit` (idempotent retry → success when already
  Submitted); dentist derived from roster email match, explicit dentistId must
  belong to the scope clinic; duplicates surface as warnings, never silent
  twins; intake stays Draft→Submitted for lab triage.
- UI: 4-step wizard (`/portal/order`, draft autosave per step, file attach to
  the draft, `?draft=` resume with one-shot prefill, review + submit),
  dashboard New-order button, case-detail Continue-order link. i18n `pOrder*`
  keys in all 4 locales.
- Verified: integration lifecycle test (create/edit/submit/resubmit/blind-404/
  403-elevator/price-absence) + wizard E2E (create, resume, submit, duplicate
  warning, lab-intake visibility) desktop+mobile, 0 pageerrors.
- Real bugs fixed en route: resume-prefill effect wiped in-progress
  `catalogItemId` (deadlocked Save); portal line DTO omitted `CatalogItemId`
  (resume rows never valid) — added `CaseLineId`+`CatalogItemId` to
  `PortalCaseLine` (additive, no migration).
- No migration created (no model change); no prod changes; nothing pushed.

### P1-3 Dentist approval / decision semantics — APPROVED, design grounded 2026-10-31
- Current: internal design approvals (G09-S2 `DesignApprovalService`) are
  staff-only (`cases.update`), bind one exact asset version, are immutable,
  and never change case workflow state. Dentist approval must be a SEPARATE
  concept (never bypass QC) — no dentist-decision semantics exist yet.
- Grounding: `portal.approve` already exists in `PermissionCatalog` but is
  unused (never granted, never enforced) — adopt it for the dentist decision
  gate, same ceiling pattern as `portal.orders.create`. Eligibility anchor:
  internal QC verdicts (`QualityInspection`/`InspectionVerdict`) + a
  dentist-visible evidence package (case lines, linked files, no prices/staff
  identities/internal notes). No user-facing notification channel exists
  (no `Notif` in Application) — review-ready must ride on portal polling +
  history/audit until P2-2 is decided.
- Missing: review-package shape, revision-linking model (needs additive
  migration → explicit approval), manager resolution path for rejections.

### P1-4 Month-grid calendar & scheduling rules — BLOCKED (business decision)
- Current: Deadlines agenda uses server buckets only (overdue/today/week +
  sort=due upcoming); no client date math, no invented buckets.
- Missing: whether scheduling (assigning dates, rescheduling, capacity per
  day) is an approved concept. Until decided, no calendar UI.
- Recommendation: keep the agenda; add a calendar only if scheduling becomes
  a real workflow with server-owned dates.

## P2 — Productivity and usability (backlog, needs scoping)

- P2-1 Case list saved views (mirror of M38 task-views). Needs backend table
  + migration → requires explicit migration approval. Acceptance: same UX as
  task saved views; E2E parity.
- P2-2 In-app notifications / deadline alerts. Needs backend model + delivery
  (outbox exists for relay, no user-facing channel). Do NOT build on the
  audit outbox without a product decision on channels.
- P2-3 Reassignment history UI. Task events persist ActorMembershipId but
  there is no per-org event feed; needs a read model. Show only what the
  data supports; do not fabricate previous assignees.
- P2-4 Bulk case transitions. Task bulk exists; case transitions need
  per-case reasons — new semantics required. Parked until a concrete batch
  workflow is approved.
- P2-5 Deadline reminders for dentists (portal). Blocked on notification
  channel (P2-2) + order-creation scope (P1-2).

## P3 — Advanced / automation (explicitly deferred)

- Assignment suggestions: no effort/capacity data exists — do not invent it.
- Financial/profitability reporting: only when a real cost/revenue model is
  approved. Current finance surfaces recorded invoices only.
- Predictive bottlenecks: bottleneck cards use defined server totals; no
  forecasting without a validated model.

## Verification requirements (all items)

Backend integration test (happy + authz + isolation) · E2E desktop+mobile ·
tsc + i18n (4 locales) + vite build · RTL spot check where UI changed ·
screenshots in `docs/execution/ux-after/` · tracker/roadmap updated · commit
without push.
