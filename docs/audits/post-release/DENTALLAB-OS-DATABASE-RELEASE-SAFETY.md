# Morvariz — Database Release Safety

**Release:** 1.1.0  
**Environment:** local per-user installation on SQL Server 2019  
**Database:** `DentalLabOs_Dev`  
**Result:** M101 → M103 applied successfully; data preserved.

## 1. Provider and database

| Item | Value |
|---|---|
| Provider | Microsoft SQL Server 2019 Enterprise (15.0.2000.5) |
| Compatibility | 150 |
| Recovery model | FULL |
| Database | `DentalLabOs_Dev` |
| Size before backup | 656 MB |
| Previous head | `20261108161343_M101_QualityIntelligence` |
| New head | `20261108184711_M103_UniqueEmail` |
| Reset/drop | **No** |
| Data reseed | **No** |

Related databases were observed but not modified: `DentalLabOs_Test` (22 GB), `DentalLabOs_Demo` (80 MB), `DentalLabOs_Test_E2E`, `DentalLabOs_Test_Mp26`, historical restore DBs. Test DBs are not the installed product DB.

## 2. Backup

| Item | Value |
|---|---|
| Backup ID | 20261108-pre-release |
| File | `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\db\DentalLabOs_Dev_pre-1.1.0_20261108.bak` |
| Bytes | 74,592,256 |
| SHA-256 | `1470E228E028154B8B05771023582492E6A84D7C292B928CCAA91BDD0B28E5C1` |
| Method | `BACKUP DATABASE ... WITH INIT, COMPRESSION, CHECKSUM` |
| Verify | `RESTORE VERIFYONLY ... WITH CHECKSUM` → valid |
| Scratch restore | `DentalLabOs_Dev_RestoreCheck_20261108` → counts matched → dropped |

## 3. Migrations reviewed

### M102_KnowledgeAssistant

- Adds `knowledge.KnowledgeAnswerFeedbacks`.
- Adds indexes on `(OrgId, CreatedAtUtc)` and `(OrgId, MembershipId, CreatedAtUtc)`.
- No table drop, truncate, or data rewrite in `Up`.

### M103_UniqueEmail

- Drops the non-unique Identity `EmailIndex`.
- Creates filtered unique `UX_Users_NormalizedEmail` on `[identity].[Users]`.
- Pre-check: **0 duplicate normalized-email groups** in Dev.
- No row deletion or rewrite.

No destructive operations were found in the upgrade SQL. M102’s `DropTable` exists only in `Down`.

## 4. Applied state after upgrade

```
20261108184711_M103_UniqueEmail
20261108180753_M102_KnowledgeAssistant
20261108161343_M101_QualityIntelligence
...
```

Verified by SQL query on `__EFMigrationsHistory` after the installed app ran `--migrate`.

## 5. Data integrity after upgrade

| Category | Before | After |
|---|---:|---:|
| Organizations | 8,732 | 8,732 |
| Users | 9,302 | 9,302 |
| Memberships | 9,256 | 9,256 |
| Clinics | 4,710 | 4,710 |
| Cases | 5,809 | 5,809 |
| Production tasks | 1,677 | 1,677 |
| Digital assets | 1,023 | 1,023 |
| Active digital assets | 983 | 983 |
| Invoices | 441 | 441 |
| Inventory items | 1,155 | 1,155 |
| Equipment | 71 | 71 |
| Audit events | 87,909 | 87,911 (+2 expected) |

- Unique email index created successfully.
- All 983 active asset storage keys exist in the installed file store (5,527 files / 42 MB).
- Configuration hashes unchanged.
- No orphan/login failure observed.

## 6. Restore and rollback

- The backup was restored to a scratch database and counts matched.
- Rollback for this release is: stop app, restore previous app/data, and restore the DB backup if the additive M102/M103 schema is incompatible with an older binary.
- The live DB was **not** rolled back, because the upgrade succeeded.
- Full instructions: `release/ROLLBACK-GUIDE.md`.

## 7. Residual risks

- SQL Server itself was not upgraded or reconfigured.
- No production-size restore drill was performed; the installed Dev DB is 656 MB, while a 22 GB test DB exists and is not representative of production.
- Audit count increased by 2 expected upgrade/login events; no business rows changed.
- The post-freeze M104 migration was **not applied** and is not part of this release.
