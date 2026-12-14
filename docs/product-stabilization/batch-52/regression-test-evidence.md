# Regression Test Evidence (Batch 52 — Actual Runs)

Classification: MEASURED | VERIFIED

Historical results kept separate; everything below ran in Batch 52 on the current tree (isolated Test DB; Dev untouched — this batch issued only a `sys.databases` listing plus Test `__EFMigrationsHistory` reads; zero writes outside Test).

- `dotnet build DentalLab.slnx`: 0 errors (pre-existing xUnit analyzer warnings only; no new warnings introduced).
- Unit **77/77** (~65ms); Architecture **8/8** (~734ms) — layering intact with new `IOrganizationStore` deps.
- New `StabilizationRegressionTests` **3/3**: FAILED pre-fix (writes succeeded — defect reproduced), PASS post-fix (Forbidden + reads preserved).
- Full integration suite **361/361 in ~75s** (358 prior + 3 new; no flakes across two full runs — 358 Batch 50-entry verification + 361 post-fix).
- `tsc --noEmit`: clean (frontend type integrity preserved with zero `frontend/` changes).
- No transient failures observed; no reruns needed. No assertions weakened (new tests assert `forbidden` + read-success; existing suites unmodified).
