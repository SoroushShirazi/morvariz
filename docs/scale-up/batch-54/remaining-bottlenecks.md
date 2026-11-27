# Remaining Bottlenecks (Honest Unknowns — No Severity Inflation)

No confirmed bottleneck exists at any measured volume. What remains unknown (all staging-gated, none blocking lab-scale operation):

1. 200MB-scale upload throughput + concurrent large-upload I/O (caps reviewed, unmeasured).
2. Sustained/elevated load behavior (5-parallel lab bursts only; load driver + staging needed).
3. Queue fairness under real noisy-tenant pressure (FIFO observed; scheduler ungated/unbuilt — P2-carried).
4. Lock/pool behavior at real volume (index design reviewed; profiler-gated).
5. Live 2-instance worker topology (code-reviewed; topology-gated).
6. Timed backup/restore at volume (script-reviewed; drill-gated P1-01).
7. Storage growth/orphan rates at volume (structurally low-risk; drill-gated).
8. APM-level latency distributions (no exporter; operator decision).

Capacity envelope recommendation: none stated — reporting an unsupported maximum customer count is forbidden. The only defensible envelope today: lab-fixture scale (single host, Test DB, synthetic rows) with per-request indexed reads and capped payloads. Anything beyond requires staging measurements.
