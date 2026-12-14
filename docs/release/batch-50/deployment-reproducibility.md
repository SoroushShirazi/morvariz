# Deployment Reproducibility

Classification: VERIFIED (all steps below executed or code-verified in-batch)

Another engineer can reproduce release preparation from repo + docs:

- Backend: `dotnet publish src/DentalLab.Api -c Release` VERIFIED in-batch (DLL+EXE+deps emitted; pre-existing warnings only). Canonical path: `deploy/windows/Publish.ps1` (Release win-x64 self-contained + manifest).
- Frontend: `npm ci` + `npm run build` (`tsc --noEmit` + `vite build`) VERIFIED in-batch (built 2.61s; chunk-size warning only). Canonical path: `Publish.ps1` (`npm ci`, `VITE_API_URL=''`, asserts exe + index.html).
- Separation: connection string mandatory param; JWT key per-install RNG; file root/data dir params; no secrets in source (empty placeholders + fail-fast); test DB names appear only in example comments; no test credentials; no debug endpoints in prod (dev-only OpenAPI/DevTools 404 otherwise); no temp provider configs.
- Migrations: `exe --migrate` then exit (additive; backup policy ADR-0016). Workers start as hosted services (cancellation-aware; host-default shutdown timeout). Reverse proxy: same-origin `/api/v1`, Kestrel loopback HTTP default, TLS at proxy, CORS unconfigured = fail-closed, no `ForwardedHeaders` (documented assumption — proxy must preserve host/scheme if deployed behind one).
- Health/logging/monitoring: `/health/live|ready` (self/SQL/filestore/outbox-lag); Serilog console+file with correlation; OTel console dev-only (no OTLP exporter — external monitoring is an operator decision).
- Post-deploy verification: `Verify-Installation.ps1` (manifest SHA256, zero missing/changed/extra) + `/health/ready` poll in `Install.ps1`.
