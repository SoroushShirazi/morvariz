# Persistence Design (MP02 — client-side; no server persistence added)

No backend tables, entities, or migrations: the existing product has no user-preference store, and inventing one is disproportionate to per-device UI preferences (decision recorded; server sync is Post-V1).

Client store (`theme/prefs.ts`, user-scoped `dl.<base>[:sub]`, malformed→defaults):
- `navLanding: '' | NavLabelKey` — validated against LANDING_OPTIONS on read; invalid → home.
- `navRecent: RecentEntry[]` (`{org, key, at}`) — shape-validated, unknown keys dropped, per-org cap 8, global cap 24, org-scoped reads; clear = filtered rewrite.
- `navFavorites: FavoriteRecord[]` (`{org, type: 'case'|'clinic', id, title≤120, at}`) — type allowlist, per-org cap 12; title is user-authored metadata, never server data.
- Pre-existing: `navPins` (≤6 keys), `navCollapsed` (bool); same conventions.
Lifecycle: anonymous fallback keys → scoped keys after login (`dl:prefs-user` + boot restore); logout clears memory token (prefs stay on device, keyed per account); private mode → writes ignored, features degrade to session state. No passwords/tokens/permissions stored. Quota risk negligible (≤ dozens of small rows).
