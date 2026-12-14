# Localization Report (4 Locales, Verified by Compiler)

Coverage: `strings.ts` — fa master; en/ar/de `Record<keyof typeof fa, string>` (missing key = `tsc` failure; verified green after adding 9 keys × 4 locales in this batch). `Accept-Language`/per-user locale sent per request; backend `?locale=`/header with `en` fallback.
New keys this batch (all 4 locales, placed with related keys near `toolbarDisplay`): `unavailable`, `inactive`, `sku` (=`SKU` in all locales — standard abbreviation, not a translation gap), `viewIso/viewFront/viewLeft/viewRight/viewBack/viewTop` (fa: نمای جلو/…؛ ar: أمامي/يسار/يمين/خلفي/أعلى + أيزو; de: Vorne/Links/Rechts/Hinten/Oben + Iso).
RTL/LTR: `dir` on `<html>`, logical properties throughout, `dir=ltr` islands for numerals/code/teeth, arrows auto-mirrored (`FwdArrow/BackArrow`, pager arrows fixed this batch). Dates/numbers/currency via `Intl` locale formatters (`fa-IR/ar-SA/en-US/de-DE`).
No hardcoded user-facing strings added (the two pre-existing hardcoded `title`/`SKU` cases were keyed, not left). Long-text wrapping: flex `min-w-0 truncate` guards verified in list cells. German compound length risk noted but not observed broken (no wrapping override needed; revisit with visual QA).
WCAG: not claimed (no formal audit in this environment).
