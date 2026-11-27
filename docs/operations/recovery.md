# Production reliability, recovery & disaster recovery (Phase 12, slice 1)

Single-lab Windows install: one SQL Server, local file store, Windows service
(Track D), SMTP relay. No Redis/RabbitMQ/Kubernetes/cloud — nothing below
assumes infrastructure that does not exist.

## Failure classification (what can fail → handling)

| Failure | Behavior | Never |
|---|---|---|
| Transient DB/network | Bounded client timeout (30s API, 120s upload/download); user sees localized `errTimeout`, retries explicitly | No silent hang, no auto-retry of the business op |
| Optimistic-concurrency race | Loser gets 409 `conflict`, reloads, retries deliberately | No silent overwrite (RowVersion everywhere) |
| Duplicate delivery (outbox) | `EventId` unique guard → redelivery is success, no duplicate row | No double payment/double audit |
| Refresh reuse (theft signal) | Whole family revoked, 401 | No continued access |
| SMTP down / unconfigured | Fail-closed 503 `dependency-unavailable`, no fake 200 | No false "sent" claim |
| Validation/auth/perm | 422/401/403, never retried automatically | No retry storms on permanent failures |
| Worker crash mid-job | `Attempts` + exponential backoff, then dead-letter + `DentalLabDiagnostics.JobsDeadLettered` | No silent job loss |

## Transaction & consistency (existing, re-verified)

- One unit of work per mutation; audit/outbox commit atomically with the
  business change (single DbContext, no DTC).
- Deadlocks (1205) and unique violations map to `ConcurrencyConflictException`
  → user-facing 409, never 500 confusion.
- Deliberately NO global EF retry strategy: `BeginTransactionAsync`
  (serializable allocation paths) is incompatible with retrying execution
  strategies — retries would re-run user transactions. Transient handling
  stays explicit per operation.

## What changed in this slice

1. **Client-side request timeout** (`frontend/src/api/client.ts`): 30s
   default, 120s upload/download override, per-attempt budget (the 401-refresh
   retry gets a fresh one). Abort surfaces stable code `timeout` → existing
   localized `errTimeout` (previously dead code — nothing ever aborted).
   Previously: a dead upstream hung skeletons forever.
2. **Backup/restore verification** (`scripts/verify-restore.ps1`): BACKUP →
   restore under timestamped verify-only name → CHECKDB + migration/history
   smoke counts → DROP + file cleanup. Refuses non-Test_E2E sources.
3. **Chaos tests**: true concurrent same-token race (one 200 + one 409, winner
   value persisted); outbox redelivery idempotency (drain twice, row count
   stable).

## Verified evidence (this slice)

- `src/api/timeout.test.ts` (vitest): hang → `timeout`/408 inside budget;
  fast upstream untouched — 2/2.
- E2E `resilience.spec.ts` (real browser, route-level 35s stall): localized
  timeout message visible, fault lifted, Retry restores real data, zero
  pageerrors — 1/1.
- `ResilienceIntegrationTests.Outbox_Redelivery_Does_Not_Duplicate_Audit_Rows`
  + `Case_Draft_Concurrent_Race_*` — 5/5 with existing concurrency tests.
- Restore run 2026-11-17 (Test_E2E, isolated): backup 11,055,104 bytes;
  restored 8066 pages; CHECKDB clean; `__EFMigrationsHistory` 94;
  `identity.Memberships` 1081; `audit.AuditEvents` 10776;
  `identity.RefreshTokens` 2721; verify copy dropped, files removed.
- Regression: unit 604/604; frontend `verify` + `build` green.

## Restore procedure (single-lab)

1. Stop the `DentalLabOs` Windows service.
2. `BACKUP DATABASE [DentalLabOs_Dev] ... WITH CHECKSUM` (see script).
3. Rebuild/replace machine → install SQL Server → `RESTORE ... WITH RECOVERY`.
4. Run the app with `--migrate` (explicit migration step, never at boot).
5. Smoke: `/health/ready` 200, login, open one case, check audit list.
6. Re-run `verify-restore.ps1` against a copy before trusting the backup.

## RPO / RTO (targets, NOT verified measurements)

- RPO target: last successful backup (daily backup assumed; no log shipping
  on this topology — intraday loss is possible and must be stated).
- RTO target: reinstall + restore + smoke test inside one maintenance window
  (~2h for the current DB size); not yet drill-timed — first timed drill is
  open work.
- No uptime/latency numbers are claimed anywhere: health UI would need an
  authenticated design (not built), and no load benchmark was run on shared
  infra.

## Explicitly not done

- No global EF resiliency (documented conflict above, not an omission).
- No hash-chained audit integrity, no structured before/after diffs.
- No load/capacity benchmarks (would risk shared infra; not faked).
- No timed RTO drill, no log shipping / point-in-time recovery.
