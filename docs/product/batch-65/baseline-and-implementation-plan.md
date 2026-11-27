# Batch 65 Baseline & Implementation Plan

## Baseline (2026-11-04, HEAD bacb410 detached, 29 modified tracked + 28 untracked incl. Batch64 test-only file)
Pre-existing user work preserved (frontend UX fixes, backend suspension guards, Batch58-64 docs). Foreign `calm-wolf` vite on :5173 (do not touch); :5199 free; no dotnet runners active except idle MSBuild nodes.

## Prior-batch state (re-verified, not assumed)
- Auth flow unchanged since Batch58 (file unmodified in tree; selection contract at AuthService:48-52). Batch64 classification stands: Batch58 401 unexplained-but-bounded; memberless-401 mechanism proven in Batch63.
- Task-start concurrency: service guard + WhenAll test (Batch64, 11/11 rowversion path observed); HTTP 409 mapping source-only.
- Browser E2E: 488 cases / 61 files discovered, 0 executed (blocked: foreign :5173, shared-Test-DB accumulation).
- 3D Studio as-built: single-model viewport, STL/OBJ/PLY/GLB parse, presets (no Bottom), fit, wireframe, measure (distance, server-saved), section (horizontal + slider), pins NONE, angles NONE, chain NONE, gizmo NONE, undo NONE, compare NONE, prefs NONE, screenshot NONE, grid/axes fixed-on, materials fixed, lighting fixed, opacity fixed, ortho NONE, points-mode NONE, bbox NONE, diagnostics basic (tri/vert/dims), metadata minimal, no-DnD, no .gltf route, native selects fixed (Batch63), reduced-motion + keyboard center-measure (Batch63), format registry unified (Batch63).

## 3D delivery plan (28 IDs; 3D-09 ortho + 3D-10 cube deferred with reasons)
Foundation: i18n keys (fa/en/ar/de) → `studio/meshAnalysis.ts` (pure: analyzeMesh, angleAt, chainLength, formatModelUnits) → `ModelViewport` multi-model extension (models[], render modes, grid/axes/bbox helpers, lighting presets, gizmo, pick, screenshot capture, disposal) → `Studio.tsx` (library state, DnD, validation, metadata, tree/isolate, bottom preset, fit-selection, chain, angles, pins/localStorage, section axis, diagnostics UI, transform panel, undo/redo, compare panes, overlay, latest badge, prefs/localStorage, export). No new packages (TransformControls from three examples). No backend changes. No clinical claims; units labeled model-units unless operator asserts mm (existing convention).

## Non-3D plan (≥8, frontend-only, verified gaps)
N1 reservation→case link; N2-N8 selected at implementation from verified gaps (queue/cases/desk/finance/governance/members/portal/shipments/audit surfaces), each with before/after + test evidence (tsc/build; backend suites where touched).

## Verification plan
tsc --noEmit + vite build after each increment; backend: new tests (TaskStartHttpConflict, AuthMembershipScope already green) + rerun Production/Finance/Inventory/ApiContract suites when foreign activity subsides; no Dev writes; no E2E (blocked, documented); no scratch-DB creation (shared-server load + Batch64 already closed the question set — Kestrel work is static + HTTP regression tests only).
