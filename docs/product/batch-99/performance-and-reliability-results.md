# Performance & Reliability Results (Batch99)

Loopback (`:5299`, single samples): info ~39 ms, live ~34 ms, ready ~42 ms. Full suites: backend 559 in 2 m 27 s, mocked 97 stands, real 18 in ~51 s (batch97 4 + saas 2 + portal 8 + billing 2 + chart 2). Concurrency: relay/accept races covered by deterministic tests (1 transient B97-FLAKE-01 in 4 full runs, watch item). Reliability: outbox/jobs dead-letter visible; save/restore via UoW+RowVersion; no destructive load tests; no production claims.
