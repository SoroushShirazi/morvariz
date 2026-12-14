# UX, Accessibility, and Localization Closeout

Classification: VERIFIED | LIMITATION (counts) | DECISION REQUIRED (WCAG claim)

- Languages (VERIFIED): fa (default, RTL) / en / ar (RTL) / de — `LANGS`, `LOCALES`, `documentElement.lang/dir`, `Accept-Language` header, persisted per-user `dl.lang`, ~1,237 keys/language with missing-key = compile error, `{name}` substitution. E2E locale suite (render + dir + fonts + persist + de→ar flow) green by history; Batch 50 made no copy changes.
- Appearance (VERIFIED with correction): 3 themes (`light|dark|system`), 3 accents (`blue|teal|violet`) + font-scale/density/timezone options. Batch text claiming 7/6 is overclaim — product copy must state 3+3. No 36-combination coverage claimed (no evidence for it).
- Typography/navigation/responsive/keyboard/screen-reader/reduced-motion/login+OTP/error+empty states (VERIFIED by inspection + e2e): focus-visible rings, dialog/menu focus management, roving tabindex, `role=status/alert/dialog`, canvas labels, `aria-hidden` decoratives, `prefers-reduced-motion` CSS + route-fade/scroll/behavioral pauses, axe no-serious-violations (login + workspace en+fa).
- Every user-facing feature traces to a real backend op with authZ + loading/empty/error/success handling (verified in §3; no fake controls — notification prefs explicitly absent rather than faked).
- WCAG: no compliance claimed without assessment (DECISION REQUIRED for any formal audit).
