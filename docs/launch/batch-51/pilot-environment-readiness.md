# Pilot Environment Readiness

Classification: VERIFIED | DECISION REQUIRED | UNSUPPORTED | EXTERNAL

Verified against `deploy/windows/*.ps1`, `Program.cs`, `appsettings.*`, health/OTel wiring (Batch 50 evidence re-confirmed; no infra changed since).

## Per-area status

| Area | Status | Evidence / gap |
|---|---|---|
| Backend config | IMPLEMENTED | `Publish.ps1` Release win-x64 + manifest; `Install.ps1` mandatory conn-string, RNG JWT key, ACL lock, `--migrate`, service registration, 120s `/health/ready` poll |
| Frontend config | IMPLEMENTED | `npm ci` + `VITE_API_URL=''` build verified; optional `Frontend:Path` hosting + SPA fallback preserving `/api|/health` 404s |
| Database connection | DECISION REQUIRED | No staging/pilot/prod database exists (only Dev + Test). Connection string is an install-time mandatory param — value requires operator + host decision |
| Migration procedure | IMPLEMENTED | `exe --migrate` then exit; additive history; staged procedure documented (backup → migrate → smoke) |
| File storage | DECISION REQUIRED | `DataDir/files` path is an install param; pilot volume needs a provisioned disk + inclusion in the backup set |
| Workers/Outbox relay | IMPLEMENTED | Hosted services, cancellation-aware; start with app; no separate provisioning |
| Notifications | UNSUPPORTED | No system exists; pilot must not promise them |
| Logging/monitoring | IMPLEMENTED WITH LIMITATIONS | Serilog + correlation + diagnostics counters; no OTLP exporter, no alerting service (operator decision) |
| Health checks | IMPLEMENTED | `/health/live|ready` (self/SQL/filestore/outbox-lag) |
| HTTPS/TLS | DECISION REQUIRED | Kestrel loopback HTTP default; TLS terminates at reverse proxy (operator provides cert + proxy; no `ForwardedHeaders` in code — proxy must preserve host/scheme) |
| CORS | VERIFIED (fail-closed) | No `AddCors/UseCors`; same-origin only |
| Secrets | IMPLEMENTED | Per-install RNG key, ACL-locked file, env-only pepper; no committed secrets |
| Backup/restore | DECISION REQUIRED (P1-01) | Scripts present and reviewed; **drill unwitnessed** — blocks production data |

## Environment separation

Development (`DentalLabOs_Dev`, dev-only OpenAPI/DevTools) / Testing (`DentalLabOs_Test`, Respawn) exist. Staging / Pilot / Production: **do not exist** — provisioning (hosts, SQL instances, backup share, TLS, DNS) is EXTERNAL infrastructure work. The pilot MUST NOT be pointed at Development or Test databases (would corrupt isolation + evidence).
