# Tables, Search, Filter & Pagination Review (Batch103)

Server-backed everywhere (`items/total`, caps ≤200, whitelisted sorts, filters-before-pagination); filter bars + FilterViews (validated localStorage) + shareable query params; no client-side sort over partial pages; totals from server; stable ordering; row actions navigate (never destructive without ConfirmDialog); selection where supported with keyboard access; responsive horizontal-scroll regions with accessible strategy; empty/loading/error per table. No second table framework; no fake server behavior.
