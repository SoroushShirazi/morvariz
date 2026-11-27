# Batch84 — Dental Domain Model (implemented)

## CaseLine dental fields (new, all optional, verbatim)

`ShadeSystem` (≤32), `ImplantSystem` (≤100), `ImplantComponentRef`
(≤100), `ProsthesisGroupId` (Guid?), `UnitRole` (≤32). Validated for
length only; never converted, mapped, or inferred. `NumberingSystem` on
Case (default "FDI", stored explicitly).

## Prescription identity & revision

Prescription = case header (clinic/dentist/patientRef/priority/due/notes)
+ lines + attachments + notes. `CaseRevision` (immutable number/author/
timestamp/reason/diffJson) is the revision record; `ReviseAsync` requires
a real change and returns the case to Submitted for re-approval.
Handoffs may pin `SourceRevisionNumber` (validated to exist).

## Restoration grouping

Lines sharing `ProsthesisGroupId` form one prosthesis; `UnitRole`
(abutment/pontic/unit/...) is clinician-supplied display text. Chart
groups by tooth; group correlation is shown per line (id prefix).

## What was NOT built (deliberate)

- No shade-system registry/conversion tables (would invent equivalence).
- No implant compatibility engine (matching names ≠ compatibility).
- No catalog dental taxonomy (Category string remains org-defined).
- No mandatory manufacturing steps or tolerance tables.
- No second case/production/inventory modules (all reuse).
