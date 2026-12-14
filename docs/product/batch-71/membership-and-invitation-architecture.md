# Membership and Invitation Architecture (verified from source)

## Entities (`Domain/Identity`)
- **Membership**: MembershipId, UserId, OrgId, BranchId?, Status (Active/Suspended/Removed),
  TokenVersion, CreatedAtUtc. No ClinicId (portal scope is a separate row).
- **DentistPortalScope**: MembershipId PK, OrgId, ClinicId — per-request re-checked by middleware.
- **Invitation**: InvitationId, OrgId, Email (lowercased), TokenHash (SHA-256, never the raw
  token), State (Pending/Accepted/Revoked), ExpiresAtUtc, CreatedBy, CreatedAtUtc, ClinicId?,
  InvitedRoleIds (JSON snapshot).
- **OrgRole / grants**: role definitions + member-role links + permission rows.

## Services (`Application/Identity`)
- **MembershipService**: invite (users.invite, email/roster/ceiling checks, audit
  `membership.invited`), accept (anonymous, expiry/replay/SoD checks), revoke (pending only),
  suspend/remove/reactivate (users.manage, self-change blocked, owner protected, idempotent),
  SetBranch/SetRoles (users.manage/roles.manage, non-owner grant limits, clinic ceiling),
  ListMembers/ListPendingInvitations (scoped reads), GetEffectivePermissions (read-only union).
- **RoleService**: create/rename/delete/set-permissions (roles.manage; unknown-perm rejection,
  zero-grant delete, non-owner grant limits, clinic-ceiling on grantee roles).
- **LeaveService**: Draft→Submitted→Approved/Rejected + Cancel (SoD: never own approval;
  overlap conflicts; manager-or-owner scoping).
- **Suspended-org write gate (Batch71, new)**: `EnsureWritableAsync` on all three services;
  every mutating method above checks it after the permission check. Reads untouched.
  `AcceptAsync` deliberately ungated (joining never mutates org data; the new member still
  cannot write while suspended).

## Endpoints (`Api/Endpoints/GovernanceEndpoints.cs`)
Members/invitations/roles/branches/audit/export/skills/credentials/leave + transfer-ownership
(current-owner-only, no perm string) + anonymous accept (rate-limited). All org-scoped paths
re-check `ctx.OrgId`; blind-404s on foreign ids; validation filters on inputs.

## Guards matrix (all verified in code, not assumed)
| Rule | Where |
|---|---|
| No self-suspend/remove/role-change (owner bypass only for roles) | MembershipService L~303/257 |
| Owner cannot be suspended/removed | SetStatusAsync L~314 |
| Non-owner cannot grant unheld perms | SetRolesAsync, RoleService.SetPermissionsAsync |
| Clinic ceiling enforced on invite/grant | MembershipService, RoleService |
| Invitation expiry + single-use race guard | AcceptAsync |
| Suspended org blocks governance writes | Batch71 EnsureWritableAsync ×3 services |
| No last-admin rule | Documented gap (transfer-ownership is the mitigation) |
