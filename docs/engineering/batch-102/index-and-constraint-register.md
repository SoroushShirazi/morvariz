# Index & Constraint Register (Batch102)

67 unique indexes (`UX_*`) = business identity per org (numbers, codes, SKUs, hashes, tokens, idempotency keys, org+revision, org+feature). Query indexes (`IX_*`) lead with OrgId + filter/sort columns (verified in Configurations). No duplicates, no per-field spam, no composite without a target query. Write overhead proportional (unique checks on write paths only). No index added/removed (nothing demonstrated). Execution-plan profiling not run (no bottleneck to profile — stated, not skipped silently).
