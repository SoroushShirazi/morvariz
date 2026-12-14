# Table & Data Density Audit

Hierarchy: key column first (name/number/title), numeric columns right-aligned via `tnum` + `text-start/end` per dir, status as Pill+text, actions trailing. Widths: content-driven with `min-w-0 truncate` guards; long values never break layout (verified pattern in list cells).
Density: `py-2.5` rows, sticky headers on scroll regions (`.table-scroll`), section cards pace long pages. Pagination: server-side `pageSize` (50/200 caps) with total-aware pagers where totals exist; Finance ledger pager is page-local (documented limitation, unchanged).
Sorting: only where backend supports it (explicit `sort` params in Cases/Queue); no fake client-side sorting of server data. Filtering: URL-persisted where mature (Cases, Queue, Portal, Clinics, Governance); local-only where the dataset is bounded (Catalog search — documented, unchanged).
Empty/loading: Skeleton/ErrorBox/Empty per table; counts use `total` not row length. Mobile: tables scroll horizontally inside cards (no squished columns).
Changed this batch: `t.sku` header key (was hardcoded), pager aria-labels + RTL arrows in Portal (matches Governance pattern). No density system changes.
