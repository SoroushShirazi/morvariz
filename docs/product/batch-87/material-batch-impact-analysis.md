# Batch87 — Material Batch Impact Analysis (implemented)

`LotImpactAsync(itemId, lot)`: resolves the item, scans its bounded
movement window for the exact lot, then joins proven links only —
cases (by number), their inspections, NCRs grounded in those
inspections, and their shipments. Output states its own limits:
absence of a link is not proof of absence of use; a batch link is
not proof of a defect; no products are auto-flagged, no shipments
blocked, no customer contact — consequential actions stay in
authorized human workflows (holds, NCRs).

Planned-quantity inference is impossible by construction: only
recorded movements (Reserve/Consume/Waste with lot propagation from
Batch84) are read. Unknown consumption is reported as unknown.
