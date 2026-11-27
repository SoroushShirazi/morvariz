# Batch87 — Baseline & Quality Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 301 dirty entries (Batch84–86 work preserved).
- Only foreign `:5173` (17168, calm-wolf) listening; verified, never touched.
- No commits, pushes, resets, or destructive ops. Dev read-only always.

## What actually exists (source-verified, 3 parallel audits)

**QC/production/rework:** `QualityInspection` (Pass/Fail, reason
mandatory for Fail, append-only) + `InspectionObservation`
(measure vs evaluation separated, case-linked evidence) +
`ProductionTask` rework (`Kind=Rework`, `SourceInspectionId`,
idempotent per inspection) + `ProductionOperation` traveler
(Pending→InProgress→Done / Pending→Skipped, equipment/operator/
movement display-links) + `TaskComment` attachments + `CaseEvent`
history + `IAuditWriter` outbox pipeline + CSV export. No templates,
no nonconformance, no CAPA, no holds (only `QualityTemplate` enum
value inside TechDocument kinds — not an entity).

**Traceability links:** lots + case/task refs + expiry on movements
and reservations; equipment registry + record-only calibration;
shipments header-only (no lines); assets hashed + tenant-download;
`CaseRevision` immutable; handoff pins exact version + optional
prescription revision; measurements carry validated FDI tooth.
Composition precedent: `CaseOperationsService`, `WorkbenchService`.

**Frontend/permissions/tests:** quality lives in CaseDetail
ProductionSection (no CAPA/NCR panel); DataQuality page is hygiene
checks, not QC. Perms: `quality.read/inspect/override` (override =
audited gate, SoD-separated) + `capa.manage`; Administrator seed has
neither (least privilege; owner bypasses). Test seam:
`SeedCaseAsync` (register → clinic → catalog → case → accept →
STL → handoff); Respawn `SchemasToInclude` lacks
`knowledge`/`integration` (new: `quality` too) — Batch85/86 passed
via unique tags + org scoping; Batch87 adds all three schemas.

## Gap matrix (only real gaps become work)

Persisted: inspections, observations, rework links, operations,
movements/lots, equipment links, shipments, revisions, handoffs,
audit. Displayed-only: dashboard counts (recomputed, labeled).
Derived: genealogy (new composer, no new truth). Missing: template
revisions (new), NCR/investigation/CA/holds (new), inspection→
template stamp (2 additive columns), impact queries (new readers
over existing rows). Nothing duplicated; no parallel QC/audit ledger.
