# Digital Studio Capability Maturity (Batch109)

Full inventory: sub-agent audit of Studio.tsx (4096 lines). Maturity per tool (server = persisted, local = explicit in-UI labels):

**Server-persisted (V1 complete)**: case-asset load (read-only, source preserved), scan-role assign/reassign (`POST …/role`, manifest refresh), distance/chain measurements (POST per-segment + GET + rename + DELETE), review notes + replies (asset-anchored, append-only), handoff create/cancel + preflight + task link, undo/redo of view state, import preflight (SHA-256, degenerate/boundary analysis, 100MB cap, format gate).

**Local-only, labeled in UI (V1 drafting aids)**: pins, angles, line markup, area select, annotation layers, collections, viewpoints, snapshots, sessions, camera/Nav presets, clipping/section planes, compare/split/overlay, Kabsch alignment + deviation, transform gizmo + matrix, scale calibration, exports (JSON manifest/CSV/PNG downloads), local file preview (never uploaded — stated).

**External CAD/CAM (correctly absent, Post-V1)**: parametric authoring, auto-segmentation, CAM, margin-line CAD, undercut clinical thresholds. No icons pretend otherwise; headings state "Real model preview", sources say "stored in this browser only".

**V1 verdict**: viewer + inspection + measurement + annotation-draft + review + handoff = complete and evidenced (loaded-mesh + review-thread screenshots, note persistence asserted via API). Server annotation sync → Post-V1 (item 9).
