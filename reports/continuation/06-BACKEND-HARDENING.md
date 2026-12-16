# 06 — Backend Hardening (Delta; matrix base in finalization BACKEND report)

No backend logic changed this phase except H2 (01 report). This is a triage matrix with ownership for the P1/P2 queue.
Severity = worst-case user/data impact; all need tests before close.

| # | Finding | Severity | Owner next step | Status |
|---|---|---|---|---|
| B1 | Paged unwired; EquipmentCenter in-memory paging; analytics 20k pulls | P1 perf/correctness | Call `Paged.Of/Cap` per list handler; push-down EquipmentCenter; ceiling analytics pulls; index-backed proof | OPEN |
| B2 | Report mutations on `reports.view` (H3) + dead `retention.manage` (H1) | P0 security | Sec 01 plan (catalog+seeds+both layers+tests) | OPEN |
| B3 | Outbox dispatch-without-claim (multi-replica double-fire) | P1 reliability | Claim-before-dispatch (lease/`UPDATE…OUTPUT…WHERE DispatchedAt IS NULL`) or single-replica; non-idempotent-handler audit | OPEN |
| B4 | Full-mesh buffering ≤200MB/req (LOH/OOM under concurrency) | P1 perf/DoS | SizeBytes pre-check both paths; stream/span parse; storage→503 mapping | OPEN |
| B5 | 500-mapping gaps (provider/config → 500 not 503/422) | P1 reliability | Explicit mappings + fault-injection matrix (DB/filestore/abort/malformed/dup) | OPEN |
| B6 | Serializable txs → user-visible 409, no client retry | P2 UX/reliability | Narrow scope (row-version/UPDLOCK); documented once-with-backoff retry on safe endpoints | OPEN |
| B7 | Validator/DTO drift (manual registration, fail-open) | P2 correctness | Scanned registration or arch test: every DTO has validator + every mutating endpoint has filter | OPEN |
| B8 | Branch service-only (no global filter) | P2 isolation | Helper + review checklist; per-service predicate audit | OPEN |
| B9 | Two-commit tails (asset+link, then history) | P2 consistency | Single-UoW (asset+link+event, one SaveChanges) or explicit tx | OPEN |
| B10 | Poller sprawl (7 workers) + index verification | P2 perf | Jitter/backoff + config cadences; confirm automation/report/webhook/SaaS/tracking cursors | OPEN |
| B11 | Throw-vs-Result inconsistency | P2 maintainability | Result-at-boundaries rule + pinning test; map every new throw | OPEN |
| B12 | God services / coupling / duplicated guards | P3 maintainability | Split by sub-domain; shared OrgGuard/PortalGuard; centralize endpoint guard filter | OPEN |
| B13 | Missing/verify indexes (outbox/jobs covered; rest to confirm) | P2 perf | Poll-query plan audit; add covering indexes; idle-QPS accept | OPEN |
| B14 | Retention lifecycle/orphan sweeper/AV-scan gap | P2/P3 data | Sweeper + retention policy; download-path scan-gate decision; config-type sniff fallback | OPEN |

Rule: one finding per change; Result-boundary tests; API-compat notes; no broad rewrites. H2 closed (01 report).
