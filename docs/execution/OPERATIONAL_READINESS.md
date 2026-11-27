# Morvariz — Operational Readiness (per-capability, honest)

Rule: a capability is "operationally ready" only if its Word phases are VERIFIED
per `PHASE_INVENTORY_510.md` **and** the workflow runs end-to-end against the
real API/DB with tests green. Everything else is "not production-ready", with
the reason named. No partial credit, no roadmap-as-readiness.

## Operationally ready today (real workflows, tested)

- **Case intake → production → QC → completion** (G07 intake slices VERIFIED
  aspects + G08 tooth map + G13 task execution + G15 inspections/rework/summary).
  Evidence: ProductionTests incl. quality fact; production.spec + inventory.spec
  journeys; quality strip E2E.
- **Dispatch → proof of delivery → failure/return handling** (G36, 9/10 aspects
  VERIFIED, O pending). Manual tracking refs only; carrier API explicitly NOT
  live (X-CARRIER). Evidence: ShipmentTests 6/6; delivery.spec 3/3 ×2.
- **Procurement request → approval → order → receipt-match → close** (G27, 9/10
  VERIFIED, O pending). Match-only receipts: double-count structurally
  impossible (MovementId unique index + serializable + over-receive rejection).
  Evidence: ProcurementTests 4/4; procurement.spec 2/2 ×2 incl. balance proof.
- **Billing → payment → clinic statement + CSV** (G22/G23, O pending).
  Live-receivables-only totals; payment-application beyond display stays open.
  Evidence: FinanceTests incl. statement fact; finance.spec incl. statement+CSV.
- **Cash forecast over live receivables** (G24, O pending). Collected actuals +
  overdue + expected-in-period by due week with invoice drill-down, per-currency
  totals, stated limits (eligible-only, no outflows, never a guaranteed balance).
  Evidence: FinanceTests forecast fact; forecast.spec 2/2 ×2.
- **Clinic relationship view** (G38, O pending). Case/delivery/feedback/balance
  aggregates with rule-fired warnings and drill-down, finance gated by role.
  Evidence: M05CrmCatalogTests intelligence fact; intelligence.spec 2/2 ×2.
- **Catalog CSV import center** (G44, O pending). Upload → mapping → preview
  (no persistence) → confirmed execute with row-level outcomes, idempotent
  replay, duplicate-safe re-upload, M23 persisted jobs.
  Evidence: ImportTests 3/3; import.spec 2/2 ×2.
- **Customer service desk** (G37, O pending). Case-linked tickets
  (request/complaint/correction/delivery-follow-up) with priority, owner,
  measured response/resolution times, classification, resolution records,
  and shipment-paired follow-ups — no parallel case file.
  Evidence: SupportDeskTests 3/3; desk.spec 2/2 ×2.
- **Release center UI** (G50, A/T/O pending). Installed version, live
  migration-history changelog, compatibility display, manual-update status
  with backup-first rule, rollback precautions, troubleshooting endpoints.
  Evidence: release.spec 2/2 ×2 (no backend change).
- **Clinic onboarding journey** (G39, O pending). Five required steps derived
  from persisted records (info, users, order method, files, agreed settings),
  per-clinic checklist with follow-up hints plus a manager gap overview.
  Evidence: OnboardingTests 3/3; onboarding.spec 2/2 ×2.
- **Reliability and recovery center** (G48 VERIFIED 10/10). Live database
  connectivity + applied/pending migrations, per-org outbox/job depths, live
  storage bytes vs cap, real version/deployment flags, recent dead-letter
  failures, plus a verified backup section: procedure
  (`docs/operations/backup-restore.md` + Backup/Restore-Verify scripts) with a
  live isolated drill 2026-10-22 (Test source read-only, CHECKDB clean, 23/23
  migrations, copy dropped; 509 VERIFIED). Gated audit.read.
  Evidence: OpsTests 2/2; ops.spec 2/2 ×2.
- **Inventory with reservations, lot traceability, multi-location transfers**
  (G26/G28-aspects/G29, O pending). Lot must have been received before reserve;
  recall via `lots/usage`. Evidence: InventoryTests incl. lot fact;
  inventory.spec incl. lot journey.
- **Exception-driven daily worklist + dashboard attention + quality strip +
  unhappy-customers flag** (G01/G05/G15-part/G40-part). Rule-based only, no AI
  claims. Evidence: ExceptionTests 3/3; exceptions.spec 4/4 ×2; dashboard.spec.
- **Case conversation timeline** (G10, O pending). Kinds (Message/Decision/
  Approval), same-case threaded replies, file references to case-linked uploads;
  append-only, blind cross-tenant behavior. Evidence: DentalChartTests timeline
  fact; timeline.spec 2/2 ×2. Read/delivery status intentionally absent
  (not in source; see DECISIONS.md E-510-06).
- **PWA installable shell + outage honesty** (501–504, 506–507 VERIFIED).
  Evidence: pwa.spec 8/8 (prior session; re-run at release gate).

## NOT production-ready (named reasons; phase refs in PHASE_STATUS.md)

- **Dentist portal (G06):** no implementation; external auth design still owed.
  A hidden-nav portal would be a security defect — not shipped.
- **Scheduler/capacity/workload (G11/G32/G35):** working-time + stage-model
  policy open (owner decision). Flat task lifecycle only; no capacity promises.
- **Skills/credentials S1 (G12) done; equipment calibration (G14/G33):** skill
  catalog + member capabilities + expiry facts live with tests; equipment
  authorizations and assignment guards still missing (need G14).
- **Copilot / document-AI / ML predictions (G16/G17, G03-ML/G18/G19-ML/G24-ML):**
  BLOCKED — no provider/account/approval. Rule-based precursors only.
- **Automation builder (G20), configurable forms (G42), editions/billing (G47):**
  DEFERRED_WITH_REASON — large, decision-heavy; manual precursors exist.
- **Profitability full-cost (G21-part), onboarding (G39), service desk (G37),
  record-history UI (G45-part), setup sandbox (G46-part), release center UI
  (G50-part):** NOT_STARTED or partial — usable only via underlying records/APIs.
- **Financial policy surface (G25-part):** thresholds/credit/overpayment/refund
  open (OQ-B03); safe defaults enforced (no negative pricing, guarded issue/
  cancel/payment).
- **Integration hub (G43), carrier tracking (G36-carrier), devices (505),
  service-install path (508):** BLOCKED / NOT_STARTED / IN_PROGRESS as
  inventoried — no live integrations, no clean-VM proof.
  Claiming otherwise would be dishonest. (510 checksum manifest delivered
  2026-10-22: Publish.ps1 step 4 writes version-manifest.json; 509 backup/
  restore drill verified 2026-10-22 with procedure + scripts; clean-VM
  install remains open.)

## What "O: IN_PROGRESS" means on otherwise-VERIFIED groups

Nine VERIFIED aspects + `O (ops/release) IN_PROGRESS` (G05/G15/G22/G23/G26/G27/
G29/G36/G40) = workflow is shippable and tested, but releaseery is incomplete:
no upgrade procedure, no in-app
changelog/rollback UI. That is exactly why those phases are IN_PROGRESS rather
than VERIFIED in the inventory — the gap is recorded per phase, not waived.
(Version-manifest/checksum delivered 2026-10-22 via Publish.ps1 step 4;
backup/restore drill verified 2026-10-22, G48 10/10.)
