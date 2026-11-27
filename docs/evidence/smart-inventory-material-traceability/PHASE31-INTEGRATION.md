# Phase 31 integration — Digital Manufacturing Traveler

Status: **blocked by missing Traveler domain.** Phase 31 is not implemented in
the repository. Phase 33 therefore records actual consumption only through an
authorized manual workflow and labels the source `Manual`.

## Current contract

`POST /inventory-center/issues` creates physical custody for an optional
`caseId`/`taskId`. `POST /inventory-center/issues/{id}/consumption` records
actual consumption against that issue.

`MaterialIssueTransaction.Source` is currently always `Manual`. The product does
not claim that consumption came from an operation attempt, Traveler version,
operator scan, machine signal or equipment telemetry.

## Future Traveler contract

When an authoritative operation attempt exists, it may call:

```jsonc
{
  "caseId": "guid", "taskId": "guid",
  "operationId": "guid", "operationAttemptId": "guid",
  "travelerVersionId": "guid",
  "itemId": "guid", "lotId": "guid",
  "quantity": 2.5, "unit": "pc",
  "issuedMaterialId": "guid",
  "source": "TravelerOperationAttempt",
  "actorMembershipId": "guid", "occurredAtUtc": "…",
  "evidenceAssetIds": ["guid"],
  "opKey": "traveler-attempt-…:consume"
}
```

Required semantics:

- the attempt must be persisted before consumption is recorded
- a retried attempt must not duplicate consumption (idempotency key)
- remaining issued material must be returned or retained with an explicit
  disposition
- actual consumption must never be inferred from `ProductionOperation.EquipmentId`
  or from a reservation
- Phase 33 remains the stock owner; the Traveler never writes a balance

No attempt/operation model, traveler version, operator evidence or machine
signal exists, so no such fields were invented.
