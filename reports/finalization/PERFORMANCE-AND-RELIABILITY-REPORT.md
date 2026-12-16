# Performance + Reliability Report (conditions, no invented numbers)

## Frontend
- **three.js duplication (HIGH, fix).** No `manualChunks`; static `three` imports in ModelViewport, parseModelBuffer,
  modelParser, Studio, Design, MeshIntelligence, ModelComparison, PrecisionMeasurement, ReviewRoom, landing scenes,
  ExplodedView/guides. Route chunks can each carry three (ModelViewport ~692KB / index ~2MB warnings). Triple parser
  duplication (parseModelBuffer/modelParser/Studio.parseModel, same bake+merge). Action: single `three` async chunk;
  delete 2 parsers. Accept: one three chunk referenced by all 3D routes; single parser impl; geometry tests pass.
- **Lazy shape GOOD:** `page()` helper + keyed boundary + nested Suspense; Studio lazy (comment overstates — 5+ other
  routes statically import three).
- **Viewport lifecycle STRONG:** DPR cap (coarse 1.5), RAF suspend (hidden/IO), on-demand reduced-motion, cached
  webgl probe, forceContextLoss, clip-pool in-place, ref callbacks. Hotspots: first `densityColors` O(faces) main-thread
  block; hover full BVH-less raycast/frame; overlay geometry/material churn per redraw; points-mode buffer doubling.
  Action: worker/guard density, spatial index or distance-gated hover >500k tris, reuse marker geometry. Accept: no
  observable freeze on sample model; heap returns to baseline after unmount.
- **`useApi` no abort (MEDIUM-HIGH):** `cancelled` flag only; server work continues after nav/filter change (rapid typing
  fires N queries, N-1 discarded). `api()` has timeout aborts but no caller signal. Contrast: layout typeahead + SSE use
  AbortController correctly. Action: `useApi(path,{signal})` wired to effect cleanup. Accept: settled filter value → ≤1
  completed server query; nav cancels pending (server sees aborted).
- **Fan-outs (CONFIRMED):** CommandCenter OverviewCards 9× `pageSize=1`; Home ~20×; ClinicDetail 11×; Commercial 8× (+2×200
  in dialogs); Cases 6×; Analytics 10+ (+4s poll while running). Mitigations (tiny payloads, 403 gates, isolated states)
  don't remove N round-trips; slowest-of-N gates strips. Action: `cases/summary`, `tasks/summary`, dashboard overview
  aggregates (1–2 reqs; totals identical). Accept: OverviewCards 1 req; Home ops ≤2.

## Backend
- **Pagination:** `Paged.Of(max 200,default 50)/Cap(500)` exists but endpoints inline clamps; `Paged` helper unwired
  (1 self-hit). Large-but-capped heads: CustomerSuccess 20k, CaseStores 10k, LoadFactsAsync ~8 parallel queries (~22k rows).
  Action: call helper everywhere; ceiling on center/analytics pulls (cursor or max-500). Accept: no unbounded list; seeks only.
- **N+1:** `Select(ToDetails)` is post-`ToList` projection (not N+1 alone); true per-row async fan-out in Workcell/CaseBranch
  `ToDetailsAsync`, asset two-step (ok), workspace fan-outs (measurement 194-222, comparison 139-185: ~40+ queries bounded).
  EquipmentCenter in-memory Take after load defeats paging. Action: batch/push-down, fix EquipmentCenter. Accept: list
  endpoints O(1) queries (EF command count asserted).
- **Quality ≤8:** intentional sample; keep disclosed with `total` alongside.
- **Full-mesh buffering (RISK):** measure/compare `CopyToAsync(MemoryStream)→ToArray()` + `MeshPoint` objects (64MB file →
  bytes+objects+ints; compare loads 2×). Limits (MeshData 64MB/4M/2M; Kestrel 200MB; preview 100MB) bound size, not
  concurrency (LOH/OOM). Storage I/O mis-mapped to 404 (should be 503). Action: SizeBytes pre-check both paths,
  stream/span parse, fix mapping. Accept: peak ≤ ~1.2× file size; storage-down → 503+correlation.
- **Serializable tx:** inventory/SaaS/commercial/procurement serializable; deadlocks → 409 (correct) but client never
  retries 409 (`api()` retries only 401). Action: narrow scope (row-version/UPDLOCK), idempotency + documented
  once-with-backoff retry on safe endpoints. Accept: concurrent happy-path shows no user-visible 409.
- **Pollers (7):** outbox/jobs (5s), automation/report/billing/tracking/webhooks (15–20s) + frontend polls (Analytics 4s,
  CaseDetail interval, PortalCollab 30s, ReviewRoom 10s, ProdControl 60s). Outbox/jobs indexes GOOD; verify rest
  (automation/report/webhook/SaaS/tracking cursors) + jitter/backoff. Accept: idle polling = config cadence, seeks only.

## Reliability
- Mapping mostly sound (validation→422, not-found→404, conflict→409, cancel→no-write, BadHttp→422); gaps: storage→404,
  no 502/504 split, client timeout 408 has no server counterpart. Recovery strong: single-flight silent refresh + Web Locks,
  CSRF re-mint retry, 429 problem+json + Retry-After. Missing: 409/503/429 retry, offline queue, resumable/chunked uploads.
- Drills required (not run): DB down → 503 + ErrorBox; filestore down → must be 503 not 404; abort mid-flight → no 503;
  malformed → 422; duplicate unique → 409; all with code+correlationId, no stack/PII.

## Maintainability
God services (Review/Commercial/Case/Inventory*/Production/WorkflowRuntime/DocIntel) — split by sub-domain or query/command.
Duplicated guards (GetContext+OrgId+perm per endpoint → endpoint filter). Manual validator registration (100+ lines; fail-open
risk → scanned registration + test). Triple URL parsing (centralize codec). Dead code minimal; duplication is the debt.

## Files examined
vite.config.ts, package.json, App.tsx, api/client.ts, useApi.ts, CommandCenter/OverviewCards.tsx, layout.tsx,
ModelViewport.tsx, modelParser/parseModelBuffer.ts, Studio/Home/ClinicDetail/Commercial/Cases/Analytics/Design/
MeshIntelligence/ModelComparison/PrecisionMeasurement/ReviewRoom pages; Paged.cs, ProblemFactory/GlobalExceptionHandler,
Program.cs, RateLimiting.cs, AssetEndpoints.cs, DatabaseFailureClassifier.cs, OperationsConfigurations.cs,
EquipmentStores.cs, HealthChecks.cs, MeshData.cs, PrecisionMeasurement/ModelComparison services.
