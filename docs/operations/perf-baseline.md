# Phase 14 performance record (2026-11-17, isolated Test_E2E stack)

Env: localhost SQL Server 2019-compat (150), Kestrel loopback, Test_E2E DB,
seeded E2E volume (10k audit rows). No prod/shared infra touched.

## Baseline (scripts/perf-baseline.ps1, n=10 + 1 warmup)

| Endpoint | mean | p50 | p95 | bytes |
|---|---|---|---|---|
| login(password) | 61–81ms | 59–78ms | 69–96ms | 1378 |
| me/overview | ~14ms | ~14ms | ~15ms | 360 |
| me/sessions | ~13ms | ~13ms | ~13ms | ~3526 |
| me/activity p1x25 | ~16ms | ~17ms | ~17ms | ~4771 |
| case-list p1x25 | ~13ms | ~12ms | ~13ms | 22 |
| members | ~13ms | ~13ms | ~14ms | 237 |
| audit p1x50 | ~13ms | ~13ms | ~17ms | ~5k |

All inside the 300/500ms targets on this hardware at this volume.

## Frontend bundle (dist, gzip in build log)

index 1996KB (eager graph), three.module 611KB (Studio-only lazy),
Cases 168KB / Studio 102KB / Landing 100KB lazy. Index chunk is the known
weight; no split was attempted without a measured interaction bottleneck.

## DB findings (DMVs, read-only)

- Missing-index hints: Outbox(TenantId,IsDeadLetter) b=10414,
  Cases(Status,DueDate) b=3528, Audit(ActorId) b=2286, RolePermissions b=11.
- Existing coverage checked first: IX_Outbox_Pending
  (DispatchedAtUtc,NextAttemptUtc,CreatedAtUtc) already serves the relay
  predicate; IX_Case_Org_Status/_Due/_Clinic cover the case filters.
  Per the no-blind-index rule: no action on those at current volume.
- Real gap (own new query): `/me/activity` filters ActorId-only with no
  index → full scan, 629 logical reads.

## Optimization 1 — M130 IX_Audit_Actor_Time (IMPLEMENTED_AND_VERIFIED)

Additive migration (model config + snapshot + designer + history row;
`dotnet ef` scaffold blocked by PID 3600 Debug-lock — hand-written in the
exact generator shape, compile-verified). Actor-history page:
629 → 3 logical reads (STATISTICS IO, same predicate). API timing
within noise at this volume (16ms class) — reported as scaling insurance,
not a user-visible speedup.

## Optimization 2 — bounded case-number recount (IMPLEMENTED_AND_VERIFIED)

Load test exposed it: 25-way concurrent intake → 16/25 got honest 409s
(count-based numbers + single retry budget exhausted; unique index held —
no duplicates, no corruption, but burst-hostile).
Fix: up to 8 attempts, each recounting + 20ms×attempt stagger so winners
commit between attempts; numbering format unchanged; final failure stays
explicit 409. After: 25/25 Created with distinct numbers; 10-way same-row
race → exactly 1×200 + 9×409 with coherent final value.

## Load (LoadConcurrencyTests, WAF, isolated DB)

- 10 concurrent case-list: p50 11.1ms p95 11.9ms, all 200.
- 25 concurrent: p50 33.3ms p95 40.0ms, all 200.
- 50 concurrent: p50 49.0ms p95 68.2ms, all 200.
- 25 concurrent distinct creates: 25/25 Created, total==25.
- 10-way same-row race: exactly one 200, final notes coherent.

## Not done (honest)

- No global EF retry strategy (conflicts with explicit serializable
  allocation transactions — documented, not an omission).
- No Redis/distributed cache (nothing demonstrates the need; per-request
  auth/tenant evaluation stays uncached by design).
- No case-list composite index (12ms baseline — no demonstrated problem).
- No load benchmark against production-like volumes (would need
  representative hardware + data scale; not faked here).
- No LCP measurement (no prod-like client/network harness here).
