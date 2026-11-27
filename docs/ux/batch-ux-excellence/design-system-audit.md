# Design System Audit

Single system (no duplicate introduced): CSS tokens (`--ink/--bg/--surface/--tint`, `--border[-strong]`, `--accent[-soft/-ink]`, `--on-accent`, `--ok/--warn/--err[-soft]`, `--r-sm/--md/--pill`, `--shadow-1`) consumed via Tailwind arbitrary values; `Page/Section` shells; `Button/SecondaryButton/TextInput/Select(maxLength-free)/Field/Skeleton/Empty/ErrorBox/Dialog/ConfirmDialog/ReasonDialog/Popover/SegmentedControl/Pill/StatusText` in `ui.tsx`.
Typography: page/section/card/body/supporting/label/table/metadata/status/numeric scale via text utilities (`text-sm/xs`, `tnum` tabular numerals incl. `dir=ltr` islands); no arbitrary per-page font-size overrides observed in audited files (sizes flow from the scale).
Color semantics: ok/warn/err/soft variants + tones (`--accent-ink` on soft backgrounds, `dark:` overrides where needed); status conveyed by tone + text label, never color alone (Pill + code text).
Spacing: `gap-2/3/4`, `p-3/4`, page shells consistent; tables `px-3 py-2.5`; dialogs per-component. No systemic over/under-density found in audit scope.
Deviations corrected this batch: none structural. Deviations preserved-as-is (documented in page audit): native `<select>` in CatalogItemDetail/Pricing/ClinicDetail overrides (functional, consistent enough, styled similarly); hardcoded `SKU` → keyed; hardcoded `title="unavailable"` → keyed; `t.remove` mislabel → `t.inactive`.
No new themes/accents/tokens introduced (3 themes + 3 accents stand; "seven/six" was batch-text overclaim, not UI).
