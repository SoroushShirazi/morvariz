# Feature 40 — PERMISSIONS.md

New permissions (in `PermissionCatalog.All`): `branding.read`
(view settings/preview/history), `branding.manage` (edit/publish/logo/
domains/email). Logo upload additionally requires `assets.upload`
(reuses the hardened pipeline; no bypass). Portal ceiling unchanged
(`portal.read`, `portal.orders.create` only) — clinic users have no
branding permissions and cannot reach any branding endpoint.

## Matrix

| Actor | View | Edit/publish | Logo upload | Domains | Email preview | Portal view |
|---|---|---|---|---|---|---|
| Owner | ✅ (implicit all) | ✅ | ✅ | ✅ | ✅ | ✅ |
| Org admin (branding.manage) | ✅ | ✅ | ✅ (+assets.upload) | ✅ | ✅ | ✅ |
| Branding viewer (branding.read) | ✅ | 403 | 403 | read-only list | ✅ | ✅ |
| Staff w/o branding perms | 403 | 403 | 403 | 403 | 403 | n/a (staff portal view allowed? see below) |
| Clinic user | — | — | — | — | — | ✅ published/fallback only |
| Anonymous | 401 | 401 | 401 | 401 | 401 | 401 |
| Other org (any role) | 403 | 403 | 403 | 403 | 403 | 403 on cross-org host |

Staff portal-brand read: permitted for staff too (branding.read) so the
laboratory can verify the customer view; clinic users see only their own
org via the portal scope. Owners bypass all checks (`IsOwner`).

## Enforcement

Server-side on every endpoint (`RequireAuthorization("perm:branding.*")`
+ service gates: membership active, token version, org active, org match).
Frontend gating: nav entry hidden without `branding.read`; settings page
shows the forbidden state on 403; mutation errors surface honestly.
Stale sessions: membership/token revalidated per request; org switch
re-resolves branding (provider clears on context change).
