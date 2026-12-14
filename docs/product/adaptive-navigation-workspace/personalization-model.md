# Personalization Model (MP02)

Per-account device prefs (existing `theme/prefs.ts` store, two new BASES):
- `navLanding: NavLabelKey | ''` — default '' = workspace home. Validated against `LANDING_OPTIONS` on read (navMeta) and Gate.
- `navRecent: RecentEntry[]` (`{org, key, at}`) — cap 8/org in reads, 24 rows global store; org-scoped reads; invalid entries dropped.
- Existing: `navPins` (max 6, module keys), `navCollapsed` (bool).
Sync: `usePrefsUser` + mount effect (in-memory token restores async). Private mode: writes ignored, features degrade to session-only. No server persistence (no backend store exists; local-only is the documented semantic — consistent with pins/collapse).
