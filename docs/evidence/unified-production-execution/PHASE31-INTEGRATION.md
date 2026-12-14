# Phase 31 — Digital Manufacturing Traveler integration

Status: **blocked; Traveler domain is not present.**

Verified: no Traveler release, instruction-version snapshot, operation-attempt,
pause/resume, handoff or rework-history domain was found. The existing
`ProductionOperation` is a lightweight recorded operation (type/status/equipment/
operator/start/complete/movement), not a full Traveler attempt model.

## Phase 34 behavior

- Preparation readiness marks Traveler as `NotApplicable` with a warning.
- Execution readiness marks Traveler as `Unknown`; execution readiness cannot
  become Ready.
- The workspace shows existing `ProductionOperation` rows and their linked
  inventory movements, without inventing attempts or rework.

## Required future contract

- Traveler identity and release state.
- Pinned instruction/checklist version.
- Operation attempt identity and attempt number.
- Pause/resume/failure/retry with real timestamps.
- Operator and evidence references.
- Handoff request/accept/reject.
- Material consumption and actual equipment-use references per attempt.

Phase 34 must not create a shadow Traveler.
