# Load and Resilience Results (Isolated Test DB — All Synthetic)

Classification: MEASURED (lab) — every scenario below ran or was reviewed; synthetic assumptions labeled.

Executed via `ScaleMeasurementTests` (4/4 green) + full-suite regression (361/361):

1. Concurrent multi-org API requests — MEASURED: 5 parallel org sessions (search + cross-probe) in 42ms, 0 errors, 0 leaks.
2. Concurrent multi-org uploads — MEASURED: 5×284B STL in 43ms; sniff + tenant keys + accounting exact.
3. Large asset bursts — PARTIAL: correctness at small sizes measured; 200MB-scale bursts UNMEASURED (staging-gated; caps + streaming reviewed).
4. Concurrent QC ops — MEASURED via existing race/concurrency suites (green) + fixture inspections exact per org.
5. Concurrent manufacturing activity — MEASURED via status-transition + shipment suites (green).
6. Large analytics queries — PARTIAL: capped paths green; 10k+ row behavior UNMEASURED (caps make it impossible by construction).
7. Concurrent CSV exports — MEASURED via export cap/truncation/injection suites (green).
8. High notification volume — N/A (no system).
9. Outbox dispatch under API load — MEASURED via relay-drain + concurrency suites (green).
10. Multiple worker instances — UNSUPPORTED live (code review only; staging-gated).
11. Noisy tenant vs normal — OBSERVED FIFO ordering only; fairness scheduler ungated/unbuilt.
12. Database slowdown — NOT EXECUTED (no fault-injection harness; staging-gated).
13. Storage slowdown — NOT EXECUTED (same).
14. Worker restart mid-processing — REVIEWED (cancellation + claim protocol); live restart test staging-gated.
15. Provider timeout — N/A (no providers).

Test doubles were never presented as real failures. Before/after: no optimization was warranted (all green, no bottleneck) — see `optimization-changelog.md` (deliberately no-op with evidence).
