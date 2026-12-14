# Security Remediation (Batch 49 Revalidation)

Classification: FIXED (P1-01 authorization-policy bypass) | VERIFIED (no new vuln)

The suspension bypass was a policy-enforcement defect with integrity impact: QC verdicts, task transitions, tickets, measurements, views, and portal notes writable in suspended orgs. Fixed via service-level guards (same pattern as the 15 previously guarded services); permission model, tenant isolation, file/upload/parser controls, input validation, logging redaction, worker scope, and AI boundaries re-verified intact — 46-test security selection (SecurityAssurance + Headers + Enterprise + AiCopilot + DentistPortal + Outbox/Job/Ops/EfMigration/TaskComments) green inside the 361 run, plus Arch 8/8 (new `IOrganizationStore` deps respect layering). No penetration testing performed; no credentials modified; no legal claims made. Remaining gated items (portal perm, AV, CSP/HSTS) unchanged by design.
