# RTL/LTR Strategy (MP01)

Single source: `dirOf(lang)` on `<html>`; logical CSS properties everywhere (`inline-start`, `ps/pe`, `start-0`, `border-e`); directional icons only mirrored (`rtl:rotate-180`); 3D/model/measurement values never mirrored (coordinate systems untouched); mixed Persian/Latin truncation-safe; Jalali dates via `Intl` locale; currency ISO codes untranslated.

Verified: sidebar L/R, drawer edge, rail indicator, chevrons, search, tables, dialogs, forms, Studio panels, bottom-nav order — EN + FA (+ batch107 ar/de strings present, EN/FA evidenced). Eyebrow strings come from the same 4-locale dict as nav groups, so Wave 1 is automatically bilingual.
