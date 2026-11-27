# Phase 32 — Equipment Intelligence Center: verified discovery

Status: **discovery baseline retained; implementation completed and verified.**
This document preserves the original evidence-based gap analysis. See
`README.md`, `ARCHITECTURE.md`, `API.md`, `DATABASE.md` and `LIMITATIONS.md` for
the implemented outcome and verification.

Baseline: branch `release/dentallab-os-1.1.0` / `master` at `b6277ad`, migrations
`M106_ProductionScheduling` (test DB), development DB at `M103`. No Phase 32
code, migration, test, or screenshot exists yet.

## Verified existing equipment foundation

| Concern | Actual implementation | Limitation |
|---|---|---|
| Equipment entity | `Equipment`: `EquipmentId`, `OrgId`, `Name`, `Model`, `Serial` (unique per org), `Location`, `Status` (`Active/OutOfService/Retired`), `StatusReason`, `LastCalibrationAt`, `CalibrationDueAt`, `CalibrationNote`, `CreatedByMembershipId`, `CreatedAtUtc`, `RowVersion` | No branch, Workcell, category, manufacturer ref, asset tag, warranty/vendor, lifecycle dates, capability, capacity, criticality |
| Maintenance | `MaintenanceOrder`: equipment, title, notes, `DueDate`, `Status` (`Open/Done/Cancelled`), `CloseNote`, created/closed actor+time | Date+note only: no policy, interval source, checklist, parts, assignment, downtime link, return-to-service separation |
| Calibration | Three fields on Equipment (`LastCalibrationAt`, `CalibrationDueAt`, `CalibrationNote`) | No calibration record, certificate/version, result, provider, measurements, approval, failure/restriction workflow. Field is recording-only; no state derives from it |
| Documents | `EquipmentAssetLink` (org, equipment, asset) and existing versioned asset store | No per-document classification/approval; no historical version pinning per maintenance/calibration event |
| Workcell | `Workcell` (+ `WorkcellEquipmentLink`, `WorkcellEquipmentLink` service) with branch, name, code, category, active flag | No location hierarchy, supervisor, calendar, capacity, eligibility |
| Production references | `ProductionOperation.EquipmentId` (display reference), operation start/complete/skip timestamps | No operation-attempt or equipment-usage interval; not an actual-use ledger |
| Permissions | `equipment.read`, `equipment.manage`, `equipment.retire`, `maintenance.execute`, `downtime.record` (catalog) | `downtime.record`/`maintenance.execute` are not backed by an incident/downtime model |
| API | Equipment registry/search/detail, status changes, retire, calibration recording, maintenance schedule/list/overdue/complete/cancel, asset links; Workcell CRUD/link under `/enterprise` | No incidents, downtime intervals, availability calendar, capability/eligibility, checklist, parts, return-to-service decision, analytics |
| Audit/events | `AuditRecorded` outbox + audit writer used by equipment services | No equipment-specific event contract or Control Tower/Scheduling consumer beyond generic audit |
| UI | Equipment pages exist in the admin/enterprise area; Workcells in enterprise; scheduling consumes workcells only | No Equipment Center workspace, availability calendar, technician workbench, calibration center, downtime center |

## Missing domain (must be built for Phase 32)

1. **Registry/lifecycle**: branch ownership and location history, lifecycle
   stages (registered/commissioned/active/retired...), asset tag/QR, vendor,
   warranty, criticality, commissioning evidence.
2. **Capability & eligibility**: versioned equipment capability with a traceable
   source, explicit eligibility decisions (Eligible/Ineligible/Restricted/
   Unknown/RequiresReview) with reasons.
3. **Availability**: authoritative service combining lifecycle, operational
   state, maintenance, downtime, calibration, quality hold, calendar and
   reservation context. No such calculator exists; today `Status` is the only
   signal.
4. **Downtime/incidents**: incident entity with symptom vs confirmed cause,
   downtime intervals with open end, extension and correction history.
5. **Maintenance work orders**: policy (interval source), assignment, checklist
   versions/responses, deferral with approval, parts references to inventory
   movements, verification and return-to-service decision separate from repair.
6. **Calibration records**: applicability, certificate asset+version, result,
   measurements only with approved criteria, review/approval, failure
   restriction, historical impact review, never auto-approving quality.
7. **Spare parts**: reference existing inventory items/lots/movements through the
   inventory services only; no second stock ledger.
8. **Usage/planned-vs-actual**: planned comes from Phase 30 allocations; actual
   requires a real execution source (Phase 31 attempt or an authorized usage
   record). `ProductionOperation.EquipmentId` must **not** be reinterpreted as
   actual usage.
9. **Integration contracts**: Phase 29 events, Phase 30 eligibility/availability
   contract with revalidation, Phase 31 future attempt linkage (planned only),
   Phase 33 inventory boundary.
10. **Frontend**: Equipment Center navigation, dashboard, registry, detail
    workspace, registration wizard, availability calendar, maintenance and
    technician workbench, incident/downtime center, calibration center, usage
    history, analytics, fa/en + RTL, tablet.

## Honest constraints

- There is **no manufacturer data, maintenance interval, calibration tolerance,
  telemetry, vendor integration, capacity model, qualification policy or
  financial record** in the repository. Phase 32 must not invent them; affected
  records must be marked "policy not configured" / "not assessed".
- There is **no Phase 31 operation-attempt model**; actual equipment usage cannot
  be fabricated. Only planned (Phase 30) and recorded maintenance/incident data
  can be shown truthfully.
- Calibration today is a note plus due date; promoting it to a governed record
  requires a new additive schema and human approval workflow.
- Phase 32 must extend the existing `Equipment`/`Workcell`/`MaintenanceOrder`
  entities; it must not create a parallel equipment registry or stock ledger.

## Planned implementation slices (in order)

1. Discovery + architecture docs (this file; schema/state matrices).
2. Additive schema: equipment profile/location history, capability, downtime
   interval, calibration record, maintenance work order fields/checklists,
   return-to-service decision, document classification refs.
3. Domain/application services + permissions + migration (isolated DB).
4. Availability calculator + eligibility service + typed Phase 30 contract.
5. Maintenance/incident/calibration workflows with tests; inventory references
   via existing services.
6. Equipment Center UI (registry, detail, calendar, maintenance/technician,
   incidents, calibration, analytics) + i18n/RTL/tablet.
7. Isolated integration/security/concurrency tests and real browser E2E with
   screenshots.

None of steps 2–7 have been started. No Phase 32 test counts or screenshots can
be reported yet.

## Implementation outcome (verified)

The plan below was executed through the safe foundation. Delivered:

- additive `Equipment` / `MaintenanceOrder` extensions and migration
  `M107_EquipmentIntelligence`;
- availability, eligibility, incident, downtime, maintenance, calibration,
  restriction and return-to-service services and APIs;
- Equipment Center frontend with registration, registry, detail, Workcells,
  maintenance/incident/calibration queues, derived availability calendar,
  usage non-claims and analytics;
- 412 unit tests, 696 integration tests, 10 architecture tests and 2 Phase 32
  browser E2E scenarios passing;
- migration applied to the isolated `DentalLabOs_Test_Mp26` from `M106` and to a
  fresh `DentalLabOs_Test_Mp32_E2E`;
- 24 real screenshots under this folder.

Not delivered because the authoritative source does not exist:

- actual equipment usage / utilization (Phase 31);
- equipment-grain Phase 30 allocation and revalidation;
- manufacturer specifications, approved maintenance intervals, calibration
  tolerances, telemetry, vendor integrations, capacity data, costs or
  qualification policy;
- typed Phase 29 consumer, QR labels, external provider portal, maintenance
  notification rules.

See `LIMITATIONS.md` for the precise list.
