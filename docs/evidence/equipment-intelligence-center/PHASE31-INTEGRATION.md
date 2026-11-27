# Phase 31 integration — Digital Manufacturing Traveler boundary

Status: **Phase 31 is not implemented in this repository.** No traveler,
operation-attempt, handoff or actual equipment-usage table exists. Phase 32
does not create one.

## Verified current production model

- `ProductionTask` remains the execution unit.
- `ProductionOperation` records operation start/complete timestamps and has an
  `EquipmentId` display reference.
- No operation-attempt identity, actual equipment usage start/end, operator
  attempt linkage or equipment eligibility snapshot exists.

## What Phase 32 provides now

- Equipment identity and current availability.
- Capability records with approval/source/effective dates.
- Typed eligibility decisions with reasons and the equipment rowversion.
- Maintenance, incident, downtime and return-to-service history.

## Future contract (planned, not implemented)

A future Traveler attempt should be able to reference:

- `EquipmentId`
- `ProductionTaskId`
- `ProductionOperationId`
- `OperationAttemptId`
- tenant, branch, Workcell
- operator membership
- actual usage start/end
- usage status
- eligibility decision and equipment state at execution time

Phase 32 intentionally has no `EquipmentUsageRecord`. Actual utilization is
therefore not displayed. The UI explicitly states that actual usage is not
recorded.

## Historical eligibility

Future execution should persist the eligibility decision and relevant
capability/policy version at attempt time. Recomputing historical eligibility
from today's configuration would be misleading and is not done.

## Migration implications

When Phase 31 introduces an operation-attempt model, Phase 32 can add an
optional `OperationAttemptId` reference to a new usage record. It must not
duplicate the Traveler attempt table or reinterpret
`ProductionOperation.EquipmentId` as a usage interval.
