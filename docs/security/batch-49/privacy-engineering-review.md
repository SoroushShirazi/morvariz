# Privacy Engineering and Data Lifecycle Review

Classification: VERIFIED (inventory) | DECISION REQUIRED (all policy)

## Data inventory (from Domain + stores; no inferred categories)

| Category | Examples | Tenant scope | Access roles | Storage |
|---|---|---|---|---|
| Pseudonymous clinical ref | `Case.PatientRef` (opaque 1–100) | Org | cases.* + portal-own | SQL `cases` |
| Clinical-technical | tooth/shade/material, notes, checklist, inspection reasons, revision bodies, measurement points | Org (+ own-clinic portal slice) | cases/tasks/quality/design perms | SQL |
| Contact PII | clinic/dentist/supplier emails/phones/addresses, invitation emails, app-user emails | Org | crm/procurement/users perms | SQL + Identity |
| Auth secrets | password hashes, OTP hashes, token hashes, TokenVersion | User/org | services only (never read APIs) | SQL Identity |
| Asset bytes | scans, models, PDFs, ZIPs | Org (tenant-prefixed keys) | assets.download + link checks | filestore |
| Financial | invoices/payments/quotes | Org | finance.* | SQL billing |
| Operational | audit/outbox/job rows, depths, failures | Org (pre-org audit `Empty` excluded) | audit.read/export | SQL |

## Lifecycle evaluation

- Minimization/purpose/accuracy: enforced structurally (portal field-redacted DTOs, dentist-by-email resolution, truncation, snapshots) — VERIFIED as implemented.
- Access restriction/auditability: VERIFIED (perm gates + blind 404 + append-only audit with export).
- Retention/deletion/portability/breach-readiness: DECISION REQUIRED — no retention windows, no purge jobs, no erasure workflow, no portability format, no breach runbook owner. `DEL: never physical` is the only standing rule. Do NOT invent legal bases, periods, consent rules, or controller responsibilities.
- Legal review questions (EXTERNAL): controller/processor mapping, residency, cross-border transfer basis, subject-rights handling, processor agreements, breach-notification ownership — all require qualified legal/privacy counsel; code inspection cannot answer them.
