# Control-Plane / Data-Plane Boundary (Batch96)

- Data plane (customer content, tenant-isolated): cases, clinics, dentists, prescriptions, assets, Studio, production, QC, rework, inventory, procurement, finance, shipments, documents, users, branches, workcells.
- Control plane (platform metadata, per-org, never customer content): `TenantRegistry` (display, provisioning/lifecycle state, config revision, service/offboarding state), `SaasSubscription` revisions (plan code + status + reason), `TenantEntitlementOverride` (feature + allowed + reason), `TenantExportManifest` (scope + format + status + hash), plan catalog (code-defined features), usage meters (live counts).
- Separation rules enforced: control-plane services never read customer rows (only counts via existing stores); SaaS endpoints require `saas.read`/`saas.manage` + org anchor; no platform-wide read (every query pins OrgId); support access has no bypass (see support-access doc — unimplemented by design); suspension preserves data, never exposes it.
- `platform.admin` is a reserved string, not a capability: no endpoint grants cross-org reads to it, no test proves such access, and none is introduced here.
