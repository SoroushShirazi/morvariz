# Morvariz — Deployment & Installation

## Deployment modes (explicit)
1. **Hosted mode (supported today):** ASP.NET Core API + SQL Server run on a
   configured host; browsers and installed PWAs connect over HTTPS. The frontend
   is static output (`frontend/dist/`) served by any static host or the API host;
   the API base is same-origin `/api/v1` by default, overridable at build time
   with `VITE_API_URL`.
2. **Single-laboratory/self-hosted mode (implemented — Track D):** one Windows
   machine runs API + SQL Server + frontend for a single lab. A setup wizard
   builds from `deploy/windows/Build-Installer.ps1`; see
   `docs/operations/installer-wizard.md`. It can install SQL Server Express 2019,
   registers the `DentalLabOs` Windows service, applies migrations, opens the
   firewall, and preserves data on uninstall.
3. **Desktop application mode (not pursued):** no Electron/Tauri wrapper — the
   installed PWA is the app shell (see below). Rationale: the product is an
   online operational system; a native wrapper adds update/signing cost without
   enabling offline data (which has no sync layer).

## Backend configuration (hosted)
- SQL Server 2019+, compatibility 150. Connection string via
  `ConnectionStrings__Default` (environment — never baked into artifacts).
- Apply migrations with `dotnet ef database update` (additive, backward
  compatible; history in `__EFMigrationsHistory`, currently M17).
- Health: `/health/live` (process), `/health/ready` (DB + essentials).
- First-run bootstrap: register → confirm (dev-inbox file locally, provider
  email in production) → create organization → owner membership. **No default
  admin credentials exist anywhere by design** (D-SEC-1).

## PWA — installable application shell (implemented, verified 2026-10-21)
- Manifest: `frontend/public/manifest.webmanifest` (name Morvariz,
  standalone, `/` start/scope, midnight theme, 192/512 any + maskable icons).
- Icons: `frontend/public/icons/` (generated PNGs, brand tile; `apple-touch-icon`
  180 for iOS). Generator was a throwaway SDK script (outside the repo) — to
  regenerate, redraw the same tile and keep filenames/sizes.
- Service worker: `frontend/public/sw.js` (hand-written, versioned
  `dentallab-os-vN` caches). Strategy: cache-first same-origin static assets,
  network-first navigations with cached-shell fallback, **never** `/api/*`,
  `/health*`, non-GET, or cross-origin. Authenticated data never enters
  CacheStorage. Registration only in production builds + secure contexts
  (`src/main.tsx`); dev/HMR is worker-free.
- Online-only honesty: the app has no offline data layer. Offline, the cached
  shell boots and every data call fails with its normal localized error —
  nothing is presented as saved or sent.
- Install: open the hosted HTTPS origin → browser "Install"/"Add to Home
  Screen" (Chrome/Edge desktop+Android; Safari iOS "Add to Home Screen",
  180px icon, standalone launch). HTTPS is MANDATORY for installability
  (loopback http://127.0.0.1 allowed for local verification only).
- Verification: `npm run build` + `npx vite preview --port 4173` +
  `npx playwright test e2e/pwa.spec.ts` (manifest shape, icon bytes,
  shell wiring, SW API-bypass, offline-reload + API-never-stale; skips honestly
  without preview). Result 2026-10-21: 8/8 (desktop+mobile projects).
- Limitations: real-device install (Android/iOS hardware) not yet performed —
  desktop Chrome emulation only. Push notifications not implemented.

## Windows installer (wizard implemented 2026-11-07 — Track D)
- **Wizard:** `deploy/windows/Build-Installer.ps1` builds
  `out/Morvariz-Setup-<version>.exe` with Inno Setup. The wizard collects the
  SQL connection string, HTTP port, and data directory; optionally installs SQL
  Server Express 2019 when `SQLEXPRESS` is missing; applies migrations; registers
  the auto-start `DentalLabOs` service; opens the firewall port; and creates
  localhost shortcuts. Full guide: `docs/operations/installer-wizard.md`.
- Layout: `deploy/windows/` — `Publish.ps1` (self-contained win-x64 publish +
  production frontend bundle into `stage/`), `DentalLabOS.iss` (wizard),
  `Install.ps1` (admin gate, SQL reachability + port checks, copy,
  `appsettings.Production.json` with generated JWT key + OTP pepper + ACL lock,
  `--migrate`, service registration, `/health/ready` polling, install receipt),
  `Uninstall.ps1` (service removal, install-dir removal, data dir + database
  ALWAYS preserved unless explicit `-RemoveData`).
- API support (additive, default-off): `--migrate` command via an
  `IDatabaseMigrator` Application port (arch gate intact — Api never references
  EF); `Frontend:Path` static hosting + SPA fallback that never swallows
  `/api/*` or `/health*` (problem+json contract preserved); opt-in
  `Hosting:WindowsService` (Microsoft package, no third-party service wrapper).
- Data preservation: database stays in operator SQL Server; file store under the
  data dir (outside the install dir); reinstall-over refused while a receipt exists.
- No default credentials: installer generates only the JWT signing key; the first
  operator registers the owner account in the app (bootstrap, no seeded password).
- VERIFIED 2026-10-21 (this machine, non-admin): Publish.ps1 end-to-end (exit 0);
  `--migrate` from the published exe on an empty DB (12/12 migrations, exit 0);
  console-run of the staged bundle — `/health/ready` 200, `/` + `/login` serve
  the shell, unknown `/api/*` and bad login return problem+json (never HTML),
  dev-tools unmapped in Production; all three scripts parse clean under
  Windows PowerShell 5.1 (ASCII-only after an em-dash mojibake broke 5.1 parsing).
- Verified 2026-11-07: `Publish.ps1` stage, Inno Setup compilation
  (`DentalLabOS-Setup-0.4.0.exe`, 59 MB), PowerShell parse of
  `Install.ps1`/`Build-Installer.ps1`. The wizard wraps the same scripts and
  installs SQL Server Express 2019 when `SQLEXPRESS` is missing.
- NOT verified (needs Administrator + clean VM, recorded openly): `sc.exe`
  service create/start/delete on a clean host, SQL Express silent-install path,
  ACL lock path, full Install/Uninstall/upgrade round-trip, reboot persistence,
  LAN firewall behavior, and code signing (no certificate — ships unsigned).
