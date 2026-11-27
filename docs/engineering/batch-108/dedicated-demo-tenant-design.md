# Dedicated Demo Tenant Design (Batch108)

- One org: **Demo Dental Lab** (`OrgId 3e49f5d0-5822-41b1-3cec-08df3b4490ef`, timeZone UTC) in `DentalLabOs_Demo`. All seed records carry its `OrgId` (verified per table, incl. `AuditEvents.TenantId`).
- Uses the standard tenant architecture — no second tenant system, no special-casing in product code.
- Visibly Demo: org legalName, synthetic `DEMO-` identifiers everywhere, demo banner is the org name itself in the sidebar footer + login is password-based demo accounts (see authentication doc).
- Tenant boundary: server-side `ctx.OrgId` checks per endpoint (defense in depth with `perm:*` policies). Live-verified: owner token vs foreign org GUID → `403`; anonymous → `401` (evidence in demo-e2e-test-report.md).
- Reset removes exactly this org's rows (transactional, FK-quiescent loop over all OrgId tables + join-scoped children + TenantId audit + demo-only users). Test/E2E/Dev untouched by construction (different databases; script refuses other names).
