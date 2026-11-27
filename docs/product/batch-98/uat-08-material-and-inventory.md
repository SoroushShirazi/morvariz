# UAT-08 Material & Inventory (actor: inventory user, `inventory.*` + `procurement.*`)

Steps: PR → approval → PO → receipt (receive-and-match) → lot registration → warehouse placement → reservation/consumption → transfer → batch-impact query.
Expected: quantities reconcile; lots never lose identity; no consumption inferred from reservation.
Actual: TRACED (SupplyChainTests 6/6 incl. LOT-ES + Short) + LIVE supplier-approval (PILOT98 dataset). HUMAN: physical counts, discrepancy disposition.
