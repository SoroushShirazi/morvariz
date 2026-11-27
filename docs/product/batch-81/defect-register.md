# Batch81 — Defect Register

## B81-01 — Unbounded target scan in sampledDeviation (P1, FIXED)

- Symptom: `sampledDeviation` scanned the entire target cloud per
  source sample → O(n·m) main-thread hang on dense meshes.
- Root cause: only the source side was capped.
- Fix: pair budget (2M) with target striding; `capped` flag surfaced
  in UI (`sampledApprox` label ×4).
- Regression test: `strides dense targets to bound pairs`
  (100 src × 100k target → capped, lengths consistent); `reports
  capped when striding kicks in`.
- Verified: vitest 27/27.

## B81-02 — webglAvailable probe leaked GL contexts (P1, FIXED in Batch79 close-out, independently verified)

- Symptom: per-render probe canvas allocated contexts until the live
  viewport lost its context (black overlay + `glLost`).
- Root cause: no caching of the probe result.
- Fix (verified present): module-level cached probe.
- Regression: full mocked suites (61/61) + real studio specs pass
  without context-loss overlays.

## B81-03 — Missing forceContextLoss on unmount (P2, FIXED in Batch79 close-out, independently verified)

- Combined studio-heavy mocked files exhausted contexts across tests;
  guarded `forceContextLoss()` in dispose fixes it (16/16 combined run).

## B81-04 — Nested interactive element in Assets grid card (P2, FIXED)

- `<Link>` inside `<button>` (invalid nesting, screen-reader hazard).
- Fix: link moved out as a sibling action; verified in mocked + real
  assets→studio click-through.

## B81-05 — Review notes unbounded list (P3, FIXED)

- Capped client display at newest 100 with disclosed note; server
  pagination unchanged (bounded page sizes already).

## B81-06 — Distance labels carried chain `i/N` suffix (P1, FIXED;
  pre-existing worktree breakage, confirmed via git HEAD)

- Single-pair saves now keep the plain label; suffix only when pairs
  > 1. Real spec `arch span` assertions green again.

## Investigated, NOT defects (no change)

- Stale Bearer on POST /auth/login → 401: correct behavior.
- No idempotency keys on measurement/note POSTs: no domain contract;
  UI busy-guards suffice; documented.
- `FindAsync` vs global filters in tests: established pattern used.
- Shell exit-animation stall under headless SwiftShader: tracked as
  R-shell/P2 (pre-existing, outside Studio scope, needs real-browser
  repro before any shell change).
