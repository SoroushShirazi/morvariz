# Batch80 — Asset File Lifecycle (verified, not changed)

Source: read-only audit + existing suites (all green; no Batch80 backend
changes). This document records the lifecycle the Studio relies on.

1. **Upload** `POST /orgs/{orgId}/files?caseId=&supersedesAssetId=` —
   multipart, `assets.upload`, suspended-org 403, non-empty file,
   storage allowlist + content sniffing (STL/OBJ/PLY/GLB + images/pdf/
   zip/txt), 200MB cap with mid-stream abort + temp cleanup, version
   chain guards (identical SHA-256 → 409 + bytes deleted; fork → 409),
   sanitized filename, opaque storage key, `ContentType` from sniffed
   bytes, optional `CaseAssetLink`.
2. **List/search** `GET /orgs/{orgId}/assets` — `assets.read`,
   LIKE-escaped `q`, validated sort/range, org-scoped, bounded pages.
3. **Download** `GET /files/{id}/content` — `assets.download`,
   blind cross-org 404, streamed attachment, no range probing, DB
   content-type; **never a public URL**.
4. **Case binding** — `Attach`/`Detach` (`assets.upload`), duplicate
   attach → 409, detach keeps bytes + row history.
5. **Delete** — bytes deleted first, then soft-delete row (metadata never
   points at missing bytes); idempotent.
6. **Studio reads** — attachments list + content download through the same
   endpoints/policies; portal has a separate clinic-scoped surface.
7. **Traversal/filename safety** — `BuildKey`/`TryResolve` confine keys
   under the tenant root; `FileNameSanitizer` strips separators/controls,
   180-char cap; served back only as `fileDownloadName`.

Protections verified by suites: `FileStoreTests` (traversal, MIME,
oversize, foreign keys, idempotent delete), `M10StudioTests` (sniffing,
wrong-case asset, degenerate points), `M07AssetTests` (blind cross-org,
delete semantics, version chains), `SecurityAssuranceTests` (spoof
rejection, traversal sanitization, blind download, no-store headers).
Batch80 added HTTP-level measurement auth (`StudioEndpointsTests`).
