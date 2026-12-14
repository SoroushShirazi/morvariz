# Analytics & Reporting Audit

Classification: VERIFIED (counted-facts only; no invented metrics)

`OpsService` (live DB/queues/storage/version + backup-honest-`unverified` + 20 recent failures), `DemandOutlookService` (trailing-window consume/waste × lead vs on-hand + open PO inflow, capped), `SupplierIntelService` (order/receipt counts, spend on priced lines, recents, warnings, capped), `CaseChartService` (52-tooth FDI derivation, unmapped-lines surfaced, no per-tooth asset links). All org-scoped + perm-gated + blind-404; server-calculated results only (no model arithmetic); no cross-org rollup; no missing-history invention; no SLA/business-hour/percentile misrepresentation (distributions are counts/rates over verified rows; truncation disclosed). Exports bounded (audit 2000 rows + formula-injection guard). `DigitalAnalyticsService` as a named entity does not exist — the read models above ARE the analytics surface (verified, not missing).
