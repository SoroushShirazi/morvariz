# Regression Evidence (Batch 54 — Actual Runs)

Classification: VERIFIED | MEASURED (lab) — historical results kept separate

- `dotnet build DentalLab.slnx`: 0 errors (Batch 54 runs).
- Unit 77/77, Arch 8/8 (layering intact).
- New `ScaleMeasurementTests` 4/4 (fixture: 5 orgs × full workflow; timings logged: 42ms / 65ms / 43ms / ~2s incl. seeding).
- Full integration suite in-batch: **365/365 in ~75s** (361 prior + 4 new scale tests; no flakes, no reruns).
- Frontend `tsc --noEmit`: not re-run (no `frontend/` changes in-batch; Batch 52 clean stands).
- No weakened assertions; no removed tests; no flakes observed; no reruns needed. Dev DB untouched (read-only inventory + `COUNT(*)` probes only). No staging/production load tests exist or were run.
