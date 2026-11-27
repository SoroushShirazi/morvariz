# Batch80 — Workflow Integration Map (DS-WF-01..05)

Source: subagent audits + direct implementation. All links verified in
code; new ones covered by mocked + real browser tests.

## DS-WF-01 Asset Library → Studio

- Assets page grid/list rows: "Open in Studio" for parsable models
  (new; `isParsableModel` gate), preserving case context
  (`?caseId=<first case>&assetId=`) or bare studio when unlinked.
- Detail drawer keeps its existing link (verified, unchanged).
- Studio has no asset browser of its own (correct: no parallel asset
  system; the Library remains the browser).
- Test: mocked assets→studio click-through (href + landing); real
  workflow spec (upload → assets row → studio).

## DS-WF-02 Import → Review

- Local pick/drop → queue → per-file result → preflight → unit/scale
  context → measure/annotate → (case asset: server measurements +
  case notes) → viewpoints/snapshots → manifest/CSV/PNG export.
- Local models are session-only: explicit banner + no-case bar state
  it plainly; case assets persist server-side. No silent loss: the
  notice names exactly what survives (annotations/views locally,
  models do not) and the corrective action (link the case asset).

## DS-WF-03 Case 360 → Studio

- Every case file row keeps its Studio link (`?caseId=&assetId=`);
  deep link loads once, fits, loads measurements; missing/unlinked
  assets now produce an explicit error (was: silent empty state).
- Authorization: case + asset endpoints blind-404 cross-org; Studio
  surfaces their errors, never fabricates.
- Back navigation: case context bar → "Back to case"; no-case studio →
  Assets link. (Batch80 addition; `orgId` from route.)
- Test: mocked unknown-asset error + back-nav href; real case-file
  click-through + back-nav URL assertion.

## DS-WF-04 Version Comparison

- `?compareId=` deep link loads the second asset into split view
  (same case, both authorized through the case attachments list).
- Manual split/overlay preserved; sync toggle drives both.
- Never claims alignment: overlay keeps the manual-alignment note;
  deviation requires explicit alignment + units.
- Test: mocked compareId → split pressed + both slot values; real
  v1/v2 superseded upload → compareId → split.

## DS-WF-05 Review Package

- Manifest now carries orgId + caseId + caseNumber + scale context +
  calibration/alignment/provenance + limitations list.
- Review comments: asset-anchored case notes (Message/Decision kinds,
  reply threading, append-only) posted from Studio; listed per model.
- Export honesty: scope note rendered; no clinical-approval language
  anywhere in the package or UI.
- Test: mocked note post + reply + kind; real note post + reload
  persistence; manifest download content asserted (Batch79).
