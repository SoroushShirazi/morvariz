# Backup & Restore Final Evidence (Batch99 — executed on scratch pair)

Drill executed this batch (synthetic `B99_Scratch_A/B`, left in place): seed 3 rows → `BACKUP ... WITH INIT, COMPRESSION` 330 pages ok (server backup dir; user-temp correctly refused by service ACL — known constraint) → `RESTORE ... WITH REPLACE, MOVE` into B ok → `COUNT(*)=3` both sides → `DBCC CHECKDB ... WITH NO_INFOMSGS` clean. Exact scripts: `b99_scratch_{create,seed,backup,restore}.sql`.
Coverage: procedure works on this SQL Server for small DBs. NOT covered: 15 GB Test restore, RPO/RTO, retention, encryption, filestore backup, real-data recovery. Restore stays UNVERIFIED for production purposes — go/no-go blocked where required. No Dev/Prod contact.
