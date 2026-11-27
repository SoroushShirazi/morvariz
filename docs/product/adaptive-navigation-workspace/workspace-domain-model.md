# Workspace Domain Model (MP02)

Distinct concepts, distinct storage, no conflation:
- **Organization** (tenant boundary): server-owned (`Organization.OrgId`), session `activeOrgId`, memberships. Never stored in prefs as authority; prefs only key recents by orgId.
- **Branch**: operational dimension, page-scoped, no global context, no permissions. No switcher by design.
- **Role**: server-owned permission bundles; frontend reads effective permissions, never infers from job titles; `platform.admin` grants nothing.
- **Personal workspace**: per-account device prefs — landing (`navLanding`), module pins (`navPins`), collapse (`navCollapsed`), recent trail (`navRecent`, org-scoped, capped, permission-filtered at write, re-filtered at render). No passwords/tokens/permission grants stored. Malformed data → safe defaults, never repaired into different meanings.
- **Session**: in-memory token + HttpOnly cookie; logout clears all; recents are per-account and never cross users on shared browsers (sub-suffixed keys).
