# Phase 32 — Equipment Intelligence Center: API contract

Base path: `/api/v1/orgs/{orgId}/equipment-center`.
All routes require authentication. Every response is tenant-scoped; a
cross-organization id is a blind `404`. Branch-context members are limited to
their branch. DTOs are explicit allowlists; no EF entity is bound.

## Read endpoints

| Method | Route | Permission | Notes |
|---|---|---|---|
| GET | `/` | `equipment.read` | Overview metrics, availability distribution, data limitations |
| GET | `/registry?q=&branchId=&category=&status=&lifecycle=&availability=&page=&pageSize=` | `equipment.read` | Server-side filters + bounded availability filtering; max page size 100 |
| GET | `/equipment/{equipmentId}` | `equipment.read` | Detail workspace: availability reasons, capabilities, incidents, downtime, maintenance, calibration, restrictions, RTS decisions, location history, planned Workcell allocations, checklist/parts |
| GET | `/equipment/{equipmentId}/eligibility?operation=&operatorMembershipId=` | `equipment.read` | Typed decision: Eligible / Ineligible / Restricted / Unknown / RequiresReview |
| GET | `/scheduling-resources?branchId=` | `equipment.read` + `scheduling.read` | Read-only Phase 30 contract; availability, capabilities, workcells, calibration state, rowversion |
| GET | `/work-orders?status=&assignedToMe=` | `equipment.read` | Org-wide maintenance queue, max 300 rows |
| GET | `/incidents?status=&severity=` | `equipment.read` | Incident inbox, max 300 rows |
| GET | `/calibrations?reviewStatus=&result=` | `equipment.read` | Calibration review queue, max 300 rows |

## Registry and lifecycle

| Method | Route | Permission | Validation / behavior |
|---|---|---|---|
| POST | `/equipment` | `equipment.manage` | Name 1–200, serial 1–100 unique per org, asset tag unique when supplied, active branch, explicit criticality/calibration applicability. Starts `Registered` |
| PUT | `/equipment/{equipmentId}` | `equipment.manage` | Master-data update; retired equipment rejected; no silent commissioning |
| POST | `/equipment/{equipmentId}/commission` | `equipment.manage` | Registered → Commissioned; records actor/time |
| POST | `/equipment/{equipmentId}/workcell` | `equipment.manage` | Exclusive current Workcell assignment; reason required; active downtime/maintenance/restriction blocks |
| POST | `/equipment/{equipmentId}/relocate` | `equipment.manage` | Branch/location + reason; active downtime/maintenance/restriction blocks; location history |
| POST | `/equipment/{equipmentId}/retire` | `equipment.retire` | Reason required; blocks on open downtime, incident, maintenance or restriction |

## Capability and eligibility

| Method | Route | Permission | Notes |
|---|---|---|---|
| POST | `/equipment/{equipmentId}/capabilities` | `equipment.manage` | Operation code + mandatory authoritative source + effective dates; approval optional at creation |
| POST | `/capabilities/{capabilityId}/approval` | `equipment.manage` | Approve/revoke; audited |
| POST | `/capabilities/{capabilityId}/expire` | `equipment.manage` | Sets effective-to with reason |

## Incidents and downtime

| Method | Route | Permission | Notes |
|---|---|---|---|
| POST | `/equipment/{equipmentId}/incidents` | `downtime.record` | Symptom 2–80, description 5–4000, severity, optional detected time, optional downtime start with expected end |
| POST | `/incidents/{incidentId}/status` | `downtime.record` | Enforced state matrix; note required for resolve/close/cancel |
| POST | `/incidents/{incidentId}/assign` | `downtime.record` | Member must belong to the organization |
| POST | `/incidents/{incidentId}/diagnosis` | `downtime.record` | Diagnosis is not a confirmed cause |
| POST | `/incidents/{incidentId}/cause` | `downtime.record` | Confirmed cause records actor/time |
| POST | `/equipment/{equipmentId}/downtime` | `downtime.record` | One open interval per equipment; start source Detected/Reported/Manual; earlier timestamps allowed with source |
| POST | `/downtime/{downtimeId}/extend` | `downtime.record` | Open interval only; records immutable adjustment row |
| POST | `/downtime/{downtimeId}/end` | `downtime.record` | End ≥ start, not future; note required; does not change equipment status |

## Maintenance

| Method | Route | Permission | Notes |
|---|---|---|---|
| POST | `/equipment/{equipmentId}/work-orders` | `equipment.manage` | Preventive requires explicit `policySource`; kind/priority explicit |
| POST | `/work-orders/{orderId}/assign` | `maintenance.execute` | Assignee must be an org member |
| POST | `/work-orders/{orderId}/start` | `maintenance.execute` | Open/blocked/awaiting → InProgress |
| POST | `/work-orders/{orderId}/block` | `maintenance.execute` | Status Blocked/AwaitingParts/AwaitingService + reason |
| POST | `/work-orders/{orderId}/complete` | `maintenance.execute` | Work performed 3–4000; required checklist must be complete and not failed; returns AwaitingReturnToService when required |
| POST | `/work-orders/{orderId}/checklist` | `maintenance.execute` | Instruction + procedure reference are user/provider supplied |
| POST | `/checklist/{checklistItemId}/result` | `maintenance.execute` | Completed/NotApplicable/Failed/RequiresAttention; observation required for the last three |
| POST | `/work-orders/{orderId}/parts` | `maintenance.execute` + `inventory.read` | References an existing Consume/Waste movement with matching item/unit/lot; duplicate movement rejected; no stock mutation |

## Calibration and restrictions

| Method | Route | Permission | Notes |
|---|---|---|---|
| POST | `/equipment/{equipmentId}/calibrations` | `equipment.manage` | Record starts Pending; evidence is a certificate reference and/or org asset id; no invented tolerances |
| POST | `/calibrations/{calibrationId}/review` | `equipment.calibrate.approve` | Approved/Rejected; rejection note required; approval does not change equipment status |
| POST | `/equipment/{equipmentId}/restrictions` | `equipment.manage` | Quality kind additionally requires `quality.override` |
| POST | `/restrictions/{restrictionId}/release` | `equipment.manage` | Quality kind additionally requires `quality.override` |

## Return to service

| Method | Route | Permission | Notes |
|---|---|---|---|
| POST | `/equipment/{equipmentId}/return-to-service` | `equipment.return-to-service` | Outcome: Approved / ApprovedWithRestrictions / Rejected / RequiresWork / AwaitingEvidence. Approval checks commissioning, downtime, restrictions, critical incidents, calibration, Workcell and checklist. Approved work order becomes Done; equipment becomes Active |

## Error behavior

- Validation: existing problem+json validation contract, field messages.
- Forbidden: `403` with stable `forbidden` code.
- Cross-tenant/out-of-branch: `404` with no existence disclosure.
- Concurrency: `409` if a persisted row version conflicts.
- No unbounded list: registry max 100 per page; queues max 300.
