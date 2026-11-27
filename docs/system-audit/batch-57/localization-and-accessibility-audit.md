# Localization & Accessibility Audit

Classification: VERIFIED (4 locales compile-gated; a11y preserved; no WCAG claim)

English/Persian/Arabic/German with `fa`-key parity enforced at compile time (`tsc` clean in-batch); RTL (fa/ar) vs LTR via `documentElement`; `Accept-Language` sent per call; backend `fa|en|ar|de` with `?locale=` override + fallback en. Dates/numbers/currency per locale formatters; validation/error/dialog/nav/long-text copy present in all four (no missing-key possibility by construction). Focus management, roles/labels, keyboard/arrow navigation, touch targets, reduced-motion CSS + behavior pauses, contrast tokens — unchanged (zero `frontend/` diffs). No date-algorithm changes. No WCAG/regulatory conformance claimed (requires formal assessment — DECISION REQUIRED, unchanged).
