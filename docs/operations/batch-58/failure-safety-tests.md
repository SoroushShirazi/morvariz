# Failure-Safety Tests (All Scratch-Scoped; All Behave Safely)

Classification: PASS (5/5 fail safely, nonzero exit, no side effects)

Executed via the actual scripts (not simulations), each with process exit code captured:

1. Missing backup file (`-BackupFile` nonexistent): FAILS LOUDLY — `Backup file not found`, exit 1, no database created. PASS.
2. Missing required param (`Backup-Database.ps1` without `-Database`): FAILS LOUDLY — `Refusing to guess`, exit 1. PASS.
3. Existing destination (`RestoreName` = live restore DB): REFUSED — guard [1/6] throws, exit 1, target untouched. PASS.
4. Restore target = Dev (`-RestoreName DentalLabOs_Dev`): REFUSED by the same guard (`already exists`), exit 1, Dev untouched (verified: 8732 orgs before/after; no writes). PASS.
5. Corrupt backup copy (3 bytes flipped in an isolated TEMP copy; original untouched): `RESTORE FILELISTONLY` fails (`Msg 3013, terminating abnormally`), exit 1, no database created (`DentalLabOs_BD58_Corrupt01` absent). Corrupt copy deleted after test. PASS.

No fallback to Dev/Test in any path (all params mandatory; guards explicit). No secret leakage in outputs. No destructive operation against existing databases performed or possible through these paths.
