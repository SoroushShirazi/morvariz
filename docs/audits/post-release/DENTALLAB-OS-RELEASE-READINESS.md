# Morvariz — Release Readiness 1.1.0

**Release:** 1.1.0  
**Commit:** `ca609e7136b4cefa6afea6021ca5e0a7e2ad085a`  
**Date:** 2026-11-08  
**Final status:** `RELEASED_AND_INSTALLED` (local per-user Windows)

## Gate summary

| Gate | Result | Evidence |
|---|---|---|
| G1 Source integrity | **PASS** | release branch clean at build; tag `v1.1.0`; snapshot backup; no destructive Git |
| G2 Build integrity | **PASS** | backend publish success; frontend build success; self-contained win-x64 |
| G3 Test integrity | **PASS** | unit 383/383; arch 10/10; integration 673/673; frontend 27/27; typecheck/i18n |
| G4 Database integrity | **PASS** | full backup + verify + scratch restore; M101→M103; counts preserved |
| G5 Installer integrity | **PASS** | Inno 6.7.3; setup 59,199,822 bytes; SHA-256 recorded; test install/uninstall |
| G6 Windows upgrade | **PASS** | in-place upgrade; health 200; version 1.1.0+ca609e7; data/config preserved |
| G7 Release acceptance | **PASS with documented limitations** | installer unsigned; full Playwright not run; fresh-install postinstall not fully exercised; Prompt 28 not included |

## Artifact verification

| Artifact | Value |
|---|---|
| Setup | `artifacts/releases/1.1.0/DentalLabOS-Setup-1.1.0.exe` |
| SHA-256 | `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1` |
| Size | 59,199,822 bytes |
| Installer version | 1.1.0 |
| Signature | **NotSigned** |
| Tag | `v1.1.0` → ca609e7 |

## Test results

```
Backend build:        Success (0 errors; analyzer warnings only)
Unit:                 383 passed / 0 failed
Architecture:         10 passed / 0 failed
Integration:          673 passed / 0 failed (fresh DentalLabOs_Release_Test_Final, 3m39s)
Frontend unit:        27 passed / 0 failed
Frontend typecheck:   Pass
i18n:                 4329 base keys + assistant keys × 4 locales, 0 problems
```

## Windows verification

- Previous: 1.0.0+acf5eea, M101.
- New: 1.1.0+ca609e7, M103.
- Health: `/health/ready` 200.
- Auth/login: pass.
- Data: all business counts preserved; assets 983/983 present.
- Config: SHA-256 unchanged.
- Normal shortcut launcher: pass.

## Limitations / not verified

- Full Playwright E2E suite was not rerun on the installed build.
- Fresh-install postinstall/migration path was not exercised end-to-end; file deployment/uninstall was.
- No repair/interrupted-install/migration-failure/rollback live drill.
- Installer is unsigned.
- No CI pipeline, staging, production, monitoring, or on-call ownership.
- Prompt 28 / M104 Automation Builder is a concurrent post-freeze workstream and is **not** in 1.1.0.
- Prompts 29–30 queued; 31–50 not supplied.

## Recommendation

Use 1.1.0 as the current local installation. Do **not** ship the post-freeze M104 Automation work without a new version, full tests, migration review, installer rebuild, and a separate upgrade verification.
