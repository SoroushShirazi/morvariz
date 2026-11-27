# Tenant Lifecycle (Batch96)

- Source of truth for writability: `OrgStatus` (Active/Suspended/Archived) via `EnsureWritableAsync` in every mutating service. SaaS lifecycle states mirror it; they never override it.
- Suspend (`saas.manage` + reason required): OrgStatus→Suspended, registry LifecycleState→Suspended, ServiceStatus→Suspended. Reads preserved (clinics, subscriptions, usage, exports remain queryable); all writes blocked with `forbidden` (test: `Suspension_Blocks_Writes_But_Preserves_Reads_And_Data`).
- Reactivate: Suspended→Active only (Archived→Active rejected; Active→Active rejected as Conflict). Controlled: requires `saas.manage`, audited, no automatic reactivation from any callback.
- Archive: no endpoint; `Archived` orgs reject provisioning, new subscriptions, new exports. Deletion: no endpoint, no retention invention, no legal-hold override (see export/offboarding doc).
- Subscription status changes never auto-suspend the org: commercial state and tenant writability are separate, reviewed decisions.
