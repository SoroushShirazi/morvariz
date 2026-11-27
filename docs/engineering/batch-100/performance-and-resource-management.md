# Performance & Resource Management (Batch100 — measured where safe)

Loopback (`:5299`, single samples): info/live/ready tens-of-ms (Batch97 numbers stand; re-probed healthy this batch). Suites: integration 2 m 27 s, mocked ~3.3 min. No N+1 demonstrated; Studio unmount disposal pre-existing; bundle warning only (chunk size, pre-existing). No optimization performed (no demonstrated bottleneck); no invented targets. Resource lifecycle: scoped DbContexts per batch, file streams disposed, runner cancellation-aware. Watch: 15 GB Test DB bounds full-drill practicality (documented).
