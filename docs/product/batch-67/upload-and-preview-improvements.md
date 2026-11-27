# Upload and Preview Improvements

## Upload (`Assets.tsx`, `CaseDetail.tsx` untouched)
1. **Accept-list parity**: the library picker now carries the full server allowlist
   (`image/png,image/jpeg,application/pdf,application/zip,text/plain,.stl,.obj,.ply,.glb` +
   `model/stl,obj,ply,gltf-binary`) matching `LocalFileStore` sniff coverage; previously the
   page had no `accept` at all while `CaseDetail` had a partial one.
2. **Client size pre-check**: 200 MiB (`FileStorageOptions.MaxBytes` default) with localized
   `t.fileTooLarge` naming the offending file. The server remains authoritative and rejects
   oversized files itself — the check only saves a wasted upload.
3. **Duplicate-submit guard**: `uploadBusy` disables the picker and `uploadPicked` early-returns
   while busy (both picker and DnD paths share the guard).
4. **Drag-and-drop**: drop zone with dashed-accent highlight + `t.dropFilesHere` status; dropped
   files flow through the same guarded sequential uploader.
5. **Progress honesty**: pending filenames shown in the busy status (`loading: names…`); per-file
   sequential upload with first-error capture + list refresh. No fake percentages anywhere.
6. **Picker FileList bug fixed** (see `asset-library-implementation.md`): synchronous snapshot
   before clearing the input; proven by the mocked upload interaction test.

## Preview (existing components reused, no second viewer)
1. **Images/PDFs**: existing `FilePreviewDialog` (inline img / iframe) fed by authorized
   `apiDownload` blobs; object URLs revoked on close. No change needed — verified by test.
2. **3D models**: `isParsableModel` gating + `openInStudio` link preserving case context
   (`/studio?caseId=&assetId=`), same deep-link contract as Batch66 Case 360°.
3. **Fallback honesty**: non-previewable formats show `t.previewNotAvailable` instead of a fake
   viewer; `.gltf` stays preview-only (no server content-type/sniff support — not implied).
4. **Resource hygiene**: one blob URL at a time, revoked on close; no file buffers retained
   across route changes; grid view renders extension badges, never file bytes (lazy by design).
5. **Error surfacing**: preview/download failures surface through `mutation`/`bulkError` slots
   (`ErrorBox`), never silent.

## Validation alignment actually checked
- Server allowlist + sniffing (`LocalFileStore`) vs client `accept`: page now mirrors server.
- Server 200 MiB default (`FileStorageOptions.MaxBytes`) vs client pre-check: equal.
- Client MIME is never trusted: server re-sniffs every upload; spoofed content rejected
  server-side (covered by pre-existing `M07AssetTests` sniff cases, untouched and green).
