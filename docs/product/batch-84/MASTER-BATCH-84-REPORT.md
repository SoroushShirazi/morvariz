# MASTER-BATCH-84-REPORT — Advanced Dental Laboratory Ecosystem 5.0

## A. Execution Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Git status: 254 → ~290 dirty entries (Batch84 additions: domain,
  application ×3 services, EF config, DI, M77, 5 endpoint files, DTOs,
  validators, Program registrations, 6 frontend files, 2 test files,
  25 docs). Zero user-work deletions.
- Foreign `:5173` (17168, calm-wolf) verified by command line, never
  touched. Own servers reaped at end (`:5199`, `:5190`, `:5299/:5290`);
  both background shells' exit-1 notices are the expected kill
  confirmations. Final state: only `:5173` listens.
- Databases: Dev read-only always; Test auto-migrated (incl. M77);
  Test_E2E migrated via approved `setup-e2e-db.ps1` (required once for
  M77 — same established gap as Batch82). Synthetic data only.
- Active duration ~5h of executed verification + implementation. Not
  padded to 8h.

## B. Dental Domain Audit

Audited (3 parallel source audits): CaseLine (FDI tooth, mandatory
shade string, free material, NO implant/arch/group), derived FDI
Odontogram + CaseChartService (52 codes, unmapped lines, case-level
files), portal order (free-text tooth/shade/material + generic files),
Inventory (no lot/expiry/manufacturer on items; lots on movements/
reservations with receipt-first rule; serializable consume), Equipment
(no calibration/capabilities/workcell — deferred), generic catalog,
verdict-only inspections, no operation links, no CAD export, no
packaging fields, no QR/ barcode infra (G28 gap), zero ISO 18618/DICOM/
vendor code (roadmap stubs only).

## C. Prescription & Tooth Model

- `CaseLine`: ShadeSystem, ImplantSystem, ImplantComponentRef,
  ProsthesisGroupId, UnitRole (all nullable, verbatim, length-validated).
- `Case.NumberingSystem` stored ("FDI" default + backfill).
- Revision: immutable `CaseRevision` + re-approval; handoff may pin
  `SourceRevisionNumber` (validated to exist).
- Grouping by shared group id; role as supplied text.
- Tests: 11 integration facts incl. round-trip, validation, revision
  gate (Submitted blocks handoff — correct domain behavior, tested).

## D. Digital Clinic Intake

Portal order carries shade-system + implant fields (validated,
prefilled, review-visible, stored); staff intake adds group/role.
Clarification = portal notes + internal tickets (no new system).
Portable review shows exactly what will be submitted. Real dentist
E2E green (order → submit → lab intake with verbatim implant data).

## E. Materials

`Manufacturer` + `ManufacturerProductCode` on items; declared-only
`ExpiryDate` on movements + reservations (received → reserved →
consumed propagation tested); guards against negative/concurrent
consumption pre-existing and re-verified (Batch77 + new chain test).

## F. Manufacturing

`ProductionOperation` (Pending→InProgress→Done / Pending→Skipped,
RowVersion, task must be non-terminal + same case, optional same-org
equipment, active-member operator, optional existing movement ref).
History + audit per transition. UI: per-task traveler with add/start/
complete/skip (mocked + real E2E). No toolpaths, no scheduling, no
state-machine bypass.

## G. Interoperability

Investigated, honestly reported, NOT built: ISO 18618 (no schema
access → no conformity claim), DICOM (no use case → not built),
vendors (no SDK/license/hardware → status matrix), QR (hardware +
privacy design outstanding). File support matrix = real, tested
(STL/OBJ/PLY/GLB + local GLTF preview; server allowlist + sniffing).

## H. Quality

`InspectionObservation` (item/value verbatim, optional unit/reference/
result∈{Pass,Fail,Info}/case-linked evidence). UI list + add in the
inspection card; mocked + real coverage. No templates (would be
invented tolerances), no CAPA workflow (human decision), no
nonconformance entity (Fail+reason+rework+observations = the record).

## I. Traceability

order → lines(group/role) → revisions → handoff(pinned rev + version)
→ operations(equipment/operator/movement) → inspections(+observations/
evidence) → rework → reshipment/reinspection; materials via lot+expiry;
delivered product via existing shipment flow. CaseDetail, Studio,
portal, and workbench all render the new fields where they own them.

## J. Security

11 integration facts: service-level perm matrix + 2 HTTP adversarial
facts (anon 401 ×3 endpoints; cross-org blind 404 ×4 incl. forged
task/equipment). No new roles; portal boundary intact (dentist sees
only own clinic + verbatim new fields); suspended writes blocked;
blind-404 preserved everywhere.

## K. Tests

- `dotnet test IntegrationTests` → **452/452** (441 + 11), 0 failed.
- Units 77/77, Arch 8/8, geometry 27/27, `tsc` clean, `vite build` OK.
- Mocked full → **70/70** (68 + 2 batch84, telemetry green).
- Real `:5299/:5290`: studio+design 12/12, handoff 2/2, operations 1/1,
  dental 2/2 (new), portal 4/4 (incl. 2-line fix for the new "Shade
  system" label colliding with the old test's prefix matcher —
  legitimate test update, product behavior intended).
- Blocked: full 47-spec gate, physical devices, parallel-race proof,
  vendor/DICOM test doubles (none exist).

## L. Database

One migration `M77_DentalPrescription`: 13 nullable columns + 2 tables
+ 4 indexes; `FDI` default backfill (explicitly chosen over `""`).
Snapshot consistent (generated, plus one intentional default edit).
No FKs (ADR-0008), no existing-column changes, no data migration beyond
the default. Test + Test_E2E verified; Dev/Prod untouched.

## M. Remaining Work

- P0: none. P1: none (all acceptance items evidenced except
  explicitly-noted 17/23/25 caveats below).
- P2: large-scale perf (ops fan-out + big case charts); R-shell stall;
  parallel-race proof; calibration SOP (recorded ≠ enforced).
- P3: device pass; FA/AR/DE review; QR design; portal progress
  projection; rework-team InProgress scope note; metrology claims
  (never make them); CAPA/templates (human decisions).
- External: vendor SDKs/licenses/hardware; ISO schema access.
- Acceptance caveats: mobile not run this batch (desktop only);
  metrics/analytics beyond definitions out of scope as designed;
  DICOM/QR/AI explicitly not built (documented, not failed).

## N. Readiness Assessment

**Internal-review candidate** (held). The dental model is real,
additive, tested end-to-end (dentist order → lab intake → production
→ QC → handoff), and honest about its boundaries. Not pilot: device
coverage, linguistic review, human/operational sign-offs remain; no
clinical, manufacturing-safety, regulatory, or interoperability
conformity is claimed anywhere.

## O. Next 15 Engineering Actions

1. Large-case perf (chart + operations fan-out) — value: pilot safety;
   modules: CaseChart/Operations; verify: isolated-stack timing.
2. Physical-device pass (portal order, chart, task ops) — verify:
   device checklist + screenshots.
3. FA/AR/DE review of ~30 new keys — verify: native-speaker pass.
4. Human decision: review templates vs free observations — modules:
   QualityObservation; verify: decision record + tests if built.
5. Human decision: CAPA workflow — verify: decision record.
6. Human decision: calibration SOP + enforcement — modules:
   EquipmentService (Record* exists); verify: SOP sign-off.
7. Human decision: portal progress projection — modules: PortalService.
8. Vendor contact log (exocad/3Shape/scanners) — external dependency.
9. QR label design (privacy-reviewed payload + hardware) — external.
10. Parallel-race tests (operations/observations) — verify: xUnit suite.
11. Rework-team InProgress scope — modules: WorkbenchService.
12. Newer-version badge on tasks — data exists; verify: mocked UI.
13. Real-GPU R-shell stall repro (pre-existing, shell-owned).
14. Large-model Studio + tooth measurement timing.
15. Pilot-readiness checklist with human sign-offs (environment, ops,
    training, clinical-oversight statement).
