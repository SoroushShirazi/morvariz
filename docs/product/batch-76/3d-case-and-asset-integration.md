# Batch76 — 3D Case & Asset Integration (unchanged, verified)

- Case asset loading (`/files/:id/content` → in-browser parse), deep links
  (`?caseId&assetId`), case-switch reset, version chain display, measurement
  server persistence, screenshot download — all real and unchanged.
- No browser-local state is presented as shared case data (pins/angles local
  with explicit labels; transforms visual-only with explicit labels).
- No source overwrites; upload remains server-side.
