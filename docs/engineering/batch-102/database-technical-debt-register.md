# Database Technical Debt Register (Batch102)

P0: none (no cross-tenant/relationship/money/precision/cascade/migration defects found). P1: none (queries bounded, concurrency tested, snapshot clean, dates correct). P2: backup-proof on real data; monitoring of slow queries; grandfathering backfill. P3: QualitySummary Take(8) loop-queries (bounded, acceptable — revisit only with evidence); unused-index review if volumes grow 100×. External/human: vault, RPO/RTO, retention, support. Nothing hidden; every item has an owner class.
