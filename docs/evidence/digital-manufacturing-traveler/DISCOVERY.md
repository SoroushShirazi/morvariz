# Phase 31 — Digital Manufacturing Traveler: verified discovery

Status: **discovery complete, implementation not started.** This document records
what the repository actually provides so Phase 31 can be built without inventing
a parallel manufacturing system. It is not evidence of a delivered traveler.

## Verified existing execution primitives

| Concern | Actual implementation | Limitation for a traveler |
|---|---|---|
| Manufacturing unit | `ProductionTask` on a `Case` (`Accepted`) | No separate work-order/route identity |
| Operation record | `ProductionOperation` (`TaskId`, free-text `Type`, `Pending/InProgress/Done/Skipped`, `StartedAtUtc`, `CompletedAtUtc`, `EquipmentId`, `OperatorMembershipId`, `Outcome`, `MovementId`) | Type is free text; no route/step definition or approved instruction content; timestamps are recorded, not planned |
| Operation API | Case/task operation endpoints (list, create, start, complete, skip) via `ProductionService` | No pause/resume; no attempt counter; no multi-operator attribution |
| Task lifecycle | Open → InProgress → Blocked → Completed/Cancelled; assignment, checklist, dependencies, comments, operations | Checklist is task-level; no versioned checklist |
| Quality | `QualityInspection` (Pass/Fail) bound to case/task; NCR/investigation/CAPA; `QualityHold` (Case/Task/Asset/Shipment) | No measurement values against approved criteria; no traveler release gate |
| Evidence | Digital assets (`IAssetStore`), versioned case assets, `ProductionOperation.MovementId` for material | No operation-evidence link table; assets are case/task scoped |
| Materials | Inventory movements (`MovementId` referenced by operations), lots/batches per inventory domain | No BOM/requirement per operation; operations only reference an existing movement |
| Equipment | `Equipment` (status, calibration), `Workcell` + `WorkcellEquipmentLink` | No per-operation equipment authorization; no downtime intervals |
| Handoff | `DesignHandoffService` for design assets; case branch transfer | No generic production handoff/receipt acceptance |
| Audit/events | `AuditRecorded` via outbox; audit writer used by production services | No traveler-specific event contract |
| Approvals | Existing approval/QC patterns, permissions | No traveler approval/reopen contract |
| Frontend | Case detail includes a Production section; `/production` board; `/control-tower`; `/scheduling` | No traveler workspace, no operation-level instruction/evidence UI |
| Offline | None | Not supported; no secure local store or sync |

## Traveler grain decision (recommended, not yet built)

A traveler should be **one production task** (the existing unit that carries
operations, assignment, checklist, dependencies and QC), rendered as a traveler
per task rather than per case. Multi-line cases keep multiple tasks; case lines
and `ProsthesisGroupId` remain the multi-item structure. There is no route
version entity, so instruction pinning must be introduced explicitly (versioned
traveler instruction snapshot) rather than derived.

## Gaps that must be implemented before claiming a traveler

1. Traveler identity/release: immutable snapshot of task, case, line references,
   pinned instruction version, release actor/time.
2. Operation attempts: pause/resume, attempt number, active vs elapsed duration,
   rejection/handoff states, correction records.
3. Instruction content: versioned work instruction + checklist attached to the
   traveler snapshot (no invented technical content; authored/approved by users).
4. Evidence: operation/checklist evidence references with asset version,
   uploader and timestamp; no file means no evidence.
5. Materials: operation-level issue/consume/return/waste through the existing
   inventory services with lot provenance; no direct ledger writes.
6. Equipment usage: actual equipment recorded per attempt, conflict/eligibility
   checked against existing equipment/workcell data.
7. Handoff: explicit send/accept/reject with receiving actor and revalidation.
8. Quality integration: inspection must remain the authority; traveler cannot
   pass/close anything.
9. Closeout/reopen: validation of required steps, authorized reopen that
   preserves history.
10. Planned vs actual: reference Phase 30 allocations without copying them as
    execution truth.
11. UI: operator worklist, traveler workspace (instructions/checklist/evidence/
    materials/equipment/timeline), supervisor history, desktop + tablet, fa/en,
    RTL.
12. Tests/evidence: unit, integration, security, concurrency, browser E2E with
    isolated synthetic data.

## Non-negotiables

- No invented clinical instructions, tolerances, material compatibility or
  equipment settings.
- No operation completion by time passage; only explicit operator action.
- No AI-generated execution records, measurements or approvals.
- No duplicate inventory/quality/equipment ledgers.
- No offline mode unless a secure, conflict-aware design is implemented.
