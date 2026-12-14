# Tenant-Isolation Security Review

Classification: VERIFIED | FIXED (Batch 48)

Revalidated Batch 48 boundary-by-boundary (code + adversarial tests). Tenant == `OrgId`; clinic is second dimension (portal only); branch is staffing scope, never a boundary.

- VERIFIED — 60+ OrgId/TenantId tables fail-closed (`OperationsDbContext` filters); stores add `IgnoreQueryFilters+Where(OrgId)`; services blind-404; endpoints anchor.
- FIXED (Batch 48, re-verified here) — `TaskComment` now filtered; `EnterpriseTenantIsolationTests.TaskComment_Direct_DbSet_Reads_Are_Tenant_Filtered` proves org-B/no-scope invisibility; `EfMigrationTests.Tenant_filter_isolates_and_fails_closed` green.
- Deliberately unfiltered (documented, no direct-read path): role-grant/price-item (org-checked service paths), refresh (hash lookup + membership check), pre-org security/OTP rows, `DentistPortalScope` (pre-scope need, MembershipId-keyed). No `ParentOrganization/OrganizationGroup/EnterpriseAccount`; no cross-tenant FKs; no shared caches (per-request scopes; `LocalDeterministicAiProvider` stateless).
- VERIFIED per entity family: Organization/Clinic/membership, Case + ProductionTask + QC + approvals/revisions + notes/comments, DigitalAsset + versions (exact-version binding; bytes never leave `assets.download` gate), equipment, inventory/procurement ledgers, finance/shipment, support/feedback/import/studio, audit/outbox/jobs (explicit `TenantId` pass-through; `Empty` only for pre-org audit), AI context (permission-aware retrieval + minimization; cross-tenant test 404; no shared memory), subscription/entitlement (nothing to leak — absent).
- VERIFIED negative paths: cross-tenant lookup 404, identifier substitution rejected at anchor, cross-clinic portal 404, unauthorized export blocked by `*.export` perms + truncation, file-URL manipulation fails (`TryResolve` tenant-prefix + traversal guard), cross-tenant job/outbox impossible (`Empty` tenant rejected; event carries tenant), no cache keys to collide, no cross-org AI context, no enterprise aggregation endpoint.
