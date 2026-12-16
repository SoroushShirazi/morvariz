# PWA + Android/iOS Report — Decision C (manifest/SW fixes)

## Architecture
Native PWA, hand-written `frontend/public/sw.js` (no Workbox/plugin). Registration in `frontend/src/main.tsx:17-24`
(PROD + secure-context only, `updateViaCache:'none'`, failure swallowed). No Capacitor/TWA/wrapper; no APK/IPA pipeline;
standard PWA needs no binaries — none generated, correctly.

## Manifest: VALID
`frontend/public/manifest.webmanifest` (917 B, parsed): name/short `Morvariz`, id/start/scope `/`, display
`standalone`, theme/background `#0c1226` (matches `index.html:7`), orientation `any`, dir `auto`, lang `fa`,
icons `any` 192+512 + `maskable` 192+512 + `apple-touch-icon` (all exist in `public/icons/` and shipped `dist/icons/`,
byte-identical sizes verified via `dir`). `index.html` links manifest + touch icon + `viewport-fit=cover` + standalone
metas. No `beforeinstallprompt` UI (browser default applies — not a blocker). No push (no PushManager code).

## Service worker: CORRECT strategy, ONE real bug (fixed)
- Install `skipWaiting` (intentional); navigate network-first → cache shell → honest 503 offline; static cache-first
  with fresh guard; `/api/*`, `/health`, non-GET, cross-origin bypassed (no auth payload in CacheStorage); versioned
  `morvariz-*` caches; update check on navigation.
- BUG (fixed, this phase): activate cleanup filtered `dentallab-os-*` but real caches are `morvariz-*` → old versions
  never deleted. Fix: prefix → `morvariz-` + bump `CACHE_VERSION morvariz-v3→v4` (`sw.js:17,37`). No offline E2E proof yet.
- Minor gaps (not blockers): no entry cap/TTL on static cache; no `Cache-Control: no-cache` rule for `/sw.js`
  (relies on `updateViaCache:none`); no in-app update-available flow.

## Build/serving
`public/*` → `dist/*` passthrough verified (manifest+sw+icons+index links intact). Backend serves bundle via
`UseStaticFiles` + SPA fallback excluding `/api`/`/health` (`Program.cs:362-382,503-519`); SW scope `/` preserved.
MIME relies on ASP.NET default provider (`.webmanifest → application/manifest+json`); must confirm in staging with
`curl -sI`. HTTPS terminates at reverse proxy (in-process HSTS absent by design); PWA requires proxy HTTPS +
`isSecureContext` (dev loopback `127.0.0.1` qualifies).

## Per-item decision
- B1 icons exist/wired: NO regen (verify dims 192/512/180 + dist copies).
- B2 maskable padding: maskable files byte-identical to `any` (no safe-zone padding) → VERIFY artwork; regen only if
  bleeds (designer export or `pwa-asset-generator`, verify in DevTools Manifest + install preview).
- C1 SW cleanup: DONE (1-line fix + v4 bump); verify: load v4 → only `morvariz-v4-*` in Cache Storage.
- C2 `/sw.js` freshness: optional reverse-proxy `Cache-Control: no-cache` for `/sw.js` only.
- C3 MIME: VERIFY in staging (`curl -sI …/manifest.webmanifest` must be `application/manifest+json`; DevTools
  Application → Manifest zero errors).
- D1 install UX: none by design (browser default). APK/IPA/TWA: DO NOT GENERATE.

## Android / iOS
- Android: expected installable once C1–C3 + HTTPS confirmed; no evidence yet (no device/emulator, no Lighthouse).
- iOS: Safari Add-to-Home-Screen path (name/icon/standalone/safe-area/viewport present); no `startup-image` splash
  (platform limitation, not defect); push/custom splash unavailable by platform.
- Decision: **C** (code fix applied; staging + device proof outstanding). Claiming A today would be fabrication.

## Remaining validation (staging + device)
`curl -I` manifest MIME + `/sw.js` headers; TLS-at-proxy proof; Lighthouse PWA audit; DevTools Manifest+SW; Android
install/standalone/launch/offline-shell; iOS Add-to-Home/standalone/splash/icon/relaunch; sub-path hosting expected
FAIL by construction (root-hosting constraint: `vite.config.ts` has no `base`, all URLs root-absolute).
