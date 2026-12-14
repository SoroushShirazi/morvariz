# Inventory & Procurement Audit

Classification: VERIFIED (ledger discipline intact)

Items/lots/locations (`UX` per-org names), ledger movements (Opening/Receipt/Transfer/Consume/Waste/Adjust/Reserve-trace-only) with `OpKey` UQ + race re-reads, reservations (lot-must-be-received, serializable, over-allocate→Validation), consumption (reservation-linked, lot-propagated), procurement (request→approve→order→send→match-receipt→close; match never posts stock; double-match impossible by guard + UQ), supplier intel (counted facts). Physical vs reserved vs consumed vs ordered strictly separated in rows and services (no reservation-means-consumed confusion). Concurrent reservations race-tested (at most one lands). No costing/stock-threshold/reorder/policy invented. Suspension guards present (Batch 52 verified method-level).
