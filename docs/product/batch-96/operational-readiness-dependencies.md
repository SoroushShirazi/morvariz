# Operational Readiness Dependencies (Batch96 — reconciled with Batch95)

- Still true: local dev + isolated Test + isolated E2E exist and are tested; staging/production have no evidence (unprovisioned); no CI service (local `verify-gates.ps1` only); 15 GB Test DB makes full restore drills impractical (scratch-pair procedure only); backups unverified; RPO/RTO/SLA unset; no secret vault; no vuln scanner; no TLS/reverse-proxy posture in-repo.
- SaaS adds no new infra dependency (same SQL Server, same filestore, same host loop). M88 applies via the explicit `--migrate`/setup-*.ps1 path (Test + Test_E2E migrated this batch; Dev untouched).
- Launch blockers (unchanged + SaaS): deployment infra, env isolation proof, secret management, backup/restore of real data, monitoring, TLS/DNS, tenant-isolation proof at scale, support process, billing provider + commercial sign-off, export verification with counsel, incident ownership. A correct SaaS codebase is not a deployed SaaS service.
