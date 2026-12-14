# UAT-08 Material Traceability (Batch99 closure)

Purpose: lot-true procure→consume chain. Actor/perm: inventory/procurement roles. Entry: procurement/inventory pages. API: supplier → product map → PR → approve → PO → receive-and-match → lot → warehouse → reservation/consumption → transfer; ReceivingService/Availability/Risk; records Supplier/Product/PO/Receipt/Movement/Reservation.
Expected: reconciliation holds, lots never lose identity, no consumption inferred. Actual: TRACED (SupplyChainTests incl. LOT-ES) + LIVE supplier approval in PILOT98 dataset. Physical counts HUMAN.
