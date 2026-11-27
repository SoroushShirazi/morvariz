# Visual Evidence (MP06)

`docs/product/global-multilingual-experience/evidence/` (real app, Test stack, seeded orgs, 1440×900 unless noted):
- `dash-ar.png` — AR dashboard RTL: Arabic-Indic digits, **Gregorian** date (نوفمبر ٢٠٢٦), mirrored nav, LearnLink "تعلّم المنتج", Latin identifiers (0912…, Ctrl K) LTR-isolated.
- `dash-de.png` — DE dashboard LTR with refresh timestamp, no clipped compounds.
- `cases-en.png` — EN cases list LTR.
- `queue-de.png` — DE queue with long headings ("Fälligkeitsdatum", "Alle Status") fitting without overflow; "Produktlernen" link fits.
- `dash-mobile-ar.png` — AR 390px mobile RTL.
- `dash-mobile-de.png` — DE 390px mobile LTR with bottom nav + first-run hint, no clipping.
- `form-validation-ar.png` — AR login with wrong password: localized auth error title ("فشل تسجيل الدخول…") + stable correlation ID in LTR isolation (Problem-contract honesty: localized title, machine-readable reference).
Prior MP-batches evidence reused by reference: MP03 `wave-pal-ar/de` palettes, MP03 `wave-pal-fa-mobile`, MP04 FA/DE dashboard shots (all inspected, no regressions from this wave's shared-component edits — full suites re-run green).
Inspected: no clipping/overflow, correct mirroring, readable typography per script, native-button focus, charts unchanged (hand-rolled CSS/SVG keep chronological order).
