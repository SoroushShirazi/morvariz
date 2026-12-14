# Phase 33 — Inventory operations guide

All actions are tenant-scoped. Use only authorized accounts; every mutation is
audited. The UI route is `/org/{orgId}/inventory-center`; the legacy
`/org/{orgId}/inventory` page remains for older workflows.

## 1. Create a material

1. Open **Material catalog** → **New material**.
2. Enter SKU, name, category and base unit.
3. Choose tracking mode:
   - `None` — bulk/non-lot material.
   - `Lot` — lot-tracked material.
4. For lot-tracked material, enable **Requires inspection** and/or
   **Requires expiry** only when the organization's policy requires it.
5. Optionally set barcode, supplier, manufacturer, product code and reorder
   threshold.
6. Save. SKU and barcode must be unique per organization.

Deactivating an item blocks new stock operations. It does not delete historical
movements, lots or issues.

## 2. Configure a unit conversion

1. In the catalog row, choose **Unit conversions**.
2. Enter from-unit, to-unit, factor and effective date.
3. One side must equal the item base unit. Example: 1 box = 100 pc.
4. Save. Only approved conversions are applied.
5. Historical movements keep their original `EnteredQuantity`, `EnteredUnit` and
   `ConversionId`; changing a factor never rewrites them.

## 3. Create a storage location

1. Open **Receiving** → **Location**.
2. Enter a unique name and optional code.
3. Choose a type (Shelf, Bin, Receiving, Quarantine, …).
4. Mark quarantine locations explicitly. Quarantine locations are excluded from
   normal issue/restock selection.

## 4. Receive material

1. Open **Receiving** → **Receive lot**.
2. Select material and destination location.
3. Enter quantity and the entered unit. If the unit differs from the base unit,
   an approved conversion must exist.
4. Enter the internal lot number (required for lot-tracked items), supplier lot
   and manufacturer lot when present on the delivery.
5. Enter manufacture/expiry dates only when supplied by the source.
6. Optionally record cost/currency, reference and notes.
7. Post receipt. The ledger stores the base quantity; the lot inherits the
   entered expiry and provenance.
8. If the item requires inspection, the lot starts **AwaitingInspection**.

Partial or multi-line goods-receipt documents are not available; post one
receive command per lot/reference. Do not enter an expiry or supplier lot that
the delivery does not state.

## 5. Inspect and accept

1. Open **Lots**, search the lot.
2. Review supplier/manufacturer lot, expiry and quantities.
3. With `quality.inspect`, either:
   - **Accept** — lot becomes eligible; note is stored.
   - **Quarantine** — lot becomes ineligible and a quality hold is created.
   - **Reject** — lot becomes ineligible; reason required.
4. A user without quality permission sees the authority note instead of actions.

## 6. Reserve and issue material

Reservations use the existing inventory reservation endpoint/page. Phase 33
issues against an active reservation with `reservationId`, or issues unreserved
stock if available.

1. Open **Issue & consumption**.
2. Select material, location, quantity and eligible lot.
3. Enter case/task/reservation ids when they exist. IDs must belong to the same
   tenant; case must be accepted/completed and task open for unreserved issues.
4. Post issue. Stock leaves the warehouse. This is custody, not consumption.
5. If a reservation was used, its remaining quantity is reduced; reaching zero
   marks it **Fulfilled**.

## 7. Record actual consumption

1. Select the open issue.
2. In **Record actual consumption**, enter the actual quantity and a reason.
3. The source is recorded as `Manual` because no Traveler execution source
   exists.
4. Consumption cannot exceed remaining custody.

Never record planned or reserved quantity as actual consumption.

## 8. Return unused material

1. Select the open issue → **Return to stock** or **Return to quarantine**.
2. Enter quantity, destination and reason.
3. Normal restock requires an Accepted, unexpired, hold-free lot and a
   non-quarantine destination.
4. Quarantine return requires `quality.inspect`; it sets the lot Quarantined and
   creates a quality hold.
5. Return cannot exceed remaining custody.

Do not restock opened, contaminated, damaged or expired material. Record it as
waste or keep it quarantined.

## 9. Record waste

1. Select the open issue → **Record waste**.
2. Enter quantity and reason.
3. Waste reduces remaining custody but posts no second stock movement because
   the material already left warehouse stock at issue.

## 10. Trace and assess impact

- **Forward trace** — movements, issues, case/task references.
- **Backward trace** — receipts and provenance.
- **Impact analysis** — on-hand, reserved, issued, consumed, returned, wasted,
  locations, holds, affected cases/tasks and completeness notes.

Read every completeness note. Missing supplier/manufacturer lot or missing
case/task link means unknown, not unaffected. Impact analysis is not a recall
case and does not decide product disposition.

## 10. Authorized disposal

1. Open the lot in **Lots** → **Lot detail**.
2. In **Authorized disposal**, choose a location with on-hand stock.
3. Enter the quantity, a mandatory reason, an optional disposal process
   reference and notes.
4. Click **Record disposal**. The server checks unreserved on-hand at that
   location and posts a negative `Waste` movement plus a disposal record.
5. A partial disposal keeps the lot usable; disposing the total remaining
   on-hand marks the lot **Disposed**.
6. Use a stable `opKey` from integrations to prevent duplicate disposal.

Disposal does not override a quality hold or recall. Dispose rejected/expired
material only after the required quality decision. Reserved stock cannot be
disposed until the reservation is released or fulfilled.

## 11. Cycle count and reconciliation

1. Open **Cycle count**.
2. Choose an active location. Optionally narrow the count to one material
   (`Count scope`); the API also supports one lot.
3. Enable **Blind count** when the counter must not see the ledger quantity.
   The API hides expected quantity and variance until submission.
4. **Create count** snapshots current physical quantities into count lines.
5. **Start count** moves the session to Counting.
6. Enter the counted quantity and a variance reason for every line and click
   **Save count** after each line. Counted quantity is non-negative; recounting
   a line before submission is allowed.
7. **Submit for review** requires every line to be counted.
8. In Review, verify the variance. An approver with
   `inventory.count.approve` records an optional note and clicks
   **Approve & adjust**.
9. Approval re-reads current stock. If anything moved after the snapshot, the
   request is rejected with `conflict`; start a new count. Nothing is adjusted.
10. For each non-zero variance, approval posts one `Adjust` movement linked to
    the count line. Zero variances post no movement.
11. **Cancel count** is available before completion with a reason.

Do not overwrite a quantity directly. A count is a physical observation; the
ledger adjustment is the authoritative correction.

## 12. Transfers

Use the legacy `/inventory` page for the existing atomic transfer workflow.
Lot-tracked items require an eligible lot. In-transit, partial-receipt and
discrepancy states are not implemented.

## 13. Quality release after quarantine

1. The Quality workflow must release the `InventoryLot` hold with
   `quality.override`.
2. Inventory then releases the lot with `quality.override`.
3. If any restriction remains, the lot stays unavailable.

## 14. What not to do

- Do not edit or delete posted movements directly in the database.
- Do not treat a reservation as consumption.
- Do not use a generic adjustment for lot-tracked stock.
- Do not use the legacy `/inventory` receipt path for a lot-tracked item without
  a lot; it is rejected.
- Do not claim a lot has a supplier/manufacturer lot or expiry that was not
  supplied.
- Do not use the impact endpoint as a complete recall workflow.
