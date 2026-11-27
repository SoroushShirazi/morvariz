# Performance (MP02)

No measurable impact: recording is one localStorage read+write per navigation (≤24 tiny rows, sync, <1ms); one extra shell re-render per navigation (same order as existing group-expansion renders); Recent render is ≤8 rows from memory; no new network requests except the Account page's single effective-permissions read (already fetched by the shell on every page — same endpoint, browser-cached per navigation? No cache — one small JSON read on Account only). Full mocked suite time unchanged (~4.6min incl. 2 new specs).
