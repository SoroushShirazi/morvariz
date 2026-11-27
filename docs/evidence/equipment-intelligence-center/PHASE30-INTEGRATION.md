# Phase 30 integration — equipment resource contract

Status: **read-only contract implemented and tested; scheduling engine unchanged.**
No plan, version, allocation, approval or publication is created or mutated by
Phase 32.

## Implemented endpoint

`GET /api/v1/orgs/{orgId}/equipment-center/scheduling-resources?branchId=`

Requires `equipment.read` and `scheduling.read`.

Each item contains:

- equipment id, name, serial, branch;
- availability state, summary, structured reasons and data completeness;
- current Workcell names;
- approved capabilities with source and effective dates;
- calibration applicability and latest approved due date;
- equipment rowversion;
- query timestamp.

The response also includes contract notes stating that Phase 30 currently
schedules Workcells, not individual equipment items, and that callers must
revalidate before committing a new allocation.

## Availability contract

The calculation is the single `EquipmentAvailabilityCalculator` used by the
Equipment Center UI. There is no second scheduling-only availability function.
Blocking reasons include open downtime, active maintenance, awaiting
return-to-service, active restrictions, calibration failure/expiry/missing,
inactive Workcell and retired/not-commissioned equipment.

## Revalidation behavior

The endpoint can be queried again at any time using the returned
`equipmentRowVersion` and `queriedAtUtc` as the caller's freshness reference.
Phase 32 does not mark or mutate a schedule allocation; that responsibility
remains with Phase 30.

## Stale plan behavior

- Phase 32 can identify current constraint changes and return them through the
  resource contract.
- No automatic plan rewrite exists.
- No allocation conflict is persisted by Phase 32.
- The UI labels Phase 30 Workcell allocations as workcell-level facts, not
  equipment reservations or actual usage.

## Known gaps

- Phase 30 allocations are keyed by `WorkcellId`; there is no equipment-id
  allocation field. Equipment-specific allocation/revalidation must be added by
  Phase 30, not fabricated here.
- There is no working-hours/shift calendar per equipment. Availability is
  current-state and interval-based, not a minute-level capacity calendar.
- No equipment capacity or throughput source exists, so no capacity number is
  exposed.
