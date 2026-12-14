# Witness Record (No Independent Witness Available)

Classification: EXECUTED — INDEPENDENT WITNESS SIGN-OFF PENDING (do not present as witnessed)

- Drill ID: BD58-20261103-01. Date: 2026-11-03 (~14:53–15:1x UTC). Operator: AI coding agent session (automated execution with human-readable transcripts; no personal identity asserted).
- Independent witness: NONE (no second party observed execution). Sign-off: PENDING.
- Source DB: `DentalLabOs_BD58_Src_20261103_01` (38 migrations, latest M43). Restored DB: `DentalLabOs_BD58_Rst_20261103_01` (38, same latest, ONLINE, compat 150).
- Backup artifact: `C:\DentalLabOsBackups\DentalLabOs_BD58_Src_20261103_01-20261103-145340.bak` (585,728 bytes; SHA-256 `3923466a...37546c634552B8`; VERIFYONLY valid; HEADERONLY/FILELISTONLY inspected).
- DBCC CHECKDB: PASS (script-embedded, `WITH NO_INFOMSGS`, no errors).
- Data comparison: 9 tables counts match; sentinel case/asset/link exact; tenant ownership intact.
- Asset restore: 184-byte STL, SHA `23E079E5...` identical across src→backup→restore; DB StorageKey consistent; service download verified.
- Application smoke: PARTIAL — boot Healthy, login OK, in-process reads green; standalone authed-call 401 unexplained (follow-up filed; contradicts ApiFactory coverage, not attributed to restore).
- Exceptions: one self-inflicted wipe of the restore DB (test-fixture `ResetAsync` ran against it); recovered by documented re-restore (script idempotence confirmed as a bonus); no Dev/Test contact at any point.
- Retained artifacts (pending approved cleanup): 2 scratch DBs, 1 .bak, `bd58/20261103-01/{src,rst,backup}` filestore trees, drill log excerpts in docs only (no secrets exist).
