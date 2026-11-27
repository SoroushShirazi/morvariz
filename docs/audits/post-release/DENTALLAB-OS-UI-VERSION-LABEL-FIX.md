# Morvariz — UI Version Label Fix (same release 1.1.0)

**Request:** show `1.1.0` in the application UI, without the `+e23489c…` build metadata, while keeping the full commit identity in code/API/manifests.

**Result:** corrected 1.1.0 artifact built from commit `ca609e7` and installed over the existing 1.1.0 installation. UI now shows **1.1.0** only on Release and Reliability pages. API and manifests still carry the full build identity.

## 1. What changed

Frontend presentation only:

- Added `frontend/src/utils/version.ts` → `displayVersion()` strips `+<build>` from a version string.
- `frontend/src/pages/Release.tsx` → section hint, large version label and Copy button use `displayVersion`.
- `frontend/src/pages/Ops.tsx` → version hint uses `displayVersion`.

No backend behavior, API contract, database schema, release manifest, or code provenance was removed. `/api/v1/info` still returns the full `1.1.0+<sha>`.

## 2. Final source identity

| Item | Value |
|---|---|
| Version | **1.1.0** |
| Commit | `ca609e7136b4cefa6afea6021ca5e0a7e2ad085a` |
| Branch | `fix/ui-version-label` |
| Final release branch | `release/dentallab-os-1.1.0-final` |
| Tag | `v1.1.0` → `ca609e7` |
| Installed API version | `1.1.0+ca609e7136b4cefa6afea6021ca5e0a7e2ad085a` |
| Installed UI version label | **1.1.0** |

The previous `e23489c` tag/artifact is preserved in Git history and the pre-release backup; the local tag was moved to the corrected 1.1.0 build because the UI label is part of the same release.

## 3. New artifact

| Item | Value |
|---|---|
| Setup | `artifacts/releases/1.1.0/DentalLabOS-Setup-1.1.0.exe` |
| Size | 59,199,822 bytes |
| SHA-256 | `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1` |
| Signature | NotSigned |
| Old artifact | `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\old-artifact\DentalLabOS-Setup-1.1.0-e23489c.exe` (SHA-256 `3a0db98c…`) |

## 4. Installation verification

- Silent upgrade exit code: **0**.
- Postinstall helper exit code: **0**.
- `/health/ready`: **200 / Healthy**.
- Installed file ProductVersion: `1.1.0+ca609e7…`.
- UI Release page: shows **1.1.0**, no `+ca609e7`; Copy button copies `1.1.0`.
- UI Reliability page: version hint shows **1.1.0**, no full SHA.
- Database remains **M103**; no migration was added.
- Data counts unchanged: 8,732 orgs / 9,302 users / 5,809 cases / 1,023 assets (983 active).
- `appsettings.json` and `appsettings.Development.json` hashes unchanged.
- All 983 active asset keys present in the installed file store.
- Frontend typecheck/build: pass.
- Frontend unit: 27/27 pass.
- i18n: pass.

**Screenshots:**
- `docs/audits/post-release/evidence/installed-release-version-1440.png`
- `docs/audits/post-release/evidence/installed-ops-version-1440.png`
- `docs/audits/post-release/evidence/version-display-check.json`

## 5. Remaining limitation

This UI-label correction does **not** add Prompt 28 Automation Builder or any other queued feature. The post-freeze M104 work remains separate and not part of 1.1.0.
