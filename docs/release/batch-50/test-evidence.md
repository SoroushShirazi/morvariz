# Test Evidence (Batch 50 — Actual Runs)

Classification: VERIFIED | IMPLEMENTED

## Separation

Historical results (Batches 20–49) are cited only as references in `batch-evidence-consolidation.md`. Everything below was executed in Batch 50 on the current tree.

## Exact Batch 50 executions (isolated Test DB; Dev untouched)

- VERIFIED — `dotnet build DentalLab.slnx`: 0 warnings, 0 errors (NuGetAudit gate active).
- VERIFIED — Unit **77/77** (~69ms); Architecture **8/8** (~714ms).
- VERIFIED — Full integration suite **358/358 in 74s** (real SQL Server, Respawn reset per test, `MigrateAsync` on Test DB only) — covers organization/onboarding, case-to-delivery, assets/versions/portal, production/QC/rework, shipments, inventory/procurement, finance A/R, imports, governance/audit, outbox/jobs/ops, AI copilot (6), enterprise isolation (5), security assurance (6).
- VERIFIED — `npm ci` + `npm run build` (frontend): `tsc --noEmit` clean + `vite build` OK in 2.61s (chunk-size warning only; `node_modules`/`dist` gitignored, tree unchanged).
- VERIFIED — `dotnet publish src/DentalLab.Api -c Release` to isolated TEMP dir: DLL/EXE/deps emitted, pre-existing warnings only; artifact dir outside repo, removed after verification.
- VERIFIED — `dotnet list package --vulnerable --include-transitive`: 0 vulnerable (all 7 projects). `npm audit --omit=dev`: 0.
- VERIFIED — Test DB: `__EFMigrationsHistory` 54 applied rows; Respawn-clean after suite. Dev DB (`DentalLabOs_Dev`, 8732 orgs): read-only `COUNT` probes only — untouched, never migrated; no production migration executed anywhere.
