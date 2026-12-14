# Performance Smoke Results (Batch98 — `:5299` loopback, single samples, indicative)

`GET /api/v1/info` ~39 ms · `/health/live` ~34 ms · `/health/ready` ~42 ms (DB+storage probes). Full backend suite 2 m 28–38 s; mocked 97 ~3.3 min; real specs seconds each (batch97 4 in 5.3 s). No destructive load, no uncontrolled requests, no live devices. No production-scale claims; no targets set (business decision). No bottleneck demonstrated; no optimization performed.
