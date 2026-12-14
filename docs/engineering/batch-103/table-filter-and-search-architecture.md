# Table, Filter & Search Architecture (Batch103)

Server-backed tables everywhere: `items+total`, page/pageSize (capped), sort whitelists, filters applied server-side before pagination; active filters visible (FilterViews persisted + URL query where shareable). No client-side sort over partial pages; stable ordering; bulk ops capped (50 tasks) with per-row results. Command palette record search: debounced + aborted + permission-filtered (403 hides group). Responsive: horizontal scroll regions, no broken tables in E2E. No second table framework (PAGE_SIZES + Section shared).
