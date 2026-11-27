# Security & Privacy Release Review (Batch109)

Re-verified, no new code weakening anything:
- Tenant isolation: `ctx.OrgId` authority + blind 404/403; live 403/401 matrix on Demo; isolation suites in backend (cited, not re-run — shared-DB reset risk).
- Roles/permissions: catalog allowlist, Technician least-privilege, `platform.admin` grants nothing, SoD pairs (quality inspect≠override, payment record≠refund).
- Files: authorized download (`/files/{id}/content` with membership check), no path traversal (ID-keyed storage), 100MB cap + format gate in Studio, STL validated before parse.
- Secrets: dev-only keys via env (never committed — repo has only `.example`); demo creds in `$env:TEMP` only; no secrets in evidence/logs/artifacts (RC manifest contains hashes + versions only).
- Privacy: synthetic data only (DEMO-*, demo.lab); no real patient data anywhere in Demo; PWA caches no private data; logs redact via problem+json (no PII beyond demo names).
- Rate limiting on auth; CSRF/antiforgery per existing setup; no public exposure beyond loopback (tunnel blocked pending cloudflared).
- No pentest/GDPR/ISO claims. No new vuln scan tooling available — recorded as monitoring gap, not a pass.
