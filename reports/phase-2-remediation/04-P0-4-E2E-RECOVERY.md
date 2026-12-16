# 04 — P0-4: E2E recovery (shared-database token theft)

## Symptom

First full `e2e/cases.spec.ts` run on the "isolated" stack: **13 passed / 10
failed**. Every failure had the same shape, thrown from `helpers.ts:217`
(`tokenFromInbox`):

```text
No dev-inbox file for confirm-945332c32c684239a24b08df59c431b2 in <repo>\src\DentalLab.Api\bin\Debug\net10.0\dev-inbox
```

The accounts themselves were created (`/auth/register` 201), but their
confirmation tokens never appeared on disk — so `seedOrg` could never confirm
and sign in.

## Investigation (evidence, not assumption)

| Check | Result |
|---|---|
| `GET /api/v1/dev/inbox` | `…\src\DentalLab.Api\bin\Debug\net10.0\dev-inbox` — the path the harness polls |
| Manual register on the same stack, then poll the directory | File `confirm-<id>.txt` written **within 3s** → path resolution and writer are healthy |
| `platform.DeliveryMessages` for the run window | **23 Sent**, `Provider = file` (dev-inbox provider), `Attempts = 0`, no `FailureCode` |
| `platform.DeliveryLogs` for the run window | **23 / 23** `Channel=Email, Outcome=Sent` |
| Files actually present in our inbox | **15** `confirm-*.txt` for the run |
| API log: duplicate-send skips / suppressions | `0` / `0` |
| API log: 429s | `0` |
| `sys.dm_exec_sessions` for `DentalLabOs_Test_E2E` | 2 EF Core sessions with **`host_process_id = 31484`** |
| Process 31484 | `dotnet.exe bin/Debug/net10.0/DentalLab.Api.dll --urls http://127.0.0.1:5299` — a **different working tree's** API |

## Root cause

Two API hosts were polling the **same** database:

1. the stack started for this mission (`:5499`, this repo),
2. a foreign stack on `:5299` (different repository, per the environment map in
   `00-BASELINE.md`).

`platform.JobQueueItems` is the shared queue: both hosts claim `delivery.email`
jobs. The winner writes the token, and the writer path is **per host process**:

```csharp
// src/DentalLab.Infrastructure/Identity/Senders/DevInboxPaths.cs:31-36
return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, FolderName));
```

So for 8 of 23 confirmations the foreign host executed the job and wrote the
token into *its own* `bin/…/dev-inbox`; our harness correctly reported that no
file existed in **our** directory. Nothing in the product was broken — the test
bed was not exclusive.

Contributing defect in the harness, not the app: `scripts/start-e2e-stack.ps1`
hardcodes one database for every run —

```powershell
# scripts/start-e2e-stack.ps1:35
$dbName = if ($Db -eq 'E2E') { 'DentalLabOs_Test_E2E' } else { 'DentalLabOs_Test' }
```

`scripts/e2e-db-guard.mjs` proves the API under test is connected to *a* database
matching `^DentalLabOs_Test_E2E(_|$)`, but it cannot see a second host attached to
the same catalog, so the guard passed while exclusivity was already broken.

## Fix applied (test infrastructure only)

1. Created a fresh, run-private catalog (never dropped, never reset):

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/ensure-database.ps1 -Database DentalLabOs_Test_E2E_phase2
   dotnet ef database update --project src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj `
     --startup-project src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj `
     --context OperationsDbContext `
     --connection 'Server=localhost;Database=DentalLabOs_Test_E2E_phase2;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
   ```

   Migrations applied in order, ending with:

   ```text
   Applying migration '20261213124407_M137_CaseInvoiceIdempotencyKeys'.
   Applying migration '20261214120000_M138_RetentionAndReportsManageBackfill'.
   Done.
   ```

   This also satisfies the outstanding "apply M138 to the E2E database" item.

2. Stopped only our own stack processes and restarted a **single** stack on the
   new catalog (`:5499` API, `:5490` WEB) with
   `ConnectionStrings__Default → DentalLabOs_Test_E2E_phase2`.

3. Guard re-verified before every suite run:

   ```text
   [e2e-db-guard] OK — isolated database verified for http://127.0.0.1:5499/api/v1
     E2E_DB_NAME : DentalLabOs_Test_E2E_phase2
     observed DB : DentalLabOs_Test_E2E_phase2 — sys.dm_exec_sessions.host_process_id = 21172
   ```

4. Foreign stacks were left untouched: `:5199/:5173` (installed app),
   `:5299/:5290` (other repository) — no process was stopped, no database changed.

## Result

```text
npx playwright test e2e/cases.spec.ts --project=desktop-1280 --reporter=list
Running 23 tests using 1 worker
  23 passed (3.3m)
```

Zero `No dev-inbox file` failures. `DentalLabOs_Test_E2E` remains at M137 with the
foreign stack's sessions intact; this mission no longer reads or writes it.

## Residual risk / follow-up (not fixed here, deliberately)

* `scripts/start-e2e-stack.ps1 -Db E2E` still resolves to the single shared name.
  Recommended follow-up: accept an explicit `-DbName`, default it to a
  run-unique `DentalLabOs_Test_E2E_<tag>`, and fail if another host process holds
  sessions on that catalog.
* `e2e-db-guard.mjs` should additionally assert *exclusive* ownership (the only
  `host_process_id` on the catalog is the API under test), which would have caught
  this in seconds.

Both are test-harness changes outside the defect scope of this phase; they are
recorded here rather than silently patched.

## Status

E2E bed: **PASSED** (exclusive catalog, guard-verified, 23/23). Harness hardening
above: **NOT IMPLEMENTED — documented**.
