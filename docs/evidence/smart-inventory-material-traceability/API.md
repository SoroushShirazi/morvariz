# Phase 33 — API contract

Base: `/api/v1`. All routes require a bearer token and resolve tenant from the
server-side membership context. Every `{orgId}` route rejects a context whose
`OrgId` differs. Errors use the existing problem+json factory with stable codes
(`validation`, `conflict`, `not-found`, `forbidden`, `authentication-failed`).

## Smart Inventory routes

Group: `/api/v1/orgs/{orgId}/inventory-center`

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/overview` | `inventory.read` | Derived inventory overview |
| GET | `/shortages` | `inventory.read` | Items below reorder threshold with derived availability |
| GET | `/lots` | `inventory.read` | Paged lot search |
| GET | `/lots/{lotId}` | `inventory.read` | Lot detail + location positions |
| POST | `/lots/receive` | `inventory.receive` | Receive stock and create/update a lot |
| POST | `/lots/{lotId}/accept` | `quality.inspect` | Accept/awaiting-inspection lot |
| POST | `/lots/{lotId}/reject` | `quality.inspect` | Reject a lot with reason |
| POST | `/lots/{lotId}/quarantine` | `quality.inspect` | Quarantine + create quality hold |
| POST | `/lots/{lotId}/release` | `quality.override` | Release lot after hold release |
| GET | `/lots/{lotId}/trace/forward` | `inventory.read` | Downstream movements/issues |
| GET | `/lots/{lotId}/trace/backward` | `inventory.read` | Receipt/provenance history |
| GET | `/lots/{lotId}/impact` | `inventory.read` | Recall-impact read model |
| GET | `/items/{itemId}/conversions` | `inventory.read` | List item conversions |
| POST | `/items/{itemId}/conversions` | `inventory.item.manage` | Create approved/draft conversion |
| GET | `/locations/tree` | `inventory.read` | Location list/hierarchy projection |
| POST | `/locations` | `inventory.item.manage` | Create hierarchy location |
| GET | `/issues` | `inventory.read` | Paged material issues |
| GET | `/issues/{issueId}` | `inventory.read` | Issue + disposition transactions |
| POST | `/issues` | `inventory.consume` | Physically issue stock |
| POST | `/issues/{issueId}/consumption` | `inventory.consume` | Record actual consumption |
| POST | `/issues/{issueId}/return` | `inventory.consume` | Return to stock/quarantine |
| POST | `/issues/{issueId}/waste` | `inventory.consume` | Record waste |
| GET | `/counts` | `inventory.read` | Paged cycle-count sessions |
| GET | `/counts/{countId}` | `inventory.read` | Count session and lines |
| POST | `/counts` | `inventory.count.perform` | Snapshot a location/item/lot count |
| POST | `/counts/{countId}/start` | `inventory.count.perform` | Draft → Counting |
| POST | `/counts/{countId}/lines/{lineId}/record` | `inventory.count.perform` | Record one counted line |
| POST | `/counts/{countId}/submit` | `inventory.count.perform` | Counting → Review (all lines counted) |
| POST | `/counts/{countId}/approve` | `inventory.count.approve` | Review → Completed; posts Adjust movements |
| POST | `/counts/{countId}/cancel` | `inventory.count.perform` | Cancel before completion |
| POST | `/lots/{lotId}/dispose` | `inventory.adjust` | Authorized disposal; posts Waste |
| GET | `/lots/{lotId}/disposals` | `inventory.read` | Disposal history for a lot |

### Query parameters

- `GET /lots`: `itemId`, `status` (enum name), `q` (lot/supplier/manufacturer
  lot contains), `expiringOnly=true` (expiry ≤ today+30), `page` (default 1),
  `pageSize` (1–200, default 50).
- `GET /issues`: `itemId`, `lotId`, `caseId`, `taskId`, `status`, `page`,
  `pageSize` (1–200, default 50).

### Request bodies

```jsonc
// POST /lots/receive
{
  "itemId": "guid", "locationId": "guid",
  "quantity": 2, "unit": "box",          // entered unit; converted to base
  "lotNumber": "LOT-1",                  // required for lot-tracked items
  "supplierLot": "SUP-1", "manufacturerLot": "MFG-1",
  "supplierId": null, "purchaseOrderId": null,
  "manufactureDate": "2026-01-01", "expiryDate": "2027-01-01",
  "unitCost": 12.5, "currency": "USD",
  "reference": "RECEIPT-1", "notes": "…", "opKey": "idempotency-key"
}

// POST /lots/{id}/accept        { "note": "optional" }
// POST /lots/{id}/reject        { "reason": "3-1000 chars" }
// POST /lots/{id}/quarantine    { "reason": "3-1000 chars" }
// POST /lots/{id}/release       { "note": "3-1000 chars" }

// POST /items/{itemId}/conversions
{
  "fromUnit": "box", "toUnit": "pc", "factor": 100,
  "effectiveFrom": "2026-11-09", "effectiveTo": null,
  "note": "Supplier box of 100", "approved": true
}

// POST /locations
{
  "name": "Shelf A", "code": "SHELF-A", "branchId": null,
  "parentLocationId": null, "locationType": "Shelf", "isQuarantine": false
}

// POST /issues
{
  "itemId": "guid", "locationId": "guid", "quantity": 50, "unit": "pc",
  "lotId": "guid|null", "caseId": null, "taskId": null,
  "reservationId": null, "reference": "ISSUE-1", "notes": null,
  "opKey": "idempotency-key"
}

// POST /issues/{id}/consumption { "quantity": 30, "unit": "pc", "reason": "…", "note": null, "opKey": null }
// POST /issues/{id}/return      { "quantity": 10, "unit": "pc", "kind": "ReturnToStock|ReturnToQuarantine",
//                                 "destinationLocationId": "guid", "reason": "…", "note": null, "opKey": null }
// POST /issues/{id}/waste       { "quantity": 10, "unit": "pc", "reason": "…", "note": null, "opKey": null }

// POST /counts
{
  "locationId": "guid", "itemId": null, "lotId": null,
  "blindCount": false, "notes": "Monthly cycle count"
}
// POST /counts/{countId}/lines/{lineId}/record
{ "countedQuantity": 8, "reason": "Two units missing" }
// POST /counts/{countId}/approve { "note": "Reviewed by supervisor" }
// POST /counts/{countId}/cancel  { "reason": "Wrong location" }

// POST /lots/{lotId}/dispose
{
  "locationId": "guid", "quantity": 5, "unit": "pc",
  "reason": "Damaged during handling", "processReference": "PROC-1",
  "notes": "Sealed package broken", "opKey": "dispose-1"
}
```

Disposal rules:

- Requires `inventory.adjust`; reason 3–1000 characters.
- Quantity is converted to the item base unit using the same approved
  conversion rules and cannot exceed unreserved on-hand for that lot/location.
- Posts one negative `Waste` movement and one `InventoryDisposal` record with
  the movement link. `opKey` prevents duplicate posting.
- Partial disposal keeps the lot usable; full disposal of total lot on-hand sets
  lot status `Disposed`. Reserved stock is never silently consumed.

Count rules:

- A count always targets one active location; optional `itemId`/`lotId`
  narrow the scope.
- The snapshot contains non-zero physical ledger quantities at creation time.
- Blind counts hide `expectedQuantity` and `variance` in every read until the
  session is submitted for review.
- Submission requires every line to be counted.
- Approval requires `inventory.count.approve`, revalidates current on-hand
  against the snapshot, and returns `conflict` if stock moved (no adjustment is
  posted). For every non-zero variance it posts exactly one `Adjust` movement
  with `OpKey = count-line-{lineId}` and links it on the line.
- A completed or cancelled count cannot be modified.

### Validation highlights

- Quantity must be > 0; disposition quantity ≤ issue remaining.
- Units must be supported; non-base units require an approved effective
  conversion. Conversion result must fit 4 decimal places.
- Conversion one side must equal the item base unit; dimensions must match.
- Lot number ≤ 50; supplier/manufacturer lot ≤ 50; notes ≤ 1000; reference ≤ 100;
  opKey ≤ 100.
- Expiry cannot be in the past at receipt; manufacture date ≤ expiry.
- `RequiresExpiry` items require an expiry date.
- `unitCost` and `currency` must travel together; currency is 3 chars.
- Supplier/PO references must belong to the same tenant; a PO must match its
  supplier.
- A reservation used for an issue must be Active, belong to the caller, match
  item/location/lot/case/task, and cover the issued quantity.
- A lot must be Accepted, unexpired, satisfy item expiry policy and have no
  active quality hold before issue/reservation/transfer/return-to-stock.
- Quarantine return requires `quality.inspect`; normal restock cannot target a
  quarantine location.

### Idempotency

`opKey` is optional on receive, issue and dispositions. Unique filtered indexes
enforce one record per `(OrgId, OpKey)`. Replays return the existing record;
they never post a second movement. Receiving a replay returns the existing lot
and movement id.

### Concurrency

Issue creation and issue dispositions run inside serializable transactions.
Reservation and issue rows carry rowversion tokens. Losers receive `conflict`
and must re-read availability.

## Changes to existing inventory routes

| Route | Change |
|---|---|
| `POST /orgs/{orgId}/inventory/items` | Accepts `barcode`, `trackingMode` (`None`/`Lot`), `requiresExpiry`, `requiresInspection`, `itemStatus`; barcode unique per org when present |
| `POST /orgs/{orgId}/inventory/receipts` | Rejects lot-tracked receipts without lot; creates/validates lot master; enforces expiry policy; blocks restricted lots |
| `POST /orgs/{orgId}/inventory/reservations` | Requires an eligible lot for lot-tracked items; stores `LotId` |
| `POST /orgs/{orgId}/inventory/transfers` | Requires a lot for lot-tracked items and enforces lot eligibility |
| `POST /orgs/{orgId}/inventory/consume-direct` | Accepts optional `lotId`; lot-tracked items require it; availability checked at lot grain |
| `POST /orgs/{orgId}/quality/holds` | Accepts `scopeKind = InventoryLot` |
| `POST /quality/holds/{id}/release` | Existing `quality.override` release used before lot release |

## Response shapes

Response DTOs are application read records; persistence entities are never
returned. Quantities are decimals in the item base unit. Dates are ISO
`yyyy-MM-dd`; timestamps are ISO 8601 UTC. See
`src/DentalLab.Application/Inventory/InventoryIntelligenceDetails.cs`.
