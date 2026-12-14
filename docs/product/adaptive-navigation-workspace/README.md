# Adaptive Navigation & Personalized Workspace (MP02) — README

Wave plan executed (each wave verified before the next):
- Wave A (discovery + audit): verified existing prefs (theme/font/tz/lang/accent/density/workbench/navCollapsed/navPins), login-with-org-selection, Gate routing, no branch switcher (page-scoped by design), no landing pref, no recents, no favorite records, no presets. Baseline: Batch107/109 shells.
- Wave B (landing + org context): `navLanding` pref + Account workspace section + Gate redirect with fallback.
- Wave C (recents + continue working): `navRecent` journal + sidebar Recent + Home strip + clear control.
- Wave D (switch affordance): Account org list with current marker + Switch (logout → login selection, the existing secure mechanism).
- Wave E (favorite records): star on Case/Clinic detail, Account favorites section grouped by type with remove, org-scoped + type-gated, user-authored labels only.
- Wave F (quick actions): Home section with permission-gated create links (verified targets).
- Deferred with designs, not code: workspace presets, server-persisted prefs (Post-V1, see remaining-issues.md).
