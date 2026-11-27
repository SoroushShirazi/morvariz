# Backup Execution (Real Script Run)

Classification: EXECUTED | PASS | VERIFIED (no secrets in evidence; Windows auth, no passwords exist)

- Command (redacted form): `powershell -ExecutionPolicy Bypass -File deploy/windows/Backup-Database.ps1 -Server localhost -Database DentalLabOs_BD58_Src_20261103_01` (no `-OutFile` → default shared-dir stamped path; no secret params exist).
- Timestamp: 2026-11-03 14:53:40Z (UTC stamp in filename `...-20261103-145340.bak`; server local 18:23).
- Artifact: `C:\DentalLabOsBackups\DentalLabOs_BD58_Src_20261103_01-20261103-145340.bak`, 585,728 bytes, SHA-256 `3923466a968e648b161b3fd8c0726d17197e8f7173dd6f3d6f37546c634552b8` (printed by script + independently re-hashed — identical).
- SQL result: BACKUP processed 874 pages in 0.489s; `RESTORE VERIFYONLY`: "The backup set on file 1 is valid."; script exit `BACKUP-OK` (exit code 0).
- Safety: source stayed ONLINE (subsequent queries succeed); Dev/Test untouched (Test history still 54 rows; no other new databases); no unexpected DB created besides the pre-existing scratch source.
