# Phase 33 — Material traceability

## 1. Backward trace (lot → source)

Implemented by `GET /inventory-center/lots/{lotId}/trace/backward`.

Recorded chain:

```
InventoryLot
  ← ReceiptMovementId → StockMovement(Type=Receipt/Opening)
  → InitialLocationId → StockLocation
  → SupplierId (optional) → existing Procurement Supplier
  → PurchaseOrderId (optional) → existing Procurement PurchaseOrder
  → SupplierLot / ManufacturerLot (only when the operator supplied them)
```

The response includes the receipt movements and explicit completeness notes:

- supplier lot missing
- manufacturer lot missing
- no receipt movement linked

A missing link is never rendered as a verified source.

## 2. Forward trace (lot → downstream)

Implemented by `GET /inventory-center/lots/{lotId}/trace/forward`.

Recorded chain:

```
InventoryLot
  → all StockMovements with LotId (receipt, reserve, release, issue,
    return, transfer out/in, adjustments)
  → MaterialIssue (explicit LotId)
  → MaterialIssueTransaction (consumption, return, waste)
  → CaseId / TaskId when the issue recorded them
```

Reservations appear as `Reserve`/`Release` movement markers and as reserved
quantity. They are explicitly not treated as issue or consumption. A reservation
whose movement is missing (legacy) does not invent an issue.

## 3. Quantity conservation

Derived quantities use only posted movements:

```
lot on-hand        = Σ physical movement quantity for LotId
lot reserved       = Σ Active reservation remaining for LotId
lot available      = max(0, on-hand − reserved) when eligible, else 0
issued             = Σ MaterialIssue.Quantity
consumed           = Σ MaterialIssueTransaction(Consumption)
returned           = Σ MaterialIssueTransaction(ReturnToStock/ReturnToQuarantine)
wasted             = Σ MaterialIssueTransaction(Waste)
remaining custody  = issued − consumed − returned − wasted
```

Constraints enforced by the service:

- disposition ≤ remaining custody
- issue ≤ reservation remaining when a reservation is used
- issue ≤ available stock when no reservation is used
- return-to-stock requires an eligible lot and non-quarantine destination
- quarantine return requires quality authority and creates a hold

Transfer posts matched `TransferOut`/`TransferIn` rows in one serializable
transaction, so total organization stock is preserved.

No mass-balance or process-loss formula is invented. Where transformation data
does not exist, only the known quantities are reported.

## 4. Genealogy

Implemented genealogy links:

- supplier/manufacturer lot strings → internal lot
- receipt movement → internal lot
- internal lot → all movements
- internal lot → issue → case/task
- internal lot → quality hold

Not implemented: parent/child lot split, merge/blend genealogy, finished-product
genealogy from material consumption, operation-attempt links. `LotSplitOut` and
`LotSplitIn` movement types exist only as reserved enum values and are not
exposed.

## 5. Recall impact

Implemented by `GET /inventory-center/lots/{lotId}/impact`.

The read model returns:

- current on-hand and reserved
- issued, consumed, returned, wasted (disposal always 0 — no disposal workflow)
- locations with on-hand/reserved/available
- material issues with transactions
- affected case ids/numbers and task ids when recorded
- active quality hold ids
- completeness notes

It never claims that a finished case/product is affected without an actual
consumption/issue reference. Quality disposition and product decisions remain
outside inventory authority. A recall case entity, containment workflow and
closure workflow are not implemented.

## 6. Completeness semantics

| Situation | Reported as |
|---|---|
| Supplier lot present | verified supplier-lot provenance |
| Supplier lot absent | missing; never inferred from internal lot |
| Manufacturer lot absent | missing; never inferred |
| Receipt movement present | source movement linked |
| Legacy free-text lot only | legacy/unverified, not counted as lot stock |
| Reservation exists | reserved quantity; not consumption |
| Issue exists without disposition | custody out; not consumption |
| Consumption exists | actual consumption, source `Manual` |
| Case/task absent | unknown downstream reference |
| Quality hold active | blocked; reservations must be revalidated |

## 7. Verified scenarios

Integration tests (`SmartInventoryTests`) verify:

1. Receipt → awaiting inspection → issue blocked → accept → issue → partial
   consumption → partial return → waste → issue closed → on-hand 7 → forward and
   backward trace.
2. Quarantine creates a quality hold, availability 0, issue conflict; Quality
   release + lot release restores availability.
3. Box→pc conversion yields 200 pc base stock; incompatible dimension rejected.
4. Reservation fulfilled by issue; `Fulfilled` status; issue remaining custody
   stays 6 until actual consumption; lot on-hand 4 after consumption.
5. Cross-tenant lot read/issue rejected; tenant B lot list empty.

Browser E2E (`frontend/e2e/mp33-evidence.spec.ts`) verifies the same lifecycle
through the real UI, including recall impact and Persian RTL screens, plus
tenant isolation/unauthenticated access.
