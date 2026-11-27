# Customer Support Access Governance (Batch96 — unimplemented by design)

- The current authorization architecture cannot support safe cross-tenant support access, so the capability is NOT implemented. No time-bounded grant, no impersonation, no break-glass endpoint exists in `src`.
- If ever required, the design must include (all mandatory): customer authorization or documented policy, reason, specific tenant, specific operation, read/write classification, approval, audit record, expiration, revocation — with per-request enforcement in backend logic, never UI-only.
- Explicitly forbidden: broad permanent impersonation, silent org-admin impersonation, bypassing tenant/service authorization, using `platform.admin` as a skeleton key.
- Support today = the customer’s own members with `support.manage`/`support.assign` (per-org tickets) plus audited per-org SaaS metadata. Cross-tenant help requires the customer to act in their own tenant.
