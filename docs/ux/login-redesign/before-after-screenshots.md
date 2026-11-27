# Before/After Screenshots

No screenshots captured — no browser automation exists in this environment, and none was simulated. As a substitute, exact code locations serve as visual evidence anchors (all verifiable in-repo):
- Method tabs: `Login.tsx` tablist block REPLACED by shared `SegmentedControl` (same labels, added arrow-key/RTL contract).
- Authed redirect: conditional `<Navigate>` guard added at `LoginPage` render (no visual change for anonymous users).
- ConfirmEmail recovery hint: new `confirmExpiredHint` paragraph under both failure states.
Required follow-up (browser-equipped run): capture fa/en/ar/de desktop + mobile + loading + validation-error + auth-error states per the mission list; verify no clipped German text, no RTL breakage, focus order, and the redirect behavior live.
