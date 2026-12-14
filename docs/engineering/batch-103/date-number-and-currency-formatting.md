# Date, Number & Currency Formatting (Batch103)

Display: `formatDateTime` with prefs (Jalali where supported — behavior preserved, no algorithm change); ISO strings never shown raw; API receives ISO, never localized display strings. Numbers: `.tnum` islands; `0.####`/`0.00` presentation only; units always labeled (never converted); currencies per-line with code (never mixed/converted); decimals from backend strings preserved (no float round-trip in audited paths). Sorting/filtering use raw values, not formatted text. Verified in finance/catalog/inventory/chart specs.
