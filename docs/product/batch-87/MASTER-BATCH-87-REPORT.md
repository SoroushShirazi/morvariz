# MASTER-BATCH-87-REPORT — Advanced Dental Quality & Product Genealogy 8.0

## A. Execution Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Git status: 301 → 316 dirty entries (Batch87 additions: 2 domain
  files, 5 services, ports, EF configs/stores, DI, M80, endpoints,
  DTOs/validators, Program, QualityCenter.tsx, App/layout/strings,
  TestInfrastructure schemas, 23 docs, 3 test files, 2 scoped test-only
  edits in older specs). Zero user-work deletions.
- Processes: foreign `:5173` (17168, calm-wolf) verified by command
  line, never touched. Own servers reaped at end (`:5199` 11160,
  `:5190` 9060, `:5299` 16468, `:5290` 18656 — all command-line
  verified proud-wolf). Final state: only `:5173` listens.
- Databases: Dev read-only always; Test auto-migrated (incl. M80 +
  Respawn schema-list update); Test_E2E via approved
  `setup-e2e-db.ps1`. No Dev/Prod contact. Synthetic data only.
- Active duration ~5h of executed verification + implementation.

## B. Quality Baseline Audit

Source-verified (3 parallel audits): inspections (Pass/Fail,
append-only) + observations (measure vs evaluation, case-linked
evidence) + rework (idempotent per Fail, original never mutated) +
operation traveler + CaseEvent/audit pipeline + CSV export all
existed and were reused. Genuinely missing: templates, NCRs,
investigations, corrective actions, holds, inspection template
stamps, impact queries. Shipments header-only (no lines — respected,
not duplicated). Test Respawn lacked knowledge/integration/quality
schemas (added together).

## C. Genealogy & Impact

`ProductGenealogyService` composes upstream (prescription, units,
revisions, scans/assets, measurements, handoffs), manufacturing
(tasks, operations with equipment/operator/outcome, lot movements),
and downstream (inspections with template stamps + observations,
NCRs, rework chains, reinspections, shipments, packages, holds) —
with explicit missing-link markers instead of guesses.
`LotImpactAsync` / `EquipmentImpactAsync` return proven links only,
with "not proof of a defect" and "absence ≠ proof of absence"
notes. No auto-defect, no auto-block, no graph unboundedness.

## D. Quality Architecture

Versioned `QualityTemplate`s (controlled lifecycle, immutable JSON
checklist revisions) stamp inspections at record time (current
Released revision only; stale rejected; history preserved).
`Nonconformance` grounds in Failed inspections with a guarded linear
lifecycle (rework link + completed rework + passing reinspection
required along the way; resolve/close need `quality.override`).
Investigations separate symptom/findings/confirmed-cause (reviewer
gate for non-confirmed); corrective actions separate completion from
verification (different-person rule, `capa.manage`). Holds are
explicit scopes only, with one honest enforcement gate (export
packages refuse held cases). No parallel QC/audit ledger; no
tolerance engine; no clinical claims.

## E. Security

Existing perms reused (no new strings, no admin bypass):
`quality.read` (genealogy/lists/metrics/impact), `quality.inspect`
(NCR/investigation/template/hold-create writes), `quality.override`
(audited gate: resolve/close, template approve/release, hold
release), `capa.manage` (corrective actions + SoD verification).
Matrix: anon 401, cross-org blind 404, forged refs 404, read-only
members list-but-cannot-write, inspect-without-override blocked,
suspended writes blocked, portal untouched and separated.

## F. Tests

- `dotnet test IntegrationTests` → **494/494** (479 + 15), 0 failed.
- Units 108/108 (91 + 17 transition tests), Arch 8/8, geometry intact,
  `tsc` clean, `vite build` success.
- Mocked full → **76/76** (74 + 2 batch87, telemetry green).
- Real `:5299/:5290`: quality 2/2 (genealogy chain + template/hold
  UI). Regression real: Batch85 knowledge 2/2 + dental 2/2, inventory
  + equipment 7/7 — all green post-change.
- One transient full-suite failure (493/494) not reproduced on
  reruns (494/494) — recorded flaky, unidentified; same pattern as
  Batch86. No product logic survived broken into green.

## G. Database

One migration `M80_QualityGenealogy`: 2 additive nullable columns on
`QualityInspections` + 6 tables (`quality` schema) + 10 indexes
(incl. UX org+title, org+ncr, org+template+number, NULL-tolerant UQ
org+opkey). No FKs (ADR-0008); no data changes; snapshot consistent
(generated, unedited). Test + Test_E2E verified; Dev/Prod untouched.

## H. Remaining Work

- P0: none. P1: none blocking.
- P2: trx-logged rerun if the flake recurs; hold-gate extension
  beyond exports (human decision); metrics caps for very large orgs
  (disclosed, not hidden).
- P3: preventive-action concept (refused duplication); technician
  ranking/targets (refused without model + approval); FA/AR/DE
  review; device pass (no hardware).
- External: vendor SDKs/licenses/hardware; ISO schema access.

## I. Readiness Assessment

**Internal-review candidate** (held). The quality layer is real,
additive, and tested end to end (prescription → design → production
→ material → inspection → NCR → investigation → CA → rework →
reinspection → shipment), and explicit about every boundary. Not
pilot: device coverage, linguistic review, and human/operational
sign-offs remain. No clinical, regulatory (ISO 13485/MDR), or
interoperability conformance is claimed anywhere.

## J. Next 15 Prioritized Engineering Actions

1. Trx-logged rerun if the transient flake recurs.
2. Physical-device pass when hardware exists (external).
3. FA/AR/DE linguistic review (~50 new keys).
4. Human decision: hold-gate extension to shipments/handoffs.
5. Human decision: preventive-action concept (needs a real workflow).
6. Human decision: reconciliation workflow for `Unknown` job outcomes
   (Batch86 carry).
7. Vendor contact log (external).
8. ISO 18618 schema watch (external).
9. Secret-manager adoption (external/ops).
10. Closed config-whitelist extensions as connectors arrive (Batch86).
11. `IJobQueue` async-connector handler if ever needed (Batch86).
12. Rework-team InProgress scope (Batch84 carry).
13. Newer-version badge on tasks (Batch84 carry, data exists).
14. R-shell stall repro (pre-existing, shell-owned).
15. Pilot-readiness checklist with human sign-offs (environment, ops,
    training, clinical-oversight statement).
