# 10 — PWA Verification (Delta; base decision C in finalization PWA report)

## Code state re-verified this phase
- `frontend/public/sw.js`: `CACHE_VERSION morvariz-v4`, activate filter `startsWith('morvariz-')` (fix held —
  old `dentallab-os-` mismatch gone). No other SW edits. No stacks restarted by agents (registration path untouched).
- Manifest + icons + `index.html` links: unchanged from audit (valid, wired, assets shipped in `dist/`).
- No `beforeinstallprompt` UI (by design); no push; no wrapper/APK/IPA (correct — none authorized/required).

## Checks performed (no device available)
- Static: SW strategy re-read (install skipWaiting / nav network-first→cached-shell→honest-503 / static cache-first /
  /api+/health+non-GET+cross-origin bypass / versioned caches). HTTPS-at-proxy + MIME assumptions re-stated, not re-proven.
- Automated: none run (no Lighthouse/DevTools/curl proofs this phase).

## Explicitly NOT verified
On-device Android install/standalone/launch/offline/update; iOS Add-to-Home/standalone/splash/icon/relaunch;
offline-shell reload after v4; `curl -I` MIME (`manifest`/`sw.js`) + TLS-at-proxy; maskable safe-zone padding;
sub-path hosting (expected fail by construction). No claim beyond code-state.

## Status + checklist
**NOT VERIFIED** (code fix applied, device/service proofs pending). Device checklist: install prompt/standalone/splash/
icon/offline-shell/nav/auth/session/offline/update per Android + iOS (see finalization PWA report §8). Do not build
APK/IPA/TWA. Next: staging curl + Lighthouse + one Android + one iOS pass, then flip to VERIFIED-scoped (platform-limited).
