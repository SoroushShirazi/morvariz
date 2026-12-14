# Enterprise Identity and Delegation

Classification: VERIFIED | IMPLEMENTED | DECISION REQUIRED | UNSUPPORTED

## Supported roles (IMPLEMENTED)

Org administrators (owner + `Administrator` role: `users.*,roles.manage,organization.manage,branches.manage,audit.read`), operational managers (custom roles via `RoleService`, non-owners cannot grant unheld perms), clinic-scoped portal users (ceiling `{portal.read,portal.orders.create}`), read-only reviewers (custom role with `*.read` only), no department layer (no Department entity — do not invent). Platform administrators: NONE (string `platform.admin` reserved, zero enforcement). Delegated support roles: NONE (no impersonation; zero `impersonat` hits).

## Membership operations (IMPLEMENTED)

Add (invite+accept with roster/ceiling checks), remove/suspend (reason, protections, `TokenVersion++`), role changes (`SetRolesAsync` with escalation guards + grantee `TokenVersion++`), branch assignment, invitation security (32B CSPRNG, SHA256 hash, expiry, single-use 409, revoke), access revocation (status + `TokenVersion` mismatch → generic 401 at middleware; refresh reuse revokes family + audit), full audit history (`organization.created`, `ownership.transferred`, `invitation.*`, `membership.*`, `role.*`, `auth.*` via `GET /orgs/{id}/audit[/export]`).

## Multi-org membership (VERIFIED)

One `UserId` → N `Memberships` (`ListActiveByUser`, `FindActiveAsync`; `UX_Membership_Active_User_Org`). Switching = re-login with `organizationId` (auto-select if 1, `requiresSelection` if many). Each JWT binds exactly one `membership_id+org+mv+branch?+portalClinic?`. Proven: `MultiOrg_Memberships_Are_Independent_No_Privilege_Carryover` (pending invite grants nothing; cross-org reads 404). No privilege carryover by construction.

## Prohibited without approval

No org impersonation, no unrestricted support access, no `Removed→Active` reactivation, no owner self-suspension/removal, no new privileged roles without justification + review. SSO/SCIM: no requirement evidenced; do not implement against invented contracts.
