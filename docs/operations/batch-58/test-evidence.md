# Test Evidence (Batch 58 — Actual Executions)

Classification: EXECUTED | PASS/FAIL as labeled | INTERNAL (scratch DBs only; Dev/Test untouched)

- `dotnet build DentalLab.slnx`: 0 errors. `dotnet build tests/DentalLab.DrillTests`: 0 errors.
- `Drill58Tests.Seed_Scratch_Source_With_Sentinel_Fixture`: PASS (created+migrated scratch DB via app harness, seeded 1 org/case/task/inspection/asset, SHA logged).
- `Drill58Tests.Verify_Restored_Scratch_Matches_Restore`: PASS after one self-inflicted fixture wipe + documented re-restore (initial FAIL was harness misuse — fixture `ResetAsync` ran against the restore target — not a product defect; recorded in witness record).
- Backup script execution: PASS (BACKUP-OK, exit 0). Restore script ×2: PASS, PASS (`RESTORE-VERIFY-OK`).
- Independent checks: HEADERONLY/FILELISTONLY/VERIFYONLY PASS; SHA stable PASS; 9-table counts match PASS; sentinel exact PASS; CHECKDB PASS (via script); failure-safety 5/5 PASS (all exit 1, no side effects).
- Application smoke: PARTIAL (boot Healthy PASS; login PASS; in-process reads PASS; standalone authed-call FAIL-unexplained — see smoke doc).
- Full 366 suite: NOT re-run in-batch (no `src/` changes since Batch 57's green run; solution build confirms compile integrity). Stated explicitly, not assumed.
- Dev/Test: `sys.databases` + `COUNT` probes only; Test history 54 before/after; Dev org count 8732 before/after (spot-verified unchanged).
