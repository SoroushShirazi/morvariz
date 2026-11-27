# Phase 32 — Equipment integration

Status: **operational and tested (read-only eligibility).**

Phase 34 calls the authoritative `EquipmentCenterService.EvaluateEligibilityAsync`
for the first pending operation that records an `EquipmentId` and operation
`Type` as the operation code.

## Operational behavior

- Equipment Eligible → dimension Pass.
- Ineligible / Restricted / RequiresReview → Blocked or Warning according to the
  mapped decision (RequiresReview = Warning in Preparation, Blocked in Execution).
- Equipment lookup/permission failure → Unknown.
- No equipment requirement on a pending operation → NotApplicable.
- Applying an active operational restriction through Phase 32 changes readiness
  to Blocked (integration test; browser evidence covers the Quality-hold path).
- Planned schedule workcell is checked for active/branch compatibility.

## Ownership

Phase 34 never changes equipment status, restrictions, calibration, downtime,
maintenance or return-to-service. It does not claim a planned/selected equipment
is actual usage; actual equipment appears only from existing operation records.

## Not implemented

- No operation-attempt actual usage interval (Phase 31 absent).
- No equipment reservation command or schedule conflict report.
- No maintenance work-order integration in this slice.
