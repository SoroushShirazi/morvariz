# Digital Studio Current-State Audit (Batch106 — verified from source, not reports)

Scale: 0=absent … 5=verified real-data E2E. Evidence: Studio.tsx (~1900+ lines), ModelViewport.tsx, formats.ts/alignment.ts/meshAnalysis.ts/geometry.test.ts.

| Capability | Lvl | Evidence |
|---|---|---|
| 3D loading (STL/OBJ/PLY, ASCII+binary sniffed) | 5 | formats.ts + studio76 20k-tri mocked + files.spec real upload/download |
| Rendering (perspective/ortho presets, focus, isolate) | 4 | ModelViewport real canvas; headless limits noted |
| Dental asset import (upload+sniffing+hash+version chain) | 4 | M07/AssetLibrary suites; real files.spec upload/persist/download/delete |
| File validation (type/extension/content/size) | 4 | sniffing rejects spoofed; disallowed-type 422 tests |
| Scene hierarchy (collections, visibility, lock) | 4 | collections CRUD, group counts, empty-state |
| Scan roles (upper/lower/antagonist/bite/...) | 1→4* | *NEW this batch: allowlist + persisted link role + UI + tests |
| Tooth association (measurements, chart deep-link) | 4 | CaseChartPage, measureTooth validated server-side |
| Odontogram integration (select↔chart, unassigned handling) | 4 | batch84 specs + chart deep-link spec |
| Dental anatomy context (case header, lines, shade) | 3 | case context shown; no anatomy library (honest gap) |
| Upper/lower arch handling | 2→3* | *NEW: role-scoped groups; no auto-segmentation (explicitly not claimed) |
| Bite registration | 1→2* | *NEW: role value exists; no registration math (labeled future work) |
| Scan alignment (manual transform, overlay, compare) | 4 | alignment.ts + compare/split/overlay UI + undo/redo |
| Mesh diagnostics (preflight, triangles, degenerate aware) | 4 | preflight + review manifest limitations list |
| Measurement (distance/chain/angle/circle + scale confirm) | 4 | persisted CaseMeasurements with unit + tooth |
| Section view | 4 | axis/position/flip + presets |
| Tooth selection | 4 | chart + 3D pick (measure/select flows) |
| Annotation (pins/angles, local+server notes) | 4 | local pins + CaseNote review threads (append-only) |
| Margin-line workflow | 0 | not implemented — no fake UI (correct) |
| Design revisions | 4 | version chain + supersede guards + no auto-attach |
| Review sessions (notes + decisions + replies) | 4 | ReviewNotesPanel, reply threads |
| Approval | 4 | approval-gated handoffs (perm `design.decide`/portal) |
| Handoff (preflight + manifest + production link) | 4 | HandoffPanel + traveler + JobPack |
| Manufacturing integration (manual exchange, file-based) | 3 | file-based + labeled-simulated only (Batch86 boundary kept) |
| Export (manifest + review JSON/PNG, integrity note) | 3 | manifest incl. roles this batch; no CAD/CAM machine export |
| Asset history (versions, supersede chain) | 4 | chains + guards + UI badges |
| Audit trail | 4 | case events + audit writes per mutation |
| Error recovery (per-section errors, retry, no fake success) | 4 | ErrorBox+retry everywhere; blank-app impossible by construction |
| Browser E2E (mocked 97 + real portal/billing/chart/saas/batch97) | 4 | isolated stacks, run-tagged synthetics |

No capability claimed above its evidence. Geometry engine = visualization + inspection + annotation (NOT parametric CAD — labeled as such).
