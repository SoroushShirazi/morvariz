# Typography & Font Review (Batch103 — fa+en)

Font stacks with Persian-capable fallbacks; weights used exist (no faux-bold dependency); heading hierarchy (h1 per page, verified by `getByRole('heading')` in specs); tabular numbers for IDs/amounts (`.tnum`); line-heights support both scripts; mixed fa/en runs render without breakage (specs run `dl.lang=en` + fa default paths). Numeral formatting via `formatDateTime`/prefs; inputs preserve raw values (no display-string round-trip). No changes needed.
