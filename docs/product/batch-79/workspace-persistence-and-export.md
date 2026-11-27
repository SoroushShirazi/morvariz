# Batch79 — Workspace Persistence & Export (scopes)

Persistence levels, stated in UI wherever relevant:

- Component session: loaded models, queue, transforms, section, modes.
- Browser-local: prefs (grid/axes/lighting/assumeMm/nav), pins/angles
  (+layerId), viewpoints, snapshots, sessions, layers. Never model bytes.
- Server-backed: measurements, case assets (pre-existing; untouched).
- Nothing new is server-persisted (explicit future decision).

Export package (3D-40): manifest JSON + guarded CSV + viewport PNG.
Scope note rendered in UI: visible authorized state only; no original
geometry; no private user data; PDF deliberately not offered (no safe
existing helper — documented, not forked).
