# SaaS Maturity Audit (Batch97 — independent re-verification)

- Identity: OrgId authoritative; registry keyed by OrgId, never an alternate login.
- Planes: data (customer) vs control (metadata-only, per-org) separated; no cross-org endpoint.
- Provisioning: idempotent, tested. Entitlements: plan+override evaluated backend; enforced on partner V1 (live test denies on override). Permissions: distinct from entitlements, both required.
- Usage: 5 live meters with unit/source/rule; no quotas invented. Billing: no provider → no adapter, PastDue blocked, no charges, no MRR.
- Suspension/reactivation: on OrgStatus, tested live (E2E-01 stack + saas.spec). Export: allowlisted scopes, org-pinned, never auto-deletes. Offboarding: state-only.
- Support access: no cross-tenant capability exists (by design). Jobs/outbox/files/exports/cache all org-scoped.
- Distinctions honored: entitlement ≠ permission ≠ workflow state ≠ infrastructure availability — each denial carries its own reason (plan/override/perm/status).
