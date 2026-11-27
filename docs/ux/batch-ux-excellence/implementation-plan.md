# Implementation Plan (Executed As Written)

Scope (from matrix P0 + labeled P1s, all frontend-only, no backend/API/DB/auth/tenant changes):
1. PortalOrder `saveAndGo` for all step navigation + `disabled={busy}` on Back buttons (prevents draft-loss + mid-save race). No new strings.
2. Login method tabs → shared `SegmentedControl` (arrow/Home/End, roving tabindex, RTL-aware). No new strings.
3. New i18n keys (fa+en+ar+de, adjacent to related keys): `inactive`, `unavailable`, `sku` (all locales "SKU"), `viewIso/viewFront/viewLeft/viewRight/viewBack/viewTop`.
4. Apply keys: Governance inactive Pill, Reports count title, Inventory 2× SKU headers, Studio preset buttons + titles.
5. Portal pager: `aria-label={t.prevPage/nextPage}` + RTL-aware arrows (Governance pattern).
Validation: `tsc --noEmit` (i18n completeness is compile-enforced), full backend suite (no backend touched — confirm green), existing e2e specs as contracts (Studio wizard/portal/login/governance specs remain valid by construction; not re-run — no browser automation in this environment, stated honestly).
Out of scope (deferred with reasons in matrix): everything requiring new flows, backend changes, or visual verification.
