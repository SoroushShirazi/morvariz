# Batch 67 Baseline & Plan (Verified From Current Tree)

HEAD `bacb410` detached, 70 entries (33 modified incl. all Batch65/66 work, 37 untracked incl. `docs/product/batch-66/` 12/12). :5173 foreign calm-wolf (untouched), :5199 free, no dotnet runners, env override empty → isolated Test DB on demand. No commits/push/clean; narrow patches only; Dev read-only; Batch58 artifacts + prior batch docs preserved.

## Asset architecture (read, not assumed)
- Entity `DigitalAsset` (OrgId tenant, FileName sanitized-display-only, ContentType, SizeBytes, SHA-256, opaque StorageKey, UploadedByMembershipId, CreatedAtUtc, SupersedesAssetId chain + Version depth, soft-delete) + `CaseAssetLink` (explicit M2M case↔asset). No cross-schema FKs.
- Endpoints: org upload (multipart, `perm:assets.upload`), get by id (`assets.read`), content stream (`assets.download`, attachment-disposition, never public URL), soft delete, case-scoped list/attach/detach. NO org-wide listing/search endpoint.
- Store `IAssetStore.ListForOrgAsync(orgId, caseId?, page, pageSize)` exists but is only reachable via case-scoped service paths. No name/type/date search anywhere.
- Previews: `FilePreviewDialog` (images inline, PDF iframe, else nothing — honest fallback); 3D via Studio `?caseId=&assetId=` (Batch66 deep link); downloads via `apiDownload` blob URLs.
- Upload validation server-side: allowlist + size + magic sniff (`LocalFileStore`), streaming (never full-memory). Frontend accept attributes vary by page and lag the server list in places.
- Support: `DeskPage` (queue + filters) + per-case ticket sections; `SupportDeskService` + ticket endpoints exist (to be inspected next for the 5 improvements).

## Plan (no new packages; no schema changes; additive backend only where a missing read contract blocks the library)
1. Backend: `IAssetStore.SearchAsync` (q/FileName-substring sanitized, contentType exact-match validated, caseId, from/to, sort allowlist, capped paging) + `ListCaseIdsAsync` batch link lookup; `DigitalAssetService.SearchAsync` (perm `assets.read`, read-only — no suspension gate per established read rule); `GET /orgs/{id}/assets` endpoint (inline param validation like the audit endpoint); `AssetLibraryTests.cs` (tenant isolation, filters, sort, paging, validation, HTTP smoke via ApiFactory).
2. Frontend: `t.assets` et al (×4), `AssetsPage` (+ route + nav entry + icon), search/type/case/date/sort/pagination (Batch66 pager pattern), list/grid toggle (same data), detail drawer (metadata, uploader name via roster, version chain + predecessor link, case links, preview via existing dialog/Studio, download), bulk select + sequential authorized multi-download (no bulk delete), empty/error/loading states.
3. Upload UX: accept-list parity audit vs server allowlist; size pre-check with localized error; duplicate-submit guards verified (not assumed).
4. Support Desk 5: dashboard counts (pageSize=1 totals, existing search), ticket-detail deep view, comment UX hardening, assignment visibility + 409 refresh, attachment→asset-system links. Details after Desk inspection.
5. Verification: new mocked Playwright specs (route interception, local vite on a FREE port, separate `playwright.mock.config.ts` — existing config untouched) for asset filtering/pagination/detail/empty/error + desk filtering/detail; tsc + build + unit/arch + integration (full at end if quiet); E2E gate untouched (still blocked).
