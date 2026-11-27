# Known Limitations (Batch65 — Honest List)

1. 3D visual/runtime behavior unverified (no browser tooling): rendering, drag-drop feel, gizmo dragging, lighting look, section position, screenshot pixels, compare layouts, touch, RTL visuals. Code is compile-verified + logic-reviewed only.
2. 3D-09 orthographic projection skipped: single PerspectiveCamera + OrbitControls lifecycle (Batch63-verified); swapping cameras risks that stability. Documented alternative: none (not faked with narrow-FOV).
3. 3D-10 orientation cube skipped: needs a second render pass; preset group + frame-selection cover the function.
4. Undo/redo excludes camera, server measurements, model add/remove, compare slots (labeled; snapshots are visual-scene only).
5. Chain cap 24 points; history cap 50; local preview cap 100 MB; boundary-edge analysis skipped above 2M vertices (returns null, displayed as —). All documented in code/docs, none clinical.
6. Points-mode models cannot use the gizmo (button disabled with reason); measurements on rotated models are stored in rotated-model space (consistent re-display, server recompute unchanged).
7. `.gltf` is preview-only; case persistence stays GLB-only (server allowlist). UE note in registry.
8. Backend: HTTP-409 mapping proven over the wire; task business-guard path under true overlap observed 0/11 (code path stands, covered sequentially elsewhere). Kestrel Batch58 instance still layer-undetermined (no fix invented).
9. Browser E2E still 0/488 (blockers unchanged). No pilot/production readiness claimed.
10. Pre-existing tree dirt (29 modified files from prior batches) preserved untouched; Batch65 net effect: frontend pages/studio/i18n edits + `studio/meshAnalysis.ts` + 2 test files + 12 docs. No commits/pushes; Dev read-only; retained Batch58 artifacts untouched.
