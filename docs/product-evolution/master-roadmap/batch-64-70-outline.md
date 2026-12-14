# Batches 64–70 Outline (Not Approved for Early Execution)

Each starts with its own evidence review; none may be pulled forward without the dependency check in `batch-dependency-map.md`.

- 64 Manufacturing integration readiness: asset model/files/versions/CAD-CAM/metadata/formats/pipeline + adapter architecture + security/failure design + synthetic tests. NEVER: invented device support, G-code execution, machine commands. Needs: known devices/protocols first.
- 65 Advanced analytics: metric definition/source/calculation/time-basis/missing-data/tenant-scope/limitations per metric; no invented KPIs, no cross-org exposure, no authoritative-incomplete metrics.
- 66 AI & 3D evolution: current local-only boundaries preserved unless explicitly redesigned (provider + DPA + UI renderer test required); summaries/anomaly/search/metadata/3D-viewer/comparison visualization; never clinical diagnosis/autonomy; sampled-vs-exact deviation distinguished with units/tolerances; no invented thresholds.
- 67 Security & enterprise hardening: auth/authZ/tenant/sessions/secrets/uploads/downloads/rate-limit/audit/headers/CORS/CSP/HSTS/deps/exports/recovery/admin/workers/ops-access; no restrictive policy without compatibility check; no compliance claims; reproducible evidence + regression tests.
- 68 Performance & scalability: measured baselines first (API/SQL/upload/files/3D/QC/mfg/analytics/outbox/jobs); synthetic isolated fixtures; no production-capacity extrapolation; no cache without invalidation + tenant design; every optimization with before/after.
- 69 UX consistency: journey-based review (onboarding→settings incl. AI/3D where applicable); no whole-product redesign without evidence; identity + behavior preserved.
- 70 Release readiness: full evidence rollup (builds/tests/security/deps/migrations/backup+staging/rollback/monitoring/ownership/docs/limits/decisions/pilot auth) with one of NOT READY / INTERNAL STAGING / CONTROLLED PILOT REVIEW / PILOT AUTHORIZED / PRODUCTION AUTHORIZED — never promoted without evidence + human authorization.
