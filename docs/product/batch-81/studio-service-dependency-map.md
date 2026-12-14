# Batch81 — Studio Service Dependency Map

## Frontend

- **Pages**: `Studio.tsx` (~2900 lines, one workspace), `Assets.tsx`
  (grid/rows/detail links), `JobPack.tsx` (guarded Studio links),
  case-detail Files/measurements displays.
- **3D engine**: `studio/ModelViewport.tsx` (three.js lifecycle,
  incremental reconciliation, hover/face-select, clipping overlays,
  disposal + `forceContextLoss`), `ViewerFallback` (no-WebGL path).
- **Pure modules** (no I/O): `studio/formats.ts` (sniff/allowlist),
  `studio/meshAnalysis.ts` (distance/area/angle/diagnostics),
  `studio/alignment.ts` (Kabsch, circumcircle, pair-budgeted
  `sampledDeviation`), `studio/geometry.test.ts` (27 tests).
- **State/hooks**: local `useState`/`useEffect` per panel; `useApi`
  (GET with retry), `api`/`apiDownload` client, `useLang`/`tx`,
  `useTheme`, `useSearchParams`/`useParams` (orgId/caseId/assetId/
  compareId); no global store, no second error architecture.
- **API clients used**: `cases/:id/notes`, `cases/:id/measurements`,
  `cases/:id/attachments`, `files/:id/content`, `orgs/:id/members`,
  inventory read-only filters.

## Backend

- **Endpoints** (`Api/Endpoints/StudioEndpoints.cs`): `GET/POST
  /api/v1/cases/{caseId}/measurements`, `PATCH/DELETE .../{id}`;
  policies `perm:design.read` (list) / `perm:design.upload` (writes);
  blind-404 mapping for cross-org/foreign-case.
- **Services**: `Application/Studio/StudioService.cs`
  (`List/Create/Rename/DeleteAsync` — §catalog for the matrix),
  `Files/DigitalAssetService.cs` (upload sniff/version-chain/sanitize,
  download stream, bytes-first delete), `Cases/CaseNoteService.cs`
  (Message/Decision + replyTo + optional attachmentAssetId,
  append-only, no edit/delete endpoints).
- **Interfaces/ports**: `IMeasurementStore`, `ICaseAssetLinkStore`,
  `ICaseStore`, `ICaseHistoryStore`, `IAuditWriter`, `IUnitOfWork`,
  `IClock`, `IOrganizationStore`.
- **Domain/entities/rules**: Measurement (finite ±1e6 coords,
  server-computed distance, degenerate 422, user-authored facts);
  CaseAsset links (case-scoped attachment rule); CaseNote
  (kind validation, threading, no clinical semantics).
- **Infra/EF/tables**: `ProductionStores`/`CaseStores` (measurements,
  links, history), `AssetStores` (metadata + filestore bytes),
  `SupportTicketStore`-adjacent notes persistence; SQL + filestore;
  no migrations in Batch81 (zero model changes).
- **Cross-cutting**: file-storage abstraction (bytes + metadata
  consistency guards), audit/history writers, Outbox where the
  platform requires it (Studio adds no producers), suspended-org
  guards (writes 403, reads preserved), global query filters +
  explicit org/case checks.

## Trace (measurement save)

`Studio.tsx` measure panel → `POST cases/:id/measurements` →
`StudioEndpoints` (authZ + blind-404) → `StudioService.CreateAsync`
(perm + suspended + scope + validation + server distance) →
stores + history + audit → `SaveChanges` → 201 → UI appends row,
draft cleared. No service-to-service calls from the frontend; no
Equipment/Procurement coupling (verified absent, by design).
