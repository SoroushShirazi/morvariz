# Tenant Isolation & Security Audit (Batch97)

Executed: `e2e/batch97.spec.ts` E2E-10 (live 403/404 for clinic, tenant registry, entitlements across two synthetic orgs) + backend cross-org suites (`SaasPlatformTests.CrossOrg`, `PartnerPlatformTests.CrossOrg`, plus Batch88/89/93 isolation tests in the 559 green).

Matrix (all fail-closed, blind-404 preserved): cases, files (namespaced keys), prescriptions (case-scoped), assets, invoices (per-currency, org-pinned), inventory, reports (owner-private + `reports.view`), subscriptions (org-pinned history), integration jobs (TenantId), direct-ID access (NotFound on mismatch), background jobs/outbox (TenantId), webhooks (subscription→partner→org chain), exports (org-pinned manifests), cache (org-prefixed keys), entitlements (org-pinned), credentials (hash + org check), suspension (writes blocked, reads kept), archival (provision/subscribe/export blocked), forged org IDs (route anchor), forged storage refs (namespace miss), stale membership (fresh DB + TokenVersion), portal ceiling (dentist sees own clinic only — portal.spec live).

`platform.admin` remains a reserved string with zero cross-org capability wired. No global superuser. No P0/P1 isolation defect found. Residual: legacy SaaS grandfathering (labeled, tested) — tracked as P2, removal needs backfill decision.
