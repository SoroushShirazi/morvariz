# Backup Integrity Verification (Independent of Script Output)

Classification: VERIFIED (sqlcmd HEADERONLY / FILELISTONLY / VERIFYONLY + SHA-256 re-hash)

- HEADERONLY: type full (`BackupTypeDescription: Database`), DB version 904 (SQL 2019), compatibility 150, `Compressed`, `HasBackupChecksums=1`, recovery FULL, `IsDamaged=0`, not copy-only, not encrypted (`KeyAlgorithm/EncryptorType` NULL — documented honestly: no at-rest backup encryption; directory ACLs are the only protection).
- FILELISTONLY: 2 files — data `DentalLabOs_BD58_Src_20261103_01` (8,388,608 bytes, PRIMARY) + log `..._log` (8,388,608). Logical names positional-parsable (restore script's MOVE logic confirmed workable).
- VERIFYONLY (independent re-run): "The backup set on file 1 is valid."
- SHA-256 before/after: identical (`3923466a...552b8`, case-insensitive match to script printout). No copy/transfer performed (hash of the single artifact).
- Backup does NOT prove recoverability (stated explicitly) — restore executed separately in §9–10.
