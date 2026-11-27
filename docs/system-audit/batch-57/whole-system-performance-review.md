# Whole-System Performance Review (Measured Only)

Classification: MEASURED (lab) — no production baselines exist in-repo; no SLA invented

In-batch measurements (Test DB, local SQL): full integration 366/366 in ~75s (flat vs 74–75s history); unit ~65ms; arch ~650ms; `tsc` clean; 5-org concurrent search+probes 42ms (Batch 54 fixture, re-verified green in-batch via Scale tests); per-org ops reads trivial; 284B–200KB upload path streaming-bounded. Bottlenecks found: none at measured volume. Optimizations applied: none (no evidence warrants any; no benchmark claimed). Unmeasured (staging-gated): 200MB uploads, sustained load, queue fairness at volume, lock/pool behavior at scale, browser GPU profiles. OrgId-led indexes + caps make pathological queries structurally unlikely; no maximum-customer claim (forbidden without evidence).
