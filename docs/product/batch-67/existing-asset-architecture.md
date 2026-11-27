# Existing Asset Architecture (Verified From Current Tree)

No duplication was introduced: Batch67 builds on the exact seams below.

## Domain (`src/DentalLab.Domain/Files/DigitalAsset.cs`)
- `DigitalAsset`: `AssetId`, `OrgId` (tenant), `FileName` (sanitized display-only, never a path),
  `ContentType`, `SizeBytes`, `Sha256` (lowercase hex, integrity + dedupe evidence),
  `StorageKey` (opaque, tenant-prefixed, the only path-shaped value),
  `UploadedByMembershipId`, `CreatedAtUtc`, `Version` + `SupersedesAssetId` (G09-S1 chain),
  soft-delete (`IsDeleted` + retention window).
- `CaseAssetLink`: explicit M2M case↔asset (`OrgId`, `CaseId`, `AssetId`). No cross-schema FKs (ADR-0008).

## Application (`src/DentalLab.Application/Files/`)
- `DigitalAssetService`: upload (streaming, allowlist + size + magic sniff via `IFileStore`),
  portal upload/list/download, `ListForCaseAsync`, `GetAsync`, `DownloadAsync`, `DeleteAsync`
  (soft SQL + byte removal once unlinked), versioned upload (`supersedesAssetId`, identical-SHA
  rejected, no auto-attach). Permissions `assets.read/upload/download/delete`; reads re-check
  callers org; cross-org ids are blind 404s.
- Ports (`Ports/AssetStores.cs`): `IAssetStore` (`GetAsync`, `ListForOrgAsync(org,case?,page,pageSize)`,
  `Add/UpdateAsync`, `HasSuccessorAsync`), `ICaseAssetLinkStore` (`Exists`, `ListAssetsForCaseAsync`,
  `Add/RemoveAsync`, `HasLinksAsync`). **Batch67 addition**: `SearchAsync(AssetSearchQuery)` on
  `IAssetStore` + `ListCaseRefsAsync` on `ICaseAssetLinkStore` + `CaseAssetRef` record — read-only,
  additive, no schema change.

## Infrastructure (`src/DentalLab.Infrastructure/Files/`)
- `AssetStore` (EF, `IgnoreQueryFilters` + explicit org checks): `ListForOrgAsync` filters
  `OrgId + !IsDeleted`, optional case-link subquery. **Batch67 addition**: `SearchAsync` (same base
  + name-substring/type-exact/date-range predicates, allowlist sort, `Skip/Take`) and
  `CaseAssetLinkStore.ListCaseRefsAsync` (single `WHERE AssetId IN (...)` per page).
- `LocalFileStore`: streaming writes, `FileStorageOptions.MaxBytes` = 200 MiB default, allowlist +
  magic sniff per content type (PNG/JPEG/PDF/ZIP/text/GLB/STL/OBJ/PLY). Server is authoritative.

## API (`src/DentalLab.Api/Endpoints/AssetEndpoints.cs`)
- `POST /orgs/{id}/files` (`perm:assets.upload`), `GET /files/{id}` + `/content` (`assets.read/download`,
  attachment disposition, never a public URL), `DELETE /files/{id}`, case-scoped
  `GET|POST|DELETE /cases/{id}/attachments`. **Batch67 addition**: `GET /orgs/{id}/assets`
  (`perm:assets.read`, all params optional/defaulted) returning `{items[], total}` where each item
  carries `caseIds[]` resolved in one batch query.

## Frontend (pre-existing, reused untouched)
- `FilePreviewDialog` (`components/ui.tsx`): images inline, PDF iframe, else honest nothing.
- Studio deep link `?caseId=&assetId=` (`pages/Studio.tsx`, `studio/formats.ts` `isParsableModel`).
- `apiDownload` blob + `URL.revokeObjectURL` pattern (`pages/CaseDetail.tsx`).
- Upload accept lists vary per page (`CaseDetail` line ~1170) and lag the server allowlist in places.

## What was NOT available (and therefore not claimed)
- No org-wide listing/search endpoint (only case-scoped). No uploader-name join (roster-gated).
- No case-number→id resolution endpoint (done client-side via existing case search).
- No successor lookup endpoint (only `HasSuccessor` internally). No stored storage statistics.
- Comment/rich-text support on tickets is out of scope for the ticket model (verified).
