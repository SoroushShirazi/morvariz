# Phase 32 — limitations and policy dependencies

This file records what is intentionally not implemented or cannot be claimed.
Nothing below was replaced by invented data.

## Missing source policy / data

- **Manufacturer specifications and model data**: no manufacturer database or
  API is configured. Manufacturer/model are free-text master data only.
- **Approved maintenance intervals**: no authoritative interval source exists.
  Preventive work requires the user to supply a policy source; no interval is
  generated.
- **Calibration limits, tolerances, uncertainty and intervals**: no approved
  metrology policy exists. The product records provider-supplied results and
  due dates; it does not calculate compliance.
- **Technical procedures/checklists**: no approved procedure library exists.
  Checklist instructions and procedure references are user/provider supplied.
- **Vendor/service-provider integration**: no vendor credentials, portal or
  dispatch integration exists.
- **Telemetry/machine monitoring**: no device, protocol, gateway or credential
  exists. There is no live machine status, sensor reading, predictive score or
  automatic condition trigger.
- **Equipment capacity**: no approved capacity source exists. No capacity,
  throughput or utilization percentage is displayed.
- **Costs/financial records**: no maintenance cost, labor cost or ROI is
  calculated.
- **Qualification policy**: the platform has existing training requirements and
  equipment authorizations, but Phase 32 does not invent mandatory
  qualifications. It consults them only when an explicit mandatory training
  requirement exists.
- **Approval policy for return-to-service**: the repository has no per-category
  policy engine. The explicit equipment/order flag controls whether completion
  moves to `AwaitingReturnToService`; the authorized decision checks fixed safe
  prerequisites.

## Phase dependencies

- **Phase 31**: no Digital Manufacturing Traveler or operation-attempt model.
  Actual equipment usage cannot be recorded. No usage ledger was fabricated.
- **Phase 29**: no typed Control Tower consumer was added. Equipment changes are
  audited through the existing outbox; the future consumer contract is not
  claimed as implemented.
- **Phase 30**: the scheduler remains Workcell-based. The resource contract is
  read-only and does not mutate plans. Equipment-grain allocation must be added
  by Phase 30.
- **Phase 33**: maintenance parts reference existing movements only. There is no
  maintenance-specific issue/return command, spare-part compatibility catalog
  or supplier lead-time integration.

## Functional gaps discovered and left explicit

- Availability calendar is a derived 28-day interval grid from downtime,
  maintenance, approved calibration due dates and planned Workcell allocations.
  It is not a shift/working-hours calendar and does not compute minute capacity.
- The UI does not implement equipment master-data profile editing beyond the
  API (commission/assign/relocate actions are present). Registration and the
  service-side update endpoint exist; a full edit form is not yet surfaced.
- Checklist recording supports user-supplied procedure references, not approved
  versioned procedure templates.
- Calibration certificate evidence can reference an organization asset id, but
  the Equipment Center does not embed a certificate viewer; the existing asset
  library remains the document surface.
- External service-provider scoped access is not implemented.
- QR label generation/scanning is not implemented.
- Notification recipient rules for equipment events are not implemented; the
  existing audit/outbox records state changes.
- No concurrency-specific UI reconciliation dialog exists; the server returns a
  `409` and the page must be refreshed.
- No bulk destructive actions, force retirement, or inspection auto-approval
  paths exist.
- Permission-denied screenshots were not captured; service and API integration
  tests cover authorization.
- The two new permissions (`equipment.calibrate.approve`,
  `equipment.return-to-service`) must be granted explicitly to non-owner roles by
  an administrator. Existing custom roles are not silently widened.
- Workcell capacity is not claimed; only equipment assignment counts are shown.

## Database / environment

- `DentalLabOs_Dev` remains at `M103_UniqueEmail` and was not migrated.
- Phase 32 migration was applied to `DentalLabOs_Test_Mp26` (from `M106`) and a
  fresh isolated `DentalLabOs_Test_Mp32_E2E` database.
- Production databases were not identified or touched.
