# Phase 32 — Equipment Intelligence Center: architecture

Status: **implemented and verified** against the repository baseline `b6277ad`
plus the Phase 32 additive migration `M107_EquipmentIntelligence`.

## 1. Domain ownership map

| Concern | Authoritative owner | Phase 32 role |
|---|---|---|
| Physical equipment identity and operational status | `Equipment` (`equipment.Equipment`) | Extended with branch, category, manufacturer, asset tag, lifecycle, criticality, vendor, warranty, calibration applicability, return-to-service policy |
| Maintenance orders | `MaintenanceOrder` (`equipment.MaintenanceOrders`) | Extended with kind, priority, policy source, assignee, actual start/complete, work performed, blocked reason, return-to-service requirement |
| Workcells and workcell↔equipment links | `Workcell`, `WorkcellEquipmentLink` | Reused; current assignment is still the explicit link table |
| Inventory stock, lots, quantities, valuation | `InventoryItem`, `StockLocation`, `StockMovement`, `Reservation` | Referenced only. No stock balance or movement is created by Phase 32 |
| Quality holds, inspections, NC/CAPA | Quality domain | Not modified. Quality restrictions on equipment are a separate record requiring `quality.override` to release |
| Documents and versions | `DigitalAsset` + existing asset links | Referenced by `CertificateAssetId` and existing equipment asset links; no new file store |
| Audit | `AuditRecorded` outbox + `IAuditWriter` | Every Phase 32 mutation writes an audit record using the existing convention |
| Production scheduling | Phase 30 `SchedulePlan` / `ScheduleAllocation` | Read-only resource contract. Phase 32 never creates, moves or approves a plan |
| Production execution / actual equipment usage | Phase 31 (not implemented) | Boundary only. No operation-attempt table or fake usage interval was created |

## 2. New domain records

All are in `src/DentalLab.Domain/Equipment/EquipmentIntelligence.cs` and map to
schema `equipment`.

| Entity | Purpose | Important invariant |
|---|---|---|
| `EquipmentLocationHistory` | Branch/Workcell/location changes with reason and actor | Current equipment columns remain current fact; history is append-only |
| `EquipmentCapability` | Explicit operation capability with mandatory source, approval and effective dates | A name or category never proves capability |
| `EquipmentIncident` | Reported symptom, severity, status, diagnosis, confirmed cause, resolution | Symptom and confirmed cause are separate fields |
| `EquipmentDowntimeInterval` | Authoritative downtime interval | Open intervals have `EndedAtUtc = null` and stay open until an authorized end action |
| `EquipmentDowntimeAdjustment` | Expected-end extension/correction history | Original expected end is never erased |
| `EquipmentCalibrationRecord` | Versioned calibration event, result, evidence reference, review | Only an approved, passing record with a future due date satisfies availability |
| `EquipmentRestriction` | Equipment-level restriction | Quality kind requires `quality.override` to release |
| `EquipmentReturnToServiceDecision` | Explicit production return decision | Separate from maintenance completion and quality approval |
| `EquipmentMaintenanceChecklistItem` | Recorded checklist line against a supplied procedure reference | Historical item rows are updated in place only before the order is closed; no generated procedure |
| `EquipmentMaintenancePart` | Reference to an existing `StockMovement` | Read-only reference; no stock deduction or parallel ledger |

## 3. Lifecycle and state models

### Equipment lifecycle

`Registered → Commissioned → Retired`

- Registration starts `Registered`.
- `CommissionAsync` records commissioned timestamp/actor and moves to `Commissioned`.
- Retiring requires no open downtime, open incident, open maintenance or active restriction.
- Retired is terminal for operational changes; history remains queryable.

### Operational status

Existing `Active / OutOfService / Retired` is retained as the operational
dimension. It is deliberately not overloaded with maintenance, calibration or
quality state.

### Availability

Single authoritative calculation:
`DentalLab.Application.Equipment.EquipmentAvailabilityCalculator`.

Inputs (all persisted facts, never inferred telemetry):

1. Operational status.
2. Administrative lifecycle.
3. Open downtime interval.
4. Active maintenance status (`InProgress`, `Blocked`, `AwaitingParts`,
   `AwaitingService`, `AwaitingReturnToService`) and overdue open preventive work.
5. Approved calibration records; latest approved result wins by
   `PerformedAtUtc` then `CreatedAtUtc`.
6. Active equipment restrictions.
7. Workcell assignment state.
8. Missing responsible branch (unknown data, not "available").
9. Open high/critical incidents (warning when downtime is not active).

Outputs: `Available`, `Restricted`, `Unavailable`, `RequiresReview`, plus
structured reasons (`code`, message, severity, source kind/id, since),
data-completeness and unknown-data list. This is the only availability
implementation used by registry, detail, overview and the Phase 30 contract.

### Maintenance work order

`Open → InProgress → Blocked/AwaitingParts/AwaitingService → InProgress → Done`

or, when return-to-service is required:
`… → AwaitingReturnToService → Done` after an authorized decision.

`Done` and `Cancelled` are terminal for normal edits. Completion does **not**
change equipment operational status. If return-to-service is required, the
equipment remains unavailable until a separate authorized decision passes all
checks.

### Incident

`New → Triaged → Assigned → Investigating → AwaitingParts/AwaitingService →
UnderVerification → Resolved → Closed`, with explicit reopen paths from
`Resolved/Closed/Cancelled`. Resolution/closure/cancellation require a note.
Downtime end is a separate action.

### Calibration

New records always start `ReviewStatus = Pending`. A reviewer with
`equipment.calibrate.approve` approves or rejects. Approval never changes
equipment status directly; availability recomputes from the approved record.
A failed/out-of-tolerance latest approved result blocks availability. Quality
holds are not auto-released.

### Return-to-service

Requires `equipment.return-to-service`. Approval checks:

- equipment commissioned;
- no open downtime;
- no active equipment restriction;
- no open critical incident;
- no blocking calibration reason;
- no inactive Workcell;
- work order (when supplied) completed and required checklist steps not
  pending/failed.

Approved/approved-with-restrictions sets equipment `Active`; rejected/requires
work/awaiting evidence records the decision without changing equipment state.

## 4. Security model

- Every query and mutation is organization-scoped in the application service.
- Branch-context memberships see equipment only in their own branch and cannot
  register equipment in another branch.
- Cross-organization ids return blind `not-found`.
- Workcell, incident, downtime, maintenance, calibration, asset and inventory
  references are re-checked against the same organization.
- Quality restriction release additionally requires `quality.override`.
- New permissions: `equipment.calibrate.approve`, `equipment.return-to-service`.
- Existing permissions reused: `equipment.read`, `equipment.manage`,
  `equipment.retire`, `maintenance.execute`, `downtime.record`.
- Frontend visibility is not authorization; every operation is rechecked by the
  endpoint policy and the application service.

## 5. Audit and events

- All Phase 32 mutations use the existing `AuditRecorded`/outbox audit writer.
- No custom Phase 29 event type or second event bus was introduced. The
  authoritative state changes are auditable today; a typed Phase 29 consumer
  contract remains pending (see `LIMITATIONS.md`).
- The existing outbox worker, retry policy and tenant filter are unchanged.

## 6. Integration boundaries

- **Phase 29**: equipment state is available through audit/outbox records and
  the overview endpoints; no Control Tower consumer was created.
- **Phase 30**: read-only typed resource endpoint is implemented; the existing
  scheduling engine remains Workcell-based. No plan mutation.
- **Phase 31**: no operation-attempt model exists. The UI explicitly says
  actual usage is not recorded. Planned Workcell allocations are shown as
  workcell-level facts only.
- **Phase 33**: maintenance parts reference existing inventory movements. No
  stock ledger, lot table or valuation system was duplicated.

## 7. Deliberate non-claims

- No manufacturer specifications, maintenance intervals, calibration
  tolerances, certificates, capacity, costs, vendor credentials, telemetry or
  qualifications were invented.
- No utilization percentage, predictive maintenance score, live machine status
  or automatic quality release exists.

## 8. State transition matrix (summary)

| Aggregate | Current | Target | Permission | Preconditions | Availability effect |
|---|---|---|---|---|---|
| Equipment lifecycle | Registered | Commissioned | equipment.manage | Not retired; actor/time recorded | Removes not-commissioned block |
| Equipment lifecycle | Commissioned | Retired | equipment.retire | No open downtime/incident/maintenance/restriction | Permanently unavailable |
| Operational status | Active | OutOfService | equipment.manage | Reason 3–1000 chars | Unavailable |
| Work order | Open | InProgress | maintenance.execute | Not Done/Cancelled | Active maintenance block |
| Work order | InProgress | Blocked/AwaitingParts/AwaitingService | maintenance.execute | Reason required | Unavailable |
| Work order | Blocked/AwaitingParts/AwaitingService | InProgress | maintenance.execute | Not closed | Unavailable |
| Work order | InProgress | AwaitingReturnToService | maintenance.execute | Work performed; required checklist complete; none failed | Unavailable until RTS |
| Work order | AwaitingReturnToService | Done | equipment.return-to-service | Authorized RTS approval passes checks | Removes maintenance block |
| Incident | New | Triaged/Assigned/Cancelled | downtime.record | Matrix + note where required | Incident warning/closure |
| Incident | Investigating | UnderVerification/Resolved/Cancelled | downtime.record | Matrix + note for resolve/cancel | Resolve removes/reduces warning |
| Incident | Resolved | Closed | downtime.record | Note required | No availability effect beyond closure |
| Downtime | none | Open | downtime.record | No other open interval; reason | Unavailable |
| Downtime | Open | Open (extended) | downtime.record | Reason; adjustment row | Unavailable; expected end updated |
| Downtime | Open | Ended | downtime.record | End >= start; note | Removes downtime block |
| Calibration | new | Pending | equipment.manage | Performer/result supplied; no invented limits | No effect until approved |
| Calibration | Pending | Approved/Rejected | equipment.calibrate.approve | Decision; rejection note | Approved pass may clear block; failed blocks |
| Capability | new | Approved/Unapproved | equipment.manage | Mandatory source; effective dates | Eligibility changes |
| Capability | Approved | Revoked/Expired | equipment.manage | Reason for expiry | Eligibility becomes ineligible/review |
| Restriction | new | Active | equipment.manage (+quality.override for Quality) | Reason | Unavailable |
| Restriction | Active | Released | equipment.manage (+quality.override for Quality) | Release note | Recomputed; other restrictions remain |
| Return-to-service | none | Approved/Restricted/Rejected/RequiresWork/AwaitingEvidence | equipment.return-to-service | Reason; approval checks | Approved sets Active; others unchanged |

Every transition writes an audit record after successful persistence. No
frontend control can bypass the service transition checks.
