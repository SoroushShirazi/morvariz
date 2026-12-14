# Geometry Scale Review (Batch 29/39 Baselines Revalidated)

Classification: VERIFIED (semantics preserved) | INFORMATIONAL (browser-only rendering)

No server-side mesh parsing exists (Batch 49/50 finding stands): `StudioService` stores validated points only (`IsFinite`, `|p|<=1e6`, server-recomputed distance, explicit `ScaleIsMillimetres` assertion). Batch 29/39 geometry baselines reduce to: client three.js loading of sniff-gated files + point math. No Batch 39 harness found in-repo (historical reference only — values not re-stated).

- Model loading/memory/GPU/analysis/comparison/deviation/workers/large-mesh/navigation: client-side only; nothing to bound server-side. No precision/sampling change (none made, none proposed). No mesh-limit increase (none proposed).
- Heavy analysis bounded allocation: N/A server-side (no analysis service). A future server/worker geometry service would need caps + timeouts + cancellation as a new milestone — not this batch.
- Node vs browser: no Node geometry benchmark exists or is claimed; browser/GPU results require browser environments (e2e studio/display specs cover rendering paths, not performance profiles).
