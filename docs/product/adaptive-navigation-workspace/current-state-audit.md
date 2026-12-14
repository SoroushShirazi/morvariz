# Current-State Audit (MP02 Wave A)

Verified in source (not assumed from reports):
- Registry: NAV_GROUPS single source (layout.tsx), 39 dests, permission-filtered via effective-permissions + 403-fallback.
- Prefs infra: user-scoped localStorage keys (`dl.<base>[:sub]`), `usePrefsUser` re-sync, malformed-safe readers. No backend pref store exists.
- Auth: in-memory access token + HttpOnly refresh; org selection at login; Gate routes to active org or portal; no passwordless org-switch endpoint → in-shell switching would be fake; Switch = logout → login selection (existing mechanism).
- Branch: page-level filters only; no global branch context, no branch permissions → correctly NOT built as a switcher (would imply a false security boundary).
- Personalization before MP02: pins (max 6) + collapse + nav search + command palette. Missing: landing pref, recents, favorites-of-record, presets, workspace home (Home is operational dashboard; shortcuts section is the closest).
- No duplicate nav systems; no dead links (Batch109 route audit stands).
