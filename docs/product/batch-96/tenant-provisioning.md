# Tenant Provisioning (Batch96)

- Reuses `OrganizationService.CreateAsync` (unique legal name, owner membership, Administrator/Member/Dentist roles with `saas.*` on Administrator). No duplicate org-creation path.
- Provisioning stages (recorded on the registry): Requested → Approved → Provisioning → Provisioned → Active. Suspended/ReactivationPending/Offboarding/Archived reuse `OrgStatus` as source of truth.
- Explicit steps: create organization (existing) → establish membership (existing) → initialize configuration (registry row, revision 1) → default catalog (plan catalog is code, nothing to seed) → file-storage namespace (existing per-org root, verified by usage probe) → lifecycle state (Active) → enabled modules (entitlements evaluated, nothing force-enabled) → isolation verified (registry + subscription + export all org-pinned).
- Failure handling: duplicate org name → Conflict (existing rule); partial provisioning → safe retry (idempotent ensure); storage failure → provision aborts before ActivatedAtUtc; invalid state → Validation/Conflict, never silent success. No automatic deletion of partial rows (operator reviews).
