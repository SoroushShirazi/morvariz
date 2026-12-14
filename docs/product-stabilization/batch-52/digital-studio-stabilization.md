# Digital Studio Stabilization

Classification: VERIFIED (no defect; guard added as part of P1-01)

Units: `ScaleIsMillimetres` stored only as explicit operator assertion; `DistanceModelUnits` server-recomputed; API never invents millimetres (Batch 52 re-verified `StudioService.cs:5-6,95`). No unit reinterpretation, no math-semantics change. Version pinning (`AssetId+Version`, attachment-link gate, blind 404s), review requests, QC asset references, and append-only measurement rows unchanged. The only Studio change is the suspension guard on create/rename/delete (writes blocked, `ListAsync` reads preserved — regression test covers create-block). No GPU/browser measurements claimed; no deviation-method changes; cancellation/resource behavior untouched.
