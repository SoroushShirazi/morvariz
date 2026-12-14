# Organization Provisioning and Lifecycle

Classification: VERIFIED | IMPLEMENTED | DECISION REQUIRED | UNSUPPORTED

## Supported today (IMPLEMENTED)

- Creation: `POST /api/v1/orgs/` (sole `[AllowMemberless]` endpoint; `sub` from memberless JWT) → `OrganizationService.CreateAsync` (name-required, `NameExists` conflict) → `Status=Active`, owner `Membership{Active}`, `OwnerMembershipId`, seed roles `Administrator(16 perms)/Member/Dentist(ceiling)`, audit `organization.created`.
- Initial admin: creator becomes owner; `IsOwner` bypasses per-org perm checks (org-scoped, not platform-wide).
- Membership lifecycle: invite (hash token, TTL 7d default 1–30, clinic+roster checks) → accept (re-validate, ceiling, scope row) → suspend/remove (reason mandatory, no self-target, owner protected, `TokenVersion++`) → reactivate (`Suspended→Active` only; `Removed` never reactivates, must re-invite). Revoke pending invites. All audited.
- Configuration: `TimeZone`, branches (create/deactivate, no delete), ownership transfer (current-owner-only, same-org active target, RowVersion race → 409).
- Suspension enforcement: `EnsureWritableAsync` in `OrganizationService` + copied to Crm/Case/Catalog/Pricing/Finance/Shipment/Procurement/Equipment — `Suspended` blocks writes (403) but keeps scoped reads + audit (REQ-ORG-01). `Archived` rejects at middleware (401). Proven by `Suspended_Org_Blocks_Writes_Keeps_Reads` + `M05CrmCatalogTests.Suspended_Org_Blocks_Crm_Writes`.

## Missing / ambiguous (DECISION REQUIRED, do not invent)

- No suspend/reactivate/archive endpoints (status changed only by direct store/test paths today); no reactivation workflow for `Suspended` orgs exposed via API.
- No subscription association/entitlement assignment (SaaS absent).
- No deactivation vs closure semantics, no export-readiness checklist per org, no retention/legal policy for closure.
- UNSUPPORTED — Permanent organization deletion / data destruction: forbidden without explicit retention + legal policy. Domain rule is `DEL: never physical (suspend/archive)`.

## Scale note

Single-org creation is O(1) (org + owner membership + 3 roles). Enterprise scale needs no provisioning change until group/billing models are approved.
