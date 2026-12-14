# Localization & Accessibility Audit (Batch97)

- i18n: 2186 keys × 4 (fa/en/ar/de), `check-i18n` key-set equal; new `chartOpenFull`/`chartBackToCase` included. Remaining script FAILs are pre-existing only (Studio.tsx, Finance.tsx, Governance.tsx literals) — untouched, documented as P3.
- RTL/LTR: document-dir + logical CSS; LTR islands for IDs/SKUs/FDI codes (`dir="ltr"`); odontogram rows forced LTR (anatomical); Persian number/date via `formatDateTime` + display prefs (no date-algorithm change this batch).
- Terminology: product codes/SKUs/FDI never translated; error titles localized server-side via Accept-Language with stable codes.
- A11y (manual, meaningful): semantic headings verified in specs (`getByRole('heading')`); palette options keyboard-operable with DOM focus; drawer focus restore; `aria-pressed`/`aria-label` on teeth; non-color status via `Pill` text + `StatusText`; reduced-motion respected in shell; dialogs announce via `role=alert`/`ErrorBox`. 3D canvas: Studio route is lazy and supplemented by measurement/asset metadata views (full screen-reader 3D equivalence not claimed — human review item).
- No automated a11y-scan claim; evidence is the executed keyboard/screen-reader-attribute paths above.
