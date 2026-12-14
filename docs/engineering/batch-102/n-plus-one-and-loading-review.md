# N+1 & Loading Review (Batch102)

Method: searched all Infrastructure queries for loop-issued queries and Include chains. Result: no `.Include()` anywhere (no Include-driven N+1 possible); the only loop-follow-up pattern is `QualitySummaryAsync` (Take(8) inspections → per-item `GetAsync`, all org-pinned) — bounded, disclosed, acceptable. List endpoints return single-query pages; counts via separate aggregate queries (not per-row). No change made; no hypothesized problem optimized.
