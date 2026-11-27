# RTL / LTR / i18n Review — fa / en / ar / de

## Verified 2026-11-15

- `check:i18n` clean: 4683 base + assistant/automation keys × 4 locales, 0 problems.
- `tsc` enforces key parity (`Dict` = keyof fa).
- locale.spec covers landing+login rendering, fonts, dir/lang switching and
  persistence across reload in all four languages.
- Logical properties throughout new work (blueprint uses start/end, text-start);
  no letter-spacing on Persian/Arabic by global rule.

## Open (recorded, not assumed)

- Full journey matrix in ar/de (beyond locale smoke): NOT_REVIEWED — queued.
- Mirroring audit for directional icons per screen: spot-checked only; systematic
  pass queued with the mobile/desktop sweeps.
- Translated server-error paths end-to-end: covered for auth; matrix queued.
