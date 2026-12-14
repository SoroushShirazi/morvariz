# Mobile Browser Verification (Batch108)

## Verified (real Demo stack, Chromium device profiles)
- 390×844 EN: home + bottom nav + More drawer from the left (`mobile-en-*` batch107 evidence + `demo-fa-tech-mobile.png` for the tech role in FA).
- 390×844 FA: drawer docks/enters from the right; bottom nav order mirrored.
- 834×1112 tablet: icon rail + hamburger topbar + drawer (batch107 re-verified after the trigger fix).
- Touch targets ≥44px (44–56px nav controls), safe-area inset on bottom nav, scroll-lock + focus restore in drawer, no page content hidden behind chrome.

## Not verifiable from here (owner steps, documented in OWNER-DEMO-GUIDE.md)
Physical iPhone/Android: login, case detail, chart pinch/scroll, Studio WebGL on mobile GPUs (desktop verified; mobile gets viewer fallback by design), camera/file upload OS prompts, PWA install prompt, SMS/OTP autofill (OTP is dev-peppered; real SMS is an F-class integration).

## Mobile API connectivity
Proven via LAN IP (page 200 + same-origin `/api/v1/info` 200 through `192.168.100.100:5391`) — the exact request path a phone uses. No `localhost` in any client bundle.
