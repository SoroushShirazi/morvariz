# Phase 32 — Equipment Intelligence Center: operations guide

## Register equipment

1. Open **Equipment Center → Equipment registry → Register equipment**.
2. Enter identity fields (name and serial are required).
3. Select branch, location, criticality, vendor and warranty if known.
4. Set calibration applicability explicitly.
5. Register. The item starts in `Registered` and is **not** production-ready.
6. Open the item and complete commissioning with a note. Commissioning records
   actor/time; it does not create calibration or quality approval.

## Assign Workcell / relocate

- **Assign Workcell**: reason required; replaces the current Workcell link and
  writes location history. Blocked by open downtime, active maintenance or an
  active restriction.
- **Relocate**: select branch/location and give a reason. Cross-branch moves
  remove Workcell links that are incompatible with the new branch.
- Historical location rows are never rewritten.

## Report a breakdown and manage downtime

1. Open the equipment detail and expand **Report incident**.
2. Enter symptom category, observed description, severity and optionally a
   detected time.
3. Leave **Start downtime** checked to create the downtime interval, and set an
   expected return if known.
4. End downtime with an authorized note when service is restored. Expected end
   can be extended; each extension is preserved as an adjustment row.
5. Move the incident through Triage → Investigate → Resolve → Close. Confirm a
   cause separately from the reported symptom.

Ending downtime does not automatically change operational status or approve
return to service.

## Maintenance

- Create a work order with kind and priority. Preventive work requires an
  explicit **policy source**.
- Assign an organization member, start work, block with a reason, or complete
  work.
- Required checklist steps must be recorded. A failed required step blocks
  completion.
- Parts are referenced from existing inventory `Consume`/`Waste` movements. The
  page does not post stock.
- If return-to-service is required, completion moves the order to
  `AwaitingReturnToService`.

## Calibration

- Record a calibration with provider/performer, result, certificate reference,
  dates and only actual measurements.
- New records are `Pending`. A reviewer with `equipment.calibrate.approve`
  approves or rejects.
- Only the latest approved result by performed time (then creation time) affects
  availability.
- A failed/out-of-tolerance approved result blocks availability. It does not
  release a quality hold or approve product quality.

## Restrictions and return to service

- Apply restrictions with kind and reason. Quality restrictions require
  `quality.override` to release.
- A return-to-service decision requires `equipment.return-to-service` and checks
  commissioning, downtime, restrictions, critical incidents, calibration,
  Workcell state and checklist completion.
- A rejected/requires-work decision does not change equipment status.

## Availability interpretation

Availability is a data-derived operating state. It is not a certification.
Check the reasons list:

- blocking reasons mean unavailable;
- warnings mean restricted (for example overdue preventive maintenance or a
  calibration due soon);
- unknown data means requires review.

When data is missing (branch, calibration due date, Workcell), the UI says so
instead of displaying available.

## Analytics interpretation

Counts are computed from persisted records. No capacity or utilization
percentage is produced because the repository has no approved capacity source
or actual usage ledger. Workcell-level Phase 30 allocations are not equipment
reservations.

## Migration / environment

- Phase 32 migration: `M107_EquipmentIntelligence`.
- Apply only to a verified isolated/test database.
- The development database was not migrated.
- If a database is behind `M106`, apply migrations in order and do not drop or
  recreate the database.

## Failed background events

Phase 32 did not add a second event bus or worker. Use the existing outbox
operations/diagnostics. Audit records remain the authoritative trail for Phase
32 actions.
