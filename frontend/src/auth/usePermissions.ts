// Effective permissions for UI gating. `/me/permissions` is scoped to the
// caller's active membership and requires no users.read, so restricted roles
// get truthful gating instead of firing forbidden requests or seeing write
// controls they cannot use. The server remains authoritative for every call.

import { useApi } from '../components/useApi';
import { useAuth } from './session';

interface EffectivePermissions {
  membershipId: string;
  isOwner: boolean;
  permissions: { permission: string }[];
}

export interface PermissionGate {
  /** True once the effective-permission read has settled (or no org applies). */
  ready: boolean;
  can: (permission: string) => boolean;
}

export function usePermissions(orgId: string | undefined): PermissionGate {
  const { memberships } = useAuth();
  const inOrg = Boolean(orgId) && memberships.some((m) => m.orgId === orgId);
  const eff = useApi<EffectivePermissions>(inOrg ? '/me/permissions' : null);
  const ready = !inOrg || Boolean(eff.data);
  return {
    ready,
    can: (permission: string) => {
      if (!inOrg) return false;
      if (!eff.data) return false;
      return eff.data.isOwner || eff.data.permissions.some((p) => p.permission === permission);
    },
  };
}
