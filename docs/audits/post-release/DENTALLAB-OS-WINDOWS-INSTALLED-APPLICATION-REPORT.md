# Morvariz — Windows Installed Application Report

## 1. Previous installation

| Item | Value |
|---|---|
| Product | Morvariz |
| Version | `1.0.0+acf5eead6b8634f7a1ddbcf7ef271bea0fce5db9` |
| Install path | `C:\Users\sydev01\AppData\Local\Programs\DentalLabOS` |
| Executable | `...\app\DentalLab.Api.exe` |
| Process | `DentalLab.Api.exe` PID 8060 |
| Service | None (per-user process) |
| API/UI endpoint | `http://127.0.0.1:5199` |
| Database | SQL Server `DentalLabOs_Dev` |
| DB migration | M101_QualityIntelligence |
| Config | `appsettings.json`, `appsettings.Development.json` |
| Uninstall entry | None (manual install) |

## 2. Current installation

| Item | Value |
|---|---|
| Product | Morvariz |
| Version | **1.1.0+ca609e7136b4cefa6afea6021ca5e0a7e2ad085a** |
| File version | 1.1.0.0 |
| Install path | `C:\Users\sydev01\AppData\Local\Programs\DentalLabOS` |
| Executable | `...\app\DentalLab.Api.exe` |
| Data path | `C:\Users\sydev01\AppData\Local\DentalLabOS\data` |
| API/UI | `http://127.0.0.1:5199` |
| Health | `/health/ready` = 200, “Healthy” |
| Database | `DentalLabOs_Dev` |
| DB migration | **M103_UniqueEmail** |
| Environment | Development (existing config preserved) |
| Service | None |
| Uninstall entry | `Morvariz 1.1.0` (HKCU) |
| Desktop shortcut | `Morvariz.lnk` → `Start-DentalLab.cmd` |
| Start Menu | `Morvariz\Morvariz.lnk` |
| install.json | present, version 1.1.0 / gitShort ca609e7 |

## 3. Runtime evidence

- `/api/v1/info`: `{"service":"DentalLab.Api","version":"1.1.0+ca609e7...","environment":"Development",...}`
- `/health/ready`: HTTP 200, body `Healthy`.
- Launcher test: stopped the installer-started process, launched `Start-DentalLab.ps1` hidden, health returned 200; new process runs from the installed path.
- Login with the synthetic E2E account succeeded; organization workspace loaded.
- Case list, case detail, Studio, Copilot, Knowledge Assistant, Documents, Quality Intelligence and mobile dashboard were captured.
- Asset API: 3 assets listed; authorized download returned 70 bytes for an org with assets.
- 9 console/network failures in the smoke run, all the known `effective-permissions` 401 bootstrap race; pages recovered after silent refresh. No 500s in 1.1.0.

## 4. Data verification

| Category | Before | After |
|---|---:|---:|
| Organizations | 8,732 | 8,732 |
| Users | 9,302 | 9,302 |
| Memberships | 9,256 | 9,256 |
| Clinics | 4,710 | 4,710 |
| Cases | 5,809 | 5,809 |
| Production tasks | 1,677 | 1,677 |
| Assets (all / active) | 1,023 / 983 | 1,023 / 983 |
| Invoices | 441 | 441 |
| Inventory items | 1,155 | 1,155 |
| Equipment | 71 | 71 |
| Audit events | 87,909 | 87,911 (+2 expected) |

**Config preservation:** SHA-256 of `appsettings.json` and `appsettings.Development.json` identical before/after.

**File store:** 5,527 files / 42 MB; all 983 active asset storage keys present.

## 5. Screenshots

Location: `docs/audits/post-release/evidence/`

- `installed-home-1440.png`
- `installed-cases-1440.png`
- `installed-case-detail-1440.png`
- `installed-studio-1440.png`
- `installed-copilot-1440.png`
- `installed-knowledge-assistant-1440.png`
- `installed-documents-1440.png`
- `installed-quality-intel-1440.png`
- `installed-home-390.png`
- `installed-runtime-observations.json`

## 6. Current status

The application is installed, running, healthy, authenticated, and operating on the preserved Dev database and file store. It is **not** signed, **not** service-based, and does **not** include the post-freeze Prompt 28 Automation work.
