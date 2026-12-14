# Favorites & Shortcuts (MP02)

Module pins (pre-existing, Batch107): star toggles, max 6, Pinned section, persist + reload verified (mocked suite).

Favorite records — Wave E, IMPLEMENTED + tested (this doc supersedes the earlier deferral once the design below proved buildable without new endpoints):
- Star button on Case detail + Clinic detail headers (`FavoriteButton`, controlled, persisted-state — never an optimistic guess).
- Org-scoped store (`navFavorites`, cap 12): `{org, type: 'case'|'clinic', id, title, at}`; unknown types/shapes dropped, never repaired.
- User-authored titles only (never server data): a stale label cannot leak anything the viewer couldn't already open — opening always goes through the real page (honest 404/403 there).
- Type-level permission gating at render (`cases.read` / `crm.read`, same fail-open semantics as nav): revoked modules hide their favorites instead of showing labels.
- Account "Favorite records" section grouped by type with per-item remove; invalid entries filtered at read.
- Verified E2E: star → reload persists → Account opens the record → remove → gone; storage keyed per org (no cross-org leak).
- Deliberately NOT built: materials/equipment favorites (lower workflow value; same pattern applies if needed), server-side sync (no backend store exists), batched existence pre-check (rejected: extra reads per render for little gain over the page-level enforcement already proven).
