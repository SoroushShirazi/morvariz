# Batch76 — 3D Feature Functional Matrix (B1)

Levels: S=source-verified · B=build · M=mocked browser · V=viewport (emulated) · E=real-API E2E · P=physical device (none claimed).

| Tool | Visible | Behavior | D | T | Errors |
|---|---|---|---|---|---|
| Load case asset | yes | real parse+upsert | S/B/M | touch-tap | corrupt→ErrorBox, unsupported→refuse |
| Sample load | yes | real STL | S/B/M/E | tap | empty/denied handled |
| Local file + drag-drop | yes | real, 100MiB cap | S/B/M | tap/drag | empty/oversize/bad-ext rejected |
| Multi-model add/select/hide/isolate/remove | yes | real | S/B/M | tap | guards (empty selection etc.) |
| Camera presets (7) + fit + frame | yes | real reposition | S/B/M | tap, dblclick=fit (new) | no-op guards |
| Active preset indicator | yes (new) | last-applied dot+aria | S/B/M | tap | n/a (display) |
| Rendering modes/colors/opacity | yes | real | S/B/M | tap sliders | points-cloud limits labeled |
| Lighting presets | yes | real | S/B | tap | n/a |
| Grid/axes/box helpers | yes | real | S/B/M | — | — |
| Distance/chain measurement | yes | real math+server save | S/B/M/E | tap-to-place | no-hit ignored; invalid refused |
| Angle (local) | yes | real, local-only (labeled) | S/B | tap | n/a |
| Pins (local) | yes | real, local-only (labeled) | S/B | tap | n/a |
| Section plane | yes | real visual-only (labeled) | S/B/M/E | slider+tap | resets on case switch (tested) |
| Split/side-by-side | yes | real (3 RAF loops noted) | S/B | tap | — |
| Overlay compare | yes | real, no auto-align (labeled) | S/B | tap | — |
| Transform gizmo+numeric | yes | real visual-only (labeled) | S/B | drag/tap | points-cloud guard |
| Undo/redo (scoped) | yes | real, labeled scope | S/B | tap | empty-stack disabled |
| Fullscreen | yes (new) | real + denial note | S/B/M | tap | denial → inline note |
| Screenshot | yes | real PNG download | S/B/E | tap | null-guarded |
| Stats/diagnostics | yes | real from mesh | S/B/M | — | empty-state honest |
| Case context/deep link/reset | yes | real | S/B/E | — | blind-404 preserved |
| Version display | yes | display only (correct) | S/B/E | — | no fork claim |
| Compare pickers | yes | real, 44px (fixed) | S/B | tap | — |
| Tool drawer (mobile) | yes (new) | show/hide, lg-always-open | S/B/M | tap | — |
| Context-loss fallback | n/a (recovery) | real listener+reload UI | S/B | — | untestable here (no fault injection) |
| Suspend-on-hidden | n/a | real RAF gate | S/B | — | route unmount still the full stop |
| DPR re-eval/cap | n/a | real | S/B | — | no fps claim |

P (physical device): none. Viewport: emulated 390/1280 only.
