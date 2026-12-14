# Tenant Registry (Batch96)

- Table `saas.TenantRegistries`, PK `OrgId` (logical reference to `org.Organizations.OrgId`; no cross-schema FK per repo rule). Fields: DisplayName, ProvisioningState, LifecycleState, ConfigRevision, CreatedAtUtc, ActivatedAtUtc?, ServiceStatus, OffboardingState.
- The registry is operational metadata only: it never duplicates Organization identity, never stores customer content, never serves as an alternate login scope. `GetAsync` returns blind-404 when the row is missing or belongs to another org.
- Provisioning (`EnsureProvisionedAsync`, `saas.manage`): creates the registry row (Provisioned/Active) + a Draft `starter` subscription when missing; renames bump ConfigRevision. Idempotent: repeated calls converge (test: `Provisioning_Is_Idempotent_And_References_OrgId`).
- Offboarding (`RequestOffboardingAsync`): sets LifecycleState=Offboarding, OffboardingState=Requested. Deactivation/archive/deletion are separate human decisions, never automatic.
