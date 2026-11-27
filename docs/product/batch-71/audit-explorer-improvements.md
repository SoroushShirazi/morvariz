# Audit Explorer Improvements (`AuditPage`)

1. **From/to date filters** (URL-persisted, UTC-day `T00:00:00Z/T23:59:59Z` boundaries,
   lexicographic range guard with inline error) — the backend already supported
   `from/to`; the UI simply never sent them.
2. **Resource column** (desktop table) + resource line (mobile rows): `kind:id-prefix`
   for every entry via a shared `ResourceRef` component.
3. **Safe related-record navigation**: `resourceKind === 'case'` renders a deep link to
   Case 360° (server still authorizes the target); every other kind renders as plain text —
   a link is never a permission grant.
4. **Export honors filters**: full-history export URL now carries the same action/from/to
   filter (previously action-only), still permission-gated server-side with the 2000-row
   cap + truncation note.

Unchanged: 50/page server paging + totals, action free-text filter, timeline/table views,
CSV conventions (formula-guard, BOM), append-only integrity (no edit/delete UI exists or
is claimed), `t.noAuditMatch` empty states.
