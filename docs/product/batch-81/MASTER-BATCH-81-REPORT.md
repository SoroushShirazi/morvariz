# MASTER-BATCH-81-REPORT — Digital Studio 5.0 Independent QE & Regression

## A. Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Branch state: detached HEAD (`git rev-parse --abbrev-ref HEAD` = HEAD).
- Git status: 240 dirty entries at Batch81 start → 241 at finish.
  Delta is +4 new Batch81 docs (batch80-source-verification,
  performance-measurements, studio-service-dependency-map, MASTER);
  scratch diagnostics (`zz-debug.spec.ts`, `TmpProbe*Tests.cs`) created
  during verification were deleted; zero user-work deletions.
- Existing dirty work preserved: all Batch79/80 untracked + modified
  files intact (verified by filtered `git status` before writing docs).
- Foreign `:5173` (PID 17168, calm-wolf) never touched — verified by
  PID + command line before every server start. Own servers: Test API
  `:5199` (PID 15224), vite `:5190` (PID 13228), isolated E2E stack
  `:5299` (PID 14364) / `:5290` (PID 18800), all in this worktree.
- Files changed by Batch81 (product): `frontend/src/studio/alignment.ts`
  (pair budget + `capped`), `frontend/src/pages/Studio.tsx` (capped
  label, review 100-cap), `frontend/src/pages/Assets.tsx` (nested-link
  fix), `frontend/src/studio/geometry.test.ts` (+9 edge tests),
  `frontend/src/i18n/strings.ts` (`sampledApprox`/`reviewCappedNote`
  ×4), `tests/.../StudioEndpointsTests.cs` (foreign-asset GET 404),
  `frontend/e2e-mock/batch80.spec.ts` (+RTL test),
  `docs/product/batch-81/` (17 files).
- Databases: Dev `DentalLabOs_Dev` read-only always; Test
  `DentalLabOs_Test` (xUnit/mocked auth, synthetic users); E2E
  `DentalLabOs_Test_E2E` (real browser, synthetic users). No
  migrations, no model changes, no Dev/Prod contact.
- Actual active duration: this completion pass ~40 min of executed
  verification (stack bring-up + 12 real + 62 mocked + 426 backend +
  unit/arch + tsc/build + docs). Prior Batch81 defect-fix work is
  recorded in `defect-register.md`; no 6-hour claim is made.

## B. Batch80 Independent Verification

Full table in `batch80-source-verification.md`. Summary:

- Verified (13/13 matrix rows, incl. all DS-WF/P0/P1/P2 claims):
  Assets→Studio links, import→review coherence, Case360 deep link +
  back nav, `compareId` split, manifest context, measurement auth
  matrix, non-parsable guard, local-only notice, review panel,
  layer i18n key, 15 docs present.
- Partially verified: scale wizard (UI + math unit-tested; no
  real-browser calibration E2E), manifest export (mocked download; no
  server PDF — documented, never claimed), WebGL failure paths (code
  path + fallback UI; real context loss not forced).
- Failed: none. Blocked: contour/profile (correctly absent,
  documented). Not implemented: nothing claimed-but-missing found.
- Evidence is Batch81 executions, never copied counts.

## C. Defect Register

In `defect-register.md` (6 items):

- B81-01 (P1, FIXED): unbounded target scan in `sampledDeviation` →
  pair budget 2M + target striding + `capped` surfaced in UI.
- B81-02 (P1, FIXED, Batch79 close-out, independently verified):
  `webglAvailable` probe context leak → cached probe.
- B81-03 (P2, FIXED, close-out, verified): missing
  `forceContextLoss()` on unmount → guarded dispose.
- B81-04 (P2, FIXED): nested `<Link>` in Assets grid `<button>` →
  sibling layout; click-through green mocked + real.
- B81-05 (P3, FIXED): unbounded review-notes list → newest-100 cap
  with disclosed note; server paging unchanged.
- B81-06 (P1, FIXED; pre-existing worktree breakage, confirmed via
  git HEAD): single-pair labels carried `i/N` suffix → plain label
  unless pairs > 1; `arch span` assertions green.
- Investigated, NOT defects: stale-Bearer login 401 (correct), no
  idempotency keys (no domain contract; busy-guards suffice),
  `FindAsync` vs global filters (established test pattern),
  R-shell exit-animation stall (pre-existing, tracked R1).

## D. Security Report

- Authentication: anon GET/POST measurements → 401 (tested).
- Permission checks: `perm:design.read` (list) / `perm:design.upload`
  (writes); suspended org POST → 403, GET → 200 (reads preserved).
- Tenant isolation: cross-org GET/POST blind 404; same-org
  foreign-case POST 404; same-org foreign-case GET-list 404 (added
  Batch81). No oracle, no bypass permission, no client-orgId trust.
- File/export authorization: sniff/allowlist/traversal/version guards
  reused (suites green); export is client-side over already-authorized
  rendered state.
- Remaining risks: none open at P0/P1; R-shell and documentation-only
  items in `remaining-risk-register.md`.

## E. Geometry Report

`geometry-correctness-report.md`: 27/27 vitest (18 pre-existing + 9
new edge). Known inputs → actual outputs: collinear face area = 0;
coincident/dup circumcircle = null; missing position → zeros +
`boundaryEdges: null`; 0-face components = empty; empty deviation =
zeros + capped false; 4000-src cap-1500 → capped, sampled ≤2000;
100-src × 100k-target → capped, lengths consistent; Kabsch at 1e6
offset recovers (10,-5,2) to 1e-3; 120° obtuse = 120.0. Epsilon is
scale-relative; no clinical tolerances anywhere; invalid → null/0,
never a fabricated number. `capped=true` is UI-visible
(`sampledApprox` ×4).

## F. Reliability Report

- Concurrency: measurement/note POSTs have no idempotency keys by
  design (user-authored facts, UI busy-guards); double submit creates
  two rows — documented, acceptable, no contract invented. Alignment
  apply is idempotent (absolute overwrite); deviation read-only;
  bulk ops single-history atomic per tick; upload races server-guarded.
- Idempotency/persistence: no partial-persistence hazard demonstrated;
  save→refresh→reopen verified mocked + real (measurements/notes
  durable per contract; local-only models disclosed session-only).
- Recovery: `ErrorBox`+retry on every read branch; failed import →
  per-file error, scene intact; failed save → draft preserved, no
  false success; unknown deep link → explicit error; WebGL
  fallback + context-lost overlay present.
- Resource disposal: hover/pointer listeners removed, observers
  disconnected, cached probe + `forceContextLoss` (combined
  studio-heavy mocked files 16/16 green without context exhaustion).

## G. Architecture Report

- `studio-service-catalog.md`: StudioService (List/Create/Rename/
  Delete with perms/scope/writes), DigitalAssetService, CaseNoteService
  with callers, side effects, and tests.
- `studio-service-dependency-map.md`: pages → ModelViewport +
  pure `studio/` modules; endpoints → services → ports/stores;
  measurement-save trace; no Equipment/Procurement coupling.
- `architecture-quality-review.md`: no refactors performed — no
  confirmed defect met the bar. `Studio.tsx` size is cohesive;
  no duplicate math; no cycles; uniform Result→problem+json errors;
  pre-existing AbortController gap noted, not changed.

## H. Test Evidence (exact, this batch)

| Command (workdir) | Result |
|---|---|
| `npx tsc --noEmit --pretty false` (frontend/) | clean, exit 0 |
| `npm run test:unit` (frontend/) | 27/27 (~179 ms) |
| `npm run build` (frontend/) | success; index ~1358 KB, ModelViewport ~674 KB, Studio ~155 KB |
| `dotnet test UnitTests` | 77/77, 0 failed |
| `dotnet test ArchitectureTests` | 8/8, 0 failed |
| `dotnet test IntegrationTests` (full) | 426/426, 0 failed, 1 m 57 s |
| `npx playwright test --config playwright.mock.config.ts` (frontend/, shared `:5199` auth + route mocks) | 62/62 (~2.5 min), incl. batch79 3/3 + batch80 6/6 (new RTL) |
| `$env:E2E_API_URL=...:5299/api/v1; $env:E2E_WEB_URL=...:5290; $env:E2E_RUN_TAG=b81f; npx playwright test --config playwright.config.ts e2e/studio.spec.ts e2e/design.spec.ts --project=desktop-1280` (isolated `:5299/:5290` + `DentalLabOs_Test_E2E`) | 12/12 in 59.6 s (studio 10/10, design 2/2) |
| `StudioEndpointsTests` (subset of the 426) | 3/3 incl. new foreign-GET 404 |

Blocked: full 47-spec gate (scoped verification instead — all
Studio-adjacent suites green); physical devices; large-model
profiling; real-GPU timings. Environment limitations stated in each
doc; no counts copied from Batch80.

## I. Final Risk Assessment

- P0: none open.
- P1: none open (B81-01/B81-06 fixed + regressed).
- P2: R1 shell exit-animation stall (pre-existing, needs real-browser
  repro before any shell change); R2 deviation-misread (mitigated by
  labeling/capping/gating); R3 unit confusion (mitigated by
  unconfirmed-unit copy + calibration + per-figure units); R4
  local-only loss (mitigated by banner + corrective action).
- P3: no server workspaces/review-states/fan-out (human/business
  decisions); no physical-device pass; test-only `any` casts;
  full gate not run.
- External dependency: none new. Human decisions required: server
  workspaces, review states + fan-out rules, pilot sign-offs
  (environment, ops, training) per §15/§22.

## J. Next 10 Actions

1. Real-GPU repro of the R-shell exit-animation stall; design decision
   on `mode="wait"` (shell-owned, needs shell maintainer).
2. Physical-device pass (phone + tablet) for Studio touch flows.
3. Large-model (50 MB+/2M-tri) import + compare profiling; revisit pair
   budget only with measured data.
4. Business decision: server-backed workspaces/sessions (schema
   proposal) — human required.
5. Business decision: review states + fan-out recipient rules — human
   required.
6. Arrowhead markup semantics (blocked on 5).
7. Orthographic camera evaluation (costed spike, not a promise).
8. Contour extraction research spike (documented blocker; do not fake).
9. Queue/Cases search parity for asset `caseId` deep links (minor UX).
10. Pilot-readiness checklist with human sign-offs (environment, ops,
    training) — no pilot claim without it.

## K. Readiness

**Integration-incomplete** (not pilot-ready, not development-only):
workflows cohere and are verified end-to-end on isolated
infrastructure (mocked 62/62, real 12/12, backend 426/426), P0/P1
clear, but server workspaces, review fan-out, physical-device and
human/operational approvals remain open. No clinical, manufacturing,
safety, or production-readiness claims are made.
