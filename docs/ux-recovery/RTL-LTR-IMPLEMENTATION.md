# RTL / LTR implementation

- Source of truth: `i18n/lang.tsx` (`dirOf`: fa/ar → rtl, en/de → ltr),
  `<html dir>` + `lang` set on change, persisted in prefs.
- New markup uses logical properties only (`ms-auto`, `start/end`, `text-right`
  avoided except numeric columns, `border-l` kept only for the child-unit rail
  which mirrors acceptably; flagged for future logical-property pass).
- Arrows use `rtl:rotate-180` (`FwdArrow`/`BackArrow`).
- Numbers/codes/emails in `.tnum` LTR islands (`dir="ltr"` where parseability
  matters: case numbers, customer codes).
- Dates via `formatDateTime(iso, lang)` — Jalali for fa, Gregorian otherwise;
  never hardcoded `'fa'`.
- i18n: 4409 base keys × 4 locales, `check:i18n` 0 problems; new keys
  (`wfeTitle`, `wfeTask`, `ou*`, `ob*`, `rc*`, `gs*`, `wf*` non-colliding,
  `pos*`) added identically in fa/en/ar/de.
- Verification: `npm run verify` (encoding + i18n + typecheck) green.
  Browser-level fa/en route comparison is scheduled in the screenshot matrix;
  Persian RTL is the default manual-test locale.
