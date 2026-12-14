# Batch 58 — Baseline

Classification legend: VERIFIED | EXECUTED | PASS | FAIL | PARTIAL | DECISION REQUIRED | EXTERNAL | UNSUPPORTED | ASSUMPTION

## 1. Repository state (gate entry)

- VERIFIED — Path: `C:\Users\sydev01\.local\share\opencode\worktree\897258\proud-wolf`. HEAD: `bacb4101e6c1c6be71565ce8061b77a7089ddc6a` (detached, `master` tip; no branch).
- VERIFIED — Working tree: Batches 20–57 intact (10 modified incl. Batch 57 `CaseService.cs` note-guard; untracked docs + AI code + 6 test files). No reset/clean/checkout/restore/stash/rebase/branch-switch. No commit. No push. No deletions. Appearance/i18n untouched.
- VERIFIED — No real customer data, no staging/pilot/production environments anywhere. No secrets in docs or console output (all transcripts redacted; Windows-auth `sqlcmd -E`, no passwords exist to leak).

## 2. Database / server baseline

- VERIFIED — Endpoint `SAZMANYAR-DEV01`, Microsoft SQL Server 2019 RTM 15.0.2000.5 Enterprise on Windows Server 2025. Databases present: 24 total incl. `DentalLabOs_Dev` + `DentalLabOs_Test` (full listing in §2 evidence; scratch names below verified absent before creation).
- VERIFIED — `DentalLabOs_Dev` + `DentalLabOs_Test` read-only in this batch (inventory `sys.databases` listings + `COUNT` probes only). Zero writes, migrations, truncations, deletions, config changes to either.
- VERIFIED — EF Core: `OperationsDbContext`, 38 migrations (M03→M43) + snapshot, compat 150. Test history `DentalLabOs_Test.dbo.__EFMigrationsHistory`: 54 rows (pre-drill probe).
- VERIFIED — `deploy/windows/Backup-Database.ps1` (56 lines) + `Restore-Verify.ps1` (93 lines) read in full before execution (contract reviews §§3–4). Test harness connection override: env `DentalLab_TestConnection` (else Test default); `TestOptions.FileRoot` allows explicit scratch filestore roots.
- VERIFIED — Instance paths: backup `C:\Program Files\Microsoft SQL Server\MSSQL15.MSSQLSERVER\MSSQL\Backup`; data/log `...\MSSQL\DATA\`; shared operator dir `C:\DentalLabOsBackups` exists (service-writable fallback used by the script).

## 3. Drill identifiers (uniqueness verified before creation)

- RunId `20261103-01`. Source: `DentalLabOs_BD58_Src_20261103_01`. Restore target: `DentalLabOs_BD58_Rst_20261103_01`. Both verified absent via `sys.databases` before creation; restore target re-checked by `Restore-Verify.ps1` guard [1/6] at execution.
