// Portal approvals access: pure projection of the server-side canApprove flag.
// The GET approvals projection is the source of truth (`canApprove` boolean,
// `permissions` array). Older projections without those fields fall back to the
// case-level `canWrite` gate so the form keeps its previous behavior. While the
// projection is loading (null/undefined) the form stays hidden — never open by
// default.
export function resolvePortalCanApprove(
  access: { canApprove?: boolean; permissions?: string[] } | null | undefined,
  canWrite: boolean,
): boolean {
  if (!access) return false;
  if (typeof access.canApprove === 'boolean') return access.canApprove && canWrite;
  if (Array.isArray(access.permissions) && access.permissions.length > 0) {
    return access.permissions.includes('portal.approve') && canWrite;
  }
  return canWrite;
}
