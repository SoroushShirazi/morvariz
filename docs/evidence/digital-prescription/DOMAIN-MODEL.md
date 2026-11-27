# Feature 38 — DOMAIN-MODEL.md

The prescription IS the `Case` aggregate in state Draft (editable) and its
submitted successors. No parallel `Prescription`/`Order` table exists — this
is deliberate reuse, verified against the domain.

```
Clinic (org-scoped) ──< Case ──< CaseLine (restoration unit)
  │                      │  PatientRef (opaque string, NOT a FK)
  │                      │  Priority / DueDate / Notes (order-level instructions)
  │                      │  Status: Draft → Submitted → Accepted/Rejected → Completed/Cancelled
  │                      │  NumberingSystem = "FDI" (stored explicitly)
  │                      │
  │                      ├── CatalogItemId → catalog.items (IsActive checked at write)
  │                      ├── Tooth: FDI code (ToothNumbering canonical, 52 positions)
  │                      ├── Shade (required) + ShadeSystem (optional label)
  │                      ├── Material (optional free text)
  │                      ├── ImplantSystem + ImplantComponentRef (optional, conditional UI)
  │                      ├── Notes (unit-level instructions, 2000)
  │                      ├── ProsthesisGroupId / UnitRole (supported, unused by portal wizard)
  │                      └── Quantity 1–32, Status Active/Cancelled
  │
  ├── CaseRevision (immutable: number, actor, reason, diff JSON, timestamp)
  ├── CaseEvent (append-only lifecycle incl. case.revised, intake-corrected)
  ├── CaseAssetLink → DigitalAsset (order-level files; unit-level file scope
  │    is represented by upload timing + unit notes, link model is case-scoped)
  └── CaseIntakeClarification (lab questions → clinic answers, existing flow)
```

## Order-level vs restoration-level (enforced)

| Order-level (`Case`) | Restoration-level (`CaseLine`) |
| --- | --- |
| `PatientRef`, `Priority`, `DueDate`, `Notes` | `Tooth`, `CatalogItemId`, `Shade`/`ShadeSystem`, `Material`, `Implant*`, `Notes`, `Quantity` |
| validated once per draft | validated per line (`ValidateLineAsync`) |
| revision edits these + reason | never silently overwritten by sibling units (per-line inputs, `LineMatches` includes `Notes`) |

## Ownership

`Case.OrgId` (tenant) + `Case.ClinicId` (portal scope). Every write
re-checks `OrgId` + clinic scope + membership + account state; cross-clinic
ids are blind 404s. `CreatedByMembershipId` records authorship; revision
actor recorded per `CaseRevision.ChangedByMembershipId`.

## Snapshots and history

- Accept-time price/catalog snapshot (`SnapshotUnitPrice/Currency/ItemName/
  ItemCode`, `AcceptedSnapshotJson`) stays lab-internal — never portal-facing.
- Submitted values are preserved by immutability: edits to Submitted/Accepted
  go through `ReviseAsync` → new `CaseRevision` + status back to Submitted;
  `CorrectSubmittedIntakeAsync` for lab corrections. Draft edits never touch
  revisions.
- History for the clinic = event whitelist
  (`created/submitted/accepted/rejected/revised/intake-corrected/completed/
  cancelled`) + revision list (own reasons only).
