# RTL/LTR & Localization Release Audit (Batch109)

Verified live: EN desktop (L sidebar, L drawer), FA desktop (R sidebar, R drawer), FA tablet drawer (right), FA mobile (drawer + bottom nav mirrored), Studio FA (toolbar/panels mirrored, canvas neutral), dashboard FA + mobile FA. Typography: locale fonts, no Latin letterspacing on Persian, `tnum` numerals, Jalali date on FA home (`نمای عملیات`, Thursday Nov 5 → Persian date rendered).

No hardcoded user-facing strings found in pages (sub-agent grep over `pages/*.tsx`: only `TextInput` hint placeholders like "11"/"A2"/"0.00", technical codes, URLs). Currency/amounts use stored ISO codes; units from validated allowlists; dates via `Intl` locale. Language switch preserves route + input (providers persist prefs; no known context corruption — switching exercised across evidence runs EN↔FA).

ar/de strings ship but are NOT release-verified (EN/FA only for V1 — stated limitation, not a claim).
