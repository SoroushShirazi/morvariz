# Restore Execution (Actual Script Runs — Twice, Both Green)

Classification: EXECUTED | PASS (×2) — separate scratch target, `-Keep` retained for verification

Command (identical both runs; secrets: none exist): `powershell -ExecutionPolicy Bypass -File deploy/windows/Restore-Verify.ps1 -Server localhost -SourceDatabase DentalLabOs_BD58_Src_20261103_01 -BackupFile 'C:\DentalLabOsBackups\DentalLabOs_BD58_Src_20261103_01-20261103-145340.bak' -RestoreName DentalLabOs_BD58_Rst_20261103_01 -Keep`.

Run 1 (initial): guard [1/6] pass (name verified unused) → source facts: 38 / M43 → 874 pages restored WITH RECOVERY+MOVE → CHECKDB clean (no output) → restored facts 38 / M43 / ONLINE match → kept → `RESTORE-VERIFY-OK`, exit 0.
Run 2 (after a self-inflicted fixture wipe of the restore target — test-fixture `ResetAsync` ran against it because the `IClassFixture<TestDatabase>` had not yet been removed; harness fixed, empty DB dropped, script re-run): identical transcript, `RESTORE-VERIFY-OK`, exit 0. Bonus evidence: the script is idempotent given a fresh name and refuses clobbering.

At no point did the script target Dev, Test, or the source database (all runs used the explicit scratch restore name; Dev-name refusal proven separately in §13).
