# Platform Operations Access (Batch96)

- No platform administrator exists: `platform.admin` is a reserved permission string with no service or endpoint granting cross-org access. No endpoint lists tenants, subscriptions or usage across orgs; every SaaS route is anchored to `ctx.OrgId == orgId`.
- Legitimate platform operations are per-org and metadata-only: registry read, provisioning state, subscription metadata/history, entitlement evaluation, usage meters, export manifests, service/offboarding state, integration configuration status. All require `saas.read`/`saas.manage` membership in that org.
- Operational event history = the per-org audit trail (same-UoW, redacted, append-only). There is no cross-tenant audit view.
- What is NOT built (by design): tenant list, cross-org search, global usage rollups with customer content, impersonation, bulk operations. Any of these would need a new threat model, human approval and separate audit — documented as unbuilt, not as backlog.
