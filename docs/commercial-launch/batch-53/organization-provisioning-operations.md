# Organization Provisioning Operations

Classification: VERIFIED (existing services reused; no second system)

Repeated provisioning uses only `OrganizationService`, `MembershipService`, `RoleService` + existing authZ contracts (verified by M04 suites + Batch 52/53 re-runs):

- Ownership: creator becomes owner (`OwnerMembershipId`); transfer owner-only + same-org + RowVersion race → 409.
- Unique identification: `OrgId` GUID PK + `NameExists` conflict path; no human-readable slug to collide.
- Initial admin association: atomic with creation (org + owner membership + 3 seeded roles in one flow).
- Membership/permission assignment: invite→accept with roster/ceiling checks; non-escalation; portal ceiling enforced at invite, role-set, and role-definition layers.
- Subscription/entitlement association: NOT SUPPORTED — no fields, no enforcement; record commercial terms outside the system (manual admin) until a SaaS model is approved. Prevents: entitlement leakage (nothing to leak), wrong-plan assignment (no plans).
- Tenant-specific configuration: time zone, branches, per-row catalog/pricing/clinic overrides (all `OrgId`-scoped + filtered).
- Audit history: `organization.*`, `invitation.*`, `membership.*`, `role.*`, `ownership.transferred` — queryable + exportable per org.
- Suspension/reactivation: writes blocked, reads preserved (Batch 52: all business-data services guarded); admin functions intentionally survive suspension (recovery rationale documented).

Preventions (all suite-proven): duplicate provisioning (409 + idempotent invite paths), cross-tenant membership (per-org rows + blind 404), wrong admin assignment (same-org checks), access inheritance (no ambient privilege; re-login per org).
