# Asset Version and Case Integration

## Versioning (presentation of the real G09-S1 chain, no invented history)
- `DigitalAsset.Version` + `SupersedesAssetId` are read-only in the library; the detail panel
  shows `vN` and, when a predecessor exists, its real filename + version via the existing
  `GET /files/{id}` (authorization preserved per file).
- The `vN` pill also appears in list rows for `Version > 1`.
- **Limitation (honest)**: only the immediate predecessor is shown, and only its name/version
  (no successor lookup endpoint exists — `HasSuccessorAsync` is internal-only). No version list,
  no fabricated timestamps, no filename-guessing. Recorded in `known-limitations.md`.

## Case 360° and production navigation (only real relationships)
- Asset → case: every linked case renders as a deep link `/org/{id}/cases/{caseId}` with the
  real case number (resolved through the existing case search, `includeClosed=true`).
- Case → assets: unchanged `CaseDetail` attachments section (the anchor of the relationship).
- Asset → Studio: `openInStudio` preserves case context (`?caseId=&assetId=`) for parsable
  models only; other formats get the honest fallback instead of a dead link.
- Asset → QC/design/procurement: **not added** — no stored classification distinguishes case
  attachments from design sources, model exports, or QC evidence. Files without case links
  render `—` under `t.linkedCases` rather than a guessed category.

## Asset categories (display-only, from real metadata)
- Derived per row from `ContentType`: image / document (PDF, text) / 3D model (`model/*`) / other.
- The category is a display label (`kindOf`), never persisted, never used for filtering semantics
  beyond the exact content-type filter. Formats outside the server allowlist cannot exist in
  the table, so no unsupported format is forced into a capability-implying bucket.
