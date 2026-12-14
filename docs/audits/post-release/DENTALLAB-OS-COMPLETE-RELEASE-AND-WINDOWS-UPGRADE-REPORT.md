# Morvariz — Complete Release & Windows Upgrade Report

**Mission date:** 2026-11-08  
**Final release:** **Morvariz 1.1.0**  
**Release commit:** `ca609e7136b4cefa6afea6021ca5e0a7e2ad085a` (tag `v1.1.0`)  
**Installed version:** `1.1.0+ca609e7136b4cefa6afea6021ca5e0a7e2ad085a`  
**Final status:** **RELEASED_AND_INSTALLED** — with a documented post-freeze concurrent workstream (Prompt 28) that is not part of this release.

> **UI-label correction applied:** the final 1.1.0 build is `ca609e7` / SHA-256 `1bec1372…`. The UI now displays **1.1.0** only; the full build SHA remains in the API/manifest. See `DENTALLAB-OS-UI-VERSION-LABEL-FIX.md`. Earlier `e23489c`/`3a0db98c…` references describe the pre-correction build, preserved in backup.
>
> This report is evidence-based. No test was marked passed without execution. No source, database, or installed data was reset. The release artifact was built from a clean commit and installed over the existing per-user installation.

---

## 1. Executive Summary

Morvariz was upgraded from the previously installed `1.0.0+acf5eea` to **1.1.0+ca609e7** on the same Windows machine.

**Results:**
- Release source consolidated into a clean release branch and tagged `v1.1.0`.
- Backend Release publish: **succeeded, 0 errors** (18 analyzer warnings in test code).
- Frontend Release build: **succeeded** (Vite chunk-size warning only); TypeScript, i18n and 27 frontend unit tests passed.
- Unit tests: **383/383 passed**.
- Architecture tests: **10/10 passed**.
- Full integration suite on a **fresh test database**: **673/673 passed** (3m39s).
- Installer: **Inno Setup 6.7.3**, per-user, 59,199,822 bytes, SHA-256 `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1`, **unsigned**.
- Windows upgrade: **succeeded**; `/health/ready` = 200 “Healthy”; `/api/v1/info` reports `1.1.0+ca609e7`.
- Database migration: **M101 → M103** applied; M102 Knowledge Assistant and M103 unique-email index.
- Data preservation: Organizations 8,732; Users 9,302; Cases 5,809; Digital Assets 1,023 (983 active) — all unchanged. All 983 active asset storage keys are present in the installed file store.
- Configuration preserved byte-for-byte (`appsettings.json`, `appsettings.Development.json` hashes unchanged).
- Installer test variant: install and uninstall completed with exit code 0; production application remains installed.

**Important limitation:** while this release was being verified, a separate concurrent workstream began implementing **Prompt 28 / AI Automation Builder (M104)** in the same feature worktree. Those changes are **post-freeze**, uncommitted, and **not included** in the 1.1.0 artifact. They are preserved in the working tree and in a backup snapshot. Prompts 29–30 remain queued/not started; Prompts 31–50 were never supplied and were not implemented.

---

## 2. Initial Baseline

| Item | Historical value | Observed at mission start |
|---|---|---|
| Main checkout | `0488c56` | `0488c56`, dirty 9 modified + 11 untracked (Twin + audit docs) |
| Feature worktree | `acf5eea` | `acf5eea`, 75 modified + 69 untracked, later committed as release snapshot |
| Installed version | `1.0.0+acf5eea` | Confirmed by `/api/v1/info` and `DentalLab.Api.exe` FileVersion `1.0.0.0` |
| Dev DB migration | M101 | Confirmed `20261108161343_M101_QualityIntelligence` |
| Installed path | Per-user | `C:\Users\sydev01\AppData\Local\Programs\DentalLabOS` |
| Service | None | Confirmed: app runs as a per-user process, not a Windows service |
| Port | 5199 | Confirmed listening |
| Installer | Custom PowerShell copy | `Start-DentalLab.ps1` + manual app/frontend layout; no registered uninstaller |

The installed app was **not** a service-based ProgramData deployment described by the older `Install.ps1`; it was a per-user manual layout. The new installer was designed for the actual topology.

---

## 3. Current Repository State (at release freeze)

### 3.1 Canonical release source

- Worktree: `C:\Users\sydev01\.local\share\opencode\worktree\897258\proud-wolf`
- Branch: `release/dentallab-os-1.1.0`
- Release commit: `ca609e7136b4cefa6afea6021ca5e0a7e2ad085a`
- Tag: `v1.1.0` (annotated, local only)
- Source baseline: `acf5eea` + committed release snapshot
- Release branch was **clean** at artifact build time.

### 3.2 Preserved non-release work

- **A / main Twin snapshot:** branch `snapshot/master-twin-20261108`, commit `e0c9a63`. Contains untracked Twin/M97 changes from the main checkout. Not merged into 1.1.0 because its M97 migration conflicts with the feature chain.
- **Post-freeze Automation work:** Prompt 28 / M104 changes appeared in the worktree after the release tag. They are **not committed and not included**. Preserved under:
  `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\post-freeze-automation`
  (status, diff patch, untracked source/UI/tests and migration copy).
- **No branch, worktree, or user file was deleted.**

### 3.3 Git safety

- No `git reset --hard`, `git clean -fd`, or forced worktree removal was used.
- No remote push.
- No production deployment.
- A full Git bundle of all refs was written to:
  `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\git\dentallab-all-refs-postrelease-20261108.bundle`

---

## 4. Prompt Execution Status

Full machine-readable matrix: `docs/audits/DENTALLAB-OS-PROMPT-EXECUTION-MATRIX.csv`.

| Prompt range | Status |
|---|---|
| 01–16 | Execution Completed / Verified via release evidence; exact prompt texts were not accessible in this session, so titles are mapped to the corresponding feature implementations. |
| 17 | Collaborative 3D Review — Completed and included. |
| 18 | Laboratory Digital Twin — executed in `master`, preserved in snapshot `e0c9a63`; **not** included in 1.1.0 due M97 migration collision and lack of installed-build proof. |
| 19–26 | Completed in the feature worktree and included (CAD/CAM, Presentation, Copilot, Intake, Workflow, Documents, Forecasting, Quality Intelligence). |
| 27 | Knowledge Assistant — completed (M102), included; 6 targeted tests passed. |
| 28 | AI Automation Builder — **Running** in a concurrent post-freeze workstream (M104); **not included**. |
| 29–30 | Queued; no new execution. |
| 31–50 | **Not Supplied**; no implementation was attempted. |

**Prompt status and Feature status are separate.** An executed prompt can still leave a feature Partially Implemented (e.g., 18, 19–22); a queued prompt does not become implemented because a UI exists.

---

## 5. Git Branch Analysis

| Ref | Commit | Role |
|---|---|---|
| `master` | `0488c56` | Main checkout; dirty Twin work |
| `snapshot/master-twin-20261108` | `e0c9a63` | Snapshot of master Twin changes |
| `feature/product-suite-mp01-mp17` | `acf5eea` | Feature baseline |
| `release/dentallab-os-1.1.0` | `ca609e7` | Release source; tag `v1.1.0` |
| `master-complete` | `aef5cfd` | Historical feature milestone |
| `backup/master-local-pre-feature` | `0cfca47` | Historical backup |

- Merge base: `0488c56`.
- Feature branch is a descendant of master; the release branch is a descendant of `acf5eea`.
- A’s Twin M97 and B’s M97–M104 are **different migrations with the same M-number prefix**. They were not merged.
- Release artifact was built from the clean release commit; the post-freeze M104 work is outside the tag.

---

## 6. Worktree Reconciliation

- **A** (main): master restored; Twin changes preserved on `snapshot/master-twin-20261108`; audit docs remain untracked in the main checkout.
- **B** (feature): dirty work committed as release snapshots (`bb6c089`, `e4ba159`, `2ae9922`, `d52cd27`, `8f2c348`, `d551d2d`, `de385e5`, `ca609e7`), then tagged.
- **Post-freeze**: M104 Automation changes remain in B working tree, visibly separated from the tag; backup copy exists.
- **No worktree deleted.**

---

## 7. Canonical Source Selection

**Selected: B / release/dentallab-os-1.1.0 at `ca609e7`.**

Rationale:
1. It contains all MP01–MP27 features present in the installed product.
2. It has the M97–M103 migration chain already applied in Dev.
3. It builds, typechecks and passes the full integration suite on a fresh DB.
4. It produced the installer that upgraded the existing installation.
5. A/Twin is preserved separately but cannot be included without a migration renumber/merge and additional verification.

---

## 8. Database Analysis

| Item | Value |
|---|---|
| Provider | Microsoft SQL Server 2019 Enterprise (15.0.2000.5), compatibility 150 |
| Product DB | `DentalLabOs_Dev` |
| Size before backup | 656 MB |
| Recovery model | FULL |
| Previous migration | `20261108161343_M101_QualityIntelligence` |
| New migrations | `20261108180753_M102_KnowledgeAssistant`, `20261108184711_M103_UniqueEmail` |
| Migration operation types | M102: create `knowledge.KnowledgeAnswerFeedbacks`; M103: replace non-unique `EmailIndex` with filtered unique `UX_Users_NormalizedEmail` |
| Destructive operations | None on data; M103 drops only the old non-unique index |
| Applied after upgrade | M102 and M103 confirmed in `__EFMigrationsHistory` |

Duplicate normalized emails were checked before M103: **0 duplicate groups** in Dev; the unique index was created successfully.

---

## 9. Migration Analysis

- M102 is additive (new feedback table + indexes).
- M103 replaces the Identity email index with a **filtered unique** index. This is a schema correction for concurrent invitation acceptance; it does not delete rows.
- No `DROP TABLE`, `TRUNCATE`, or data rewrite was present in the upgrade script.
- The installed app’s `--migrate` path was executed by the installer helper and returned exit code 0.
- The database was **not** reset, dropped, or reseeded.

---

## 10. Build Environment

| Component | Version |
|---|---|
| .NET SDK | 10.0.402 |
| Target | net10.0 |
| Runtime identifier | win-x64, self-contained |
| Node.js | v26.4.0 |
| npm | bundled with Node 26.4 |
| React/Vite | React 19 / Vite 7 |
| Installer compiler | Inno Setup 6.7.3 |
| OS | Windows 10.0.26100 x64 |

---

## 11. Backend Release

- `dotnet publish src/DentalLab.Api/DentalLab.Api.csproj -c Release -r win-x64 --self-contained true`
- Result: success; executable `DentalLab.Api.exe`; ProductVersion `1.1.0+ca609e7`.
- Publish output: 504 files, 204.7 MB.
- Development configuration was **excluded** from the stage; existing installed config is preserved by the installer.
- No secrets were added to the package or report.

---

## 12. Frontend Release

- `npm run build`: success; 61 files, 6.1 MB; Vite warns about the large index chunk (pre-existing).
- `npm run typecheck`: pass.
- `npm run check:i18n`: pass (`4329 base keys + assistant keys × 4 locales, 0 problems`).
- `npm run test:unit`: **27/27 passed**.
- New pages included: Copilot, Intake, Workflow Intelligence, Document Intelligence, Forecasting, Quality Intelligence, Knowledge Assistant, CAD/CAM, Case Presentation.

---

## 13. Test Results

| Suite | Result |
|---|---|
| Backend build (Debug/Release) | Success; 0 errors; test-only analyzer warnings |
| Unit tests | **383 passed / 0 failed** |
| Architecture tests | **10 passed / 0 failed** |
| Full integration tests (fresh DB) | **673 passed / 0 failed**, 3m39s |
| Targeted Knowledge Assistant | **6/6 passed** |
| Targeted identity race | **1/1 passed after M103** |
| Frontend unit | **27/27 passed** |
| Frontend typecheck | Pass |
| i18n | Pass |
| Full Playwright suite | **Not run** (limitation; installed UI smoke covered 8 desktop + 1 mobile page) |
| Installer compile | Success |
| Installer test install/uninstall | Success (test AppId; no postinstall) |
| Actual Windows upgrade | Success |
| Health check | 200 / Healthy |
| Login + org session | Success |
| Asset authorization/download | Success (3 assets, downloaded 70 bytes from an org with assets) |

The earlier full-suite instability from the audit was not reproduced on the fresh `DentalLabOs_Release_Test_Final` database: all 673 tests passed.

---

## 14. Installer Technology

- **Old installer:** custom PowerShell per-user layout (`Start-DentalLab.ps1` + copied app/frontend); no `Setup.exe`, no uninstall registration, no upgrade logic.
- **New installer:** Inno Setup **6.7.3**, official release `is-6_7_3` (jrsoftware/issrc). It was already installed and is the latest stable referenced by the official package metadata; no forced toolchain upgrade was needed.
- **Style:** per-user, `PrivilegesRequired=lowest`, no UAC/admin, no Windows service.
- **Layout:** `{localappdata}\Programs\DentalLabOS`, with `app`, `frontend`, `tools`, shortcuts and uninstaller.
- **Upgrade behavior:** stops only the installed `DentalLab.Api.exe` path, preserves configs/data, replaces binaries/frontend, runs migration, starts app and waits for health.
- **Uninstall:** stops the app, removes installed binaries/shortcuts; configuration is protected with `uninsneveruninstall`; data directory is outside the install root and is not deleted.
- **Signature:** **NotSigned** — no code-signing certificate was available. This is disclosed, not hidden.

**Artifact:** `artifacts/releases/1.1.0/DentalLabOS-Setup-1.1.0.exe`  
**SHA-256:** `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1`

---

## 15. Installer Toolchain Version

| Item | Value |
|---|---|
| Tool | Inno Setup 6 |
| Installed version | 6.7.3 |
| Official source | `https://github.com/jrsoftware/issrc/releases/tag/is-6_7_3` |
| Latest stable status | 6.7.3 (official release; winget package also 6.7.3) |
| Compile result | Successful |
| Compiler path | `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe` |

---

## 16. Existing Windows Installation

| Item | Before |
|---|---|
| Product | Morvariz |
| Version | 1.0.0+acf5eea |
| Install path | `C:\Users\sydev01\AppData\Local\Programs\DentalLabOS` |
| App path | `...\DentalLabOS\app\DentalLab.Api.exe` |
| Frontend | `...\DentalLabOS\frontend` |
| Data | `...\DentalLabOS\data` (`files`, `logs`) |
| Service | None |
| Port | 5199 |
| Database | `DentalLabOs_Dev` (SQL Server) |
| Config | `appsettings.json`, `appsettings.Development.json` |
| Uninstall entry | None (manual install) |
| Process | `DentalLab.Api.exe` PID 8060 |

---

## 17. Upgrade Architecture

The upgrade is a **per-user in-place binary/frontend replacement** with data/config preservation:

1. `PrepareToInstall` runs `Stop-DentalLab.ps1` against the install path only.
2. Inno copies staged `app` and `frontend`, excluding all `appsettings*.json`.
3. Existing `appsettings.json` is preserved; existing `appsettings.Development.json` is untouched.
4. `Initialize-DentalLab.ps1` runs `DentalLab.Api.exe --migrate` using the existing environment/config.
5. The helper starts the new app hidden, waits for `/health/ready`, and writes `install.json`.
6. Inno registers the uninstaller and shortcuts.

No Windows service is created; no admin rights are required.

---

## 18. Backup Verification

| Item | Evidence |
|---|---|
| Backup ID | 20261108-pre-release |
| DB backup | `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\db\DentalLabOs_Dev_pre-1.1.0_20261108.bak` |
| DB backup bytes | 74,592,256 |
| DB backup SHA-256 | `1470E228E028154B8B05771023582492E6A84D7C292B928CCAA91BDD0B28E5C1` |
| Backup verification | `RESTORE VERIFYONLY ... WITH CHECKSUM` succeeded |
| Scratch restore | Restored to `DentalLabOs_Dev_RestoreCheck_20261108`; counts matched (8,732 orgs / 9,302 users / 5,809 cases / 1,023 assets); scratch DB dropped |
| App backup | `...\app-before` (569 files, 210.5 MB) |
| Data backup | `...\data-before` |
| File-store backups | Dev 5,527 files / 42 MB; B test store 1,259 files / 748.1 MB |
| Configuration preservation | SHA-256 of `appsettings.json` and `appsettings.Development.json` identical before/after |
| Asset preservation | All **983/983** active asset storage keys present in installed data store |

---

## 19. Installation Results

- Installer exit code: **0**.
- Installer log: `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\installer-upgrade.log`.
- Inno log: installation succeeded; postinstall helper exit code 0; no restart required.
- Installed file version: `1.1.0.0`; ProductVersion `1.1.0+ca609e7`.
- Installed app process: PID 8512 after launcher test (installer had started PID 15340; both same version).
- Uninstall registry entry: `Morvariz 1.1.0`, install location correct.
- Shortcuts: desktop and Start Menu target `Start-DentalLab.cmd` in the install root.
- `install.json` records version 1.1.0, gitShort ca609e7, data dir, API URL.

---

## 20. Health Checks

| Check | Result |
|---|---|
| `/health/live` | Healthy (self check) |
| `/health/ready` | **200 “Healthy”** |
| SQL | Reachable |
| File store write probe | Healthy |
| Outbox lag | Healthy |
| `/api/v1/info` | `1.1.0+ca609e7136b4cefa6afea6021ca5e0a7e2ad085a`, Development |
| Process running | Yes |
| Port 5199 | Listening |

---

## 21. Smoke Test Results

Fresh installed UI, 1440×900 and 390×844, synthetic Dev data:

| Page | Result |
|---|---|
| Login / org session | Success |
| Dashboard | Success; real counts |
| Cases | Success |
| Case Detail | Success; “Case presentation” and “Ask Copilot” present |
| Digital Studio | Success; empty model state |
| Copilot | Success; deterministic-engine labels visible |
| Knowledge Assistant | Success; evidence/search UI visible |
| Document Intelligence | Success |
| Quality Intelligence | Success |
| Mobile Dashboard | Success |

- 9 page captures, 9 console/network failures; all failures were the known auth-bootstrap `effective-permissions` 401 that recovers after silent refresh. No page crash, no data error, no 500 in the installed build.
- One earlier Twin 500 belonged to the pre-release main tree; Twin is not in 1.1.0.

---

## 22. Data Preservation Verification

| Data category | Before | After | Result |
|---|---:|---:|---|
| Organizations | 8,732 | 8,732 | Preserved |
| Users | 9,302 | 9,302 | Preserved |
| Memberships | 9,256 | 9,256 | Preserved |
| Clinics | 4,710 | 4,710 | Preserved |
| Cases | 5,809 | 5,809 | Preserved |
| Production tasks | 1,677 | 1,677 | Preserved |
| Digital assets (all / active) | 1,023 / 983 | 1,023 / 983 | Preserved |
| Invoices | 441 | 441 | Preserved |
| Inventory items | 1,155 | 1,155 | Preserved |
| Equipment | 71 | 71 | Preserved |
| Audit events | 87,909 | 87,911 | +2 expected from upgrade/login activity |

All 983 active asset records have their files in `%LOCALAPPDATA%\DentalLabOS\data\files` (5,527 files, 42 MB).

---

## 23. Rollback Readiness

- Previous app directory, data directory, and DB backup exist and are verified.
- Rollback guide: `release/ROLLBACK-GUIDE.md`.
- DB backup was successfully restored to a scratch database and integrity counts matched.
- The previous binary rollback itself was **not executed** on the live database, because that would introduce unnecessary risk after a successful upgrade. The guide and backups are ready.
- Migration M102/M103 are additive/index-only; a restore from the pre-upgrade backup is the authoritative fallback.

---

## 24. Release Artifact Inventory

| Artifact | Path | SHA-256 / size |
|---|---|---|
| Installer | `artifacts/releases/1.1.0/DentalLabOS-Setup-1.1.0.exe` | `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1` / 59,199,822 bytes |
| Release manifest | `artifacts/releases/1.1.0/DentalLabOS-Release-Manifest.json` | — |
| Checksums | `artifacts/releases/1.1.0/DentalLabOS-Checksums.sha256` | — |
| Release notes | `release/RELEASE-NOTES.md` | — |
| Rollback guide | `release/ROLLBACK-GUIDE.md` | — |
| Test installer | worktree `artifacts/releases/1.1.0/DentalLabOS-Setup-TEST.exe` | test only; not a production artifact |
| Version manifest | installed `app/version-manifest.json` | 565 files |
| Git tag | `v1.1.0` → `ca609e7` | — |

**Signature:** NotSigned. No code-signing certificate exists; no signature claim is made.

---

## 25. Remaining Defects

### P0 / release-blocking for a future release
- Post-freeze **Prompt 28 / M104 Automation Builder** is actively changing the release worktree and is not verified; do not mix it into 1.1.0.
- Twin remains excluded and its M97 collides with the feature chain.
- No CI pipeline and no staging/production environment.
- Installer is unsigned.

### P1
- Auth-bootstrap 401 on hard navigation/reload (recovers, but noisy).
- No full Playwright gate on the current installed build.
- Fresh-install postinstall/migration path not exercised end-to-end (file deployment/uninstall tested; actual upgrade path exercised).
- No Windows service / no multi-user server mode.
- Prompt 29–30 queued; features partially/not implemented.
- Prompt 31–50 not supplied.

### P2
- Installer uninstall intentionally preserves configuration (may leave `appsettings.json` and empty dirs).
- Old manual Start Menu shortcut `Morvariz (Local).lnk` remains alongside the new shortcut.
- No code signing/SmartScreen reputation.
- Release notes are concise; no full customer-facing changelog.

---

## 26. Remaining Features

The detailed 50-feature status remains in:
`docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`

Release-specific changes:
- Prompt 27 (Knowledge Assistant) is now included and passes 6 targeted tests.
- Prompt 28 (Automation Builder) is **Running / not included**.
- Prompt 29–30 remain queued.
- Prompt 31–50 remain **Not Supplied**; no scope was invented.

---

## 27. Final Release Acceptance

| Gate | Result |
|---|---|
| Source integrity | **PASS** — release commit ca609e7, tag v1.1.0, clean artifact build; post-freeze work separated |
| Build integrity | **PASS** — backend/frontend release builds |
| Test integrity | **PASS** — unit 383, arch 10, integration 673/673, frontend 27, typecheck/i18n |
| Database integrity | **PASS** — backup + verify + scratch restore; M101→M103 |
| Installer integrity | **PASS** — Inno 6.7.3, compile, test install/uninstall, hash |
| Windows upgrade | **PASS** — installed, health 200, version 1.1.0+ca609e7 |
| Data preservation | **PASS** — counts/configs/assets preserved |
| Smoke test | **PASS with known 401-bootstrap noise** |
| Full E2E suite | **NOT VERIFIED** — limitation |
| Code signing | **FAIL/UNSIGNED** — certificate unavailable |
| Post-freeze work | **NOT INCLUDED** — Prompt 28 active |

**Final status: `RELEASED_AND_INSTALLED`** for Morvariz 1.1.0.  
This is not a claim that all 50 features are complete or that Prompt 28 is included.
