# Pagination & Sorting Contracts (Batch102)

List endpoints: `page` (1-based, ≤0→1), `pageSize` clamped (e.g., 1–200, default 50), deterministic sort (`newest` + keyset where needed), filters applied before pagination, `{items,total}` shape, no cursor pagination (offset suffices at current volumes — documented, not a gap). Contracts unchanged this batch; no business-limit invention.
