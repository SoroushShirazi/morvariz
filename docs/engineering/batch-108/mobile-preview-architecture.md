# Mobile Preview Architecture (Batch108)

- `scripts/demo/start-mobile-preview.ps1` starts a second vite on `:5391` with `--host 0.0.0.0`, proxying to the loopback Demo API (`:5399`). The phone loads HTML/JS from the LAN IP and calls `relative /api` — same-origin through vite — so the phone NEVER needs `localhost` and the API port stays private.
- Verified live: `http://192.168.100.100:5391/` → 200, `http://192.168.100.100:5391/api/v1/info` → 200 (same machine via LAN IP; proves binding + proxy path a phone will use).
- Requirements: same Wi-Fi, Windows Firewall allowing inbound TCP on the chosen web port (script tells the owner; does not change firewall itself).
- Responsive shell is Batch107's: bottom nav + More drawer + inline-start drawer side + rail, verified at 390px EN/FA (`demo-fa-tech-mobile.png` + batch107 evidence).
- Mobile limitations (honest): heavy 3D CAD editing is desktop-grade — Studio opens the viewer with asset fallback; file upload/camera work where the OS grants it; no offline caching of private data (no service-worker data caching — see PWA doc).
