# Release Operations Runbook (Batch109, local RC)

## Start (Demo profile — the verified RC configuration)
1. `scripts/demo/setup-demo-db.ps1` (once per machine). 2. `scripts/demo/start-demo.ps1` → wait for `DEMO UP`. 3. `scripts/demo/seed-demo-data.ps1 -ApiUrl http://127.0.0.1:5399` (idempotent). 4. `scripts/demo/validate-demo-environment.ps1` → expect 7× GO.

## Verify
Health: `/api/v1/info`, `/health/live`, `/health/ready` (all 200). Smoke: login as owner → dashboard counts → open DEMO-1004 → Studio loads model → post note → check history. Mobile: `start-mobile-preview.ps1` → LAN URL from phone.

## Backup (Demo)
SQL Server backup of `DentalLabOs_Demo` before any risky operation (owner-executed; not automated by scripts — deliberate, documented gap for staging). Filestore under the API content root ships with the DB backup as a pair.

## Recovery
Stack won't start → read `$env:TEMP/opencode/demo-stack-*.log`; DB suspect → restore backup → rerun validate; demo data broken → reset + reseed (2 commands). Nothing here touches Dev/Prod/Test (different DBs, guarded scripts).

## Incident / support
Correlation IDs from any error dialog map to API file logs. Session issues → logout/login (refresh rotation). Rate-limit lockout → wait out the window. Owner escalation path: status script output + failing check name.
