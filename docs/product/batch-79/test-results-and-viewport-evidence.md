# Batch79 — Test Results & Viewport Evidence

## Unit (`npm run test:unit`, vitest)

18/18 `src/studio/geometry.test.ts`: angles (90/60/zero-arm), chain
sums, unit-triangle area, closed/open/degenerate meshes, component
splits/joins, Kabsch identity + 90°Z+t recovery (≤1e-6) + collinear
rejection, unit-circle + collinear rejection, deviation identical/shift.

## Mocked browser (`playwright.mock.config.ts`, Test API :5199 + vite :5190)

- New `e2e-mock/batch79.spec.ts`: 3/3 (queue + provenance + dup refusal;
  collections/lock/bulk; modes + viewpoints + export manifest).
- Full suite: 56/56 (incl. studio76/responsive76/screenshots76/assets).

## Real browser (isolated stack :5299/:5290, E2E DB)

- `e2e/studio.spec.ts`: 18/18 desktop + mobile (incl. real-geometry
  measurement persistence, empty/rename/visibility/focus/presets,
  corrupt/unsupported rejection, version chain, GLB valid/truncated).
- `e2e/design.spec.ts`: 4/4 (approvals + revisions untouched).

## Test-side-only assertion updates (product unchanged in behavior)

- `studio.spec.ts`: scoped Triangles/Extent assertions to the Model info
  panel (Batch79 cards repeat the count); `back`→`Back` (exact is
  case-sensitive); corrupt/truncated expectations moved from global alert
  to the per-file queue Failed state (new honest contract); canvas
  re-focused into view before coordinate clicks (side panel grew).

## Static gates

- `tsc --noEmit`: clean. `vite build`: success.

## Product bugs found & fixed by verification

1. `setError` inside a state updater (StrictMode double-invoke loop) →
   moved out of the updater.
2. `webglAvailable()` allocated a GL context per render → viewport
   context loss under re-renders → cached probe.
3. Queue-less failure UX for corrupt files → per-file Failed states
   (spec contract updated).
4. Distance labels carried chain `i/N` suffixes (pre-existing worktree
   breakage) → suffix only for multi-pair saves.
5. Cross-test GL exhaustion → `forceContextLoss()` on viewport unmount.

## Viewport/device matrix

- Desktop browser (system Chrome, headless): 1280×800 — full suites.
- Emulated viewports: mobile-390 specs green; 390×844 manual layout
  check (no physical device — stated, not claimed).
- Formats exercised: STL (ASCII/binary), GLB self-contained +
  truncated rejection, unsupported PNG rejection.
