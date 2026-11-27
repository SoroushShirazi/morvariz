# Background Jobs & Storage Isolation (Batch96)

- Jobs/outbox carry explicit TenantId (existing relay/runner contracts); SaaS introduces no new job types and no tenant-less execution path. Suspended orgs drain without new work; archived orgs start no exports.
- Files: existing per-org namespace + `DigitalAsset` metadata accounting reused via `SaasUsageProbe → IOpsStore` (no second accounting). Cache keys stay org-pinned (no shared key from a tenant-scoped ID alone); SaaS reads add no cache.
- Worker code never bypasses org checks: `SaasUsageService` reads through `IMembershipStore`/`IInvitationStore`/`IOrganizationStore`/`IOpsStore` with `ctx.OrgId`; export manifests never embed file bytes.
- Verified by: global filters on all 4 saas tables, store-level `IgnoreQueryFilters + OrgId` predicates, cross-org tests, and the unchanged Batch73 concurrency suites (dual-relay/dual-runner exact-once).
