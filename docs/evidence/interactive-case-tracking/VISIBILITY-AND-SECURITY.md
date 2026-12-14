# Feature 37 — VISIBILITY-AND-SECURITY.md

## Boundary model

| Dimension | Enforcement point |
| --- | --- |
| Tenant | `Case.OrgId`, every store query scoped by `OrgId`; foreign ids are blind 404s |
| Organization state | `EnsurePortalCaseAsync` requires `OrgStatus.Active` |
| Clinic | `MembershipContext.PortalClinicId` re-read per request from `DentistPortalScope` (never from the token or the client) |
| Membership | middleware re-reads membership row (`Active`, `TokenVersion`); `CanAccessAsync` re-reads it again (the streaming boundary) |
| Case | `Case.ClinicId == PortalClinicId` on every read/write |
| Account governance | `CustomerAccountPolicy`: `Closed` denies reads, `Restricted`/`Dormant` are read-only — enforced in tracking, updates, files, notes, orders |
| Branch | case `BranchId` is never used to widen portal visibility; portal scope is clinic-only |
| Parent/child orgs | no implicit inheritance exists; a parent organization sees nothing of child-clinic Cases automatically |

## Child-resource rules

Timeline, status history, milestones, ETA, delay, comments, files, updates and the
real-time stream are all resolved through the same case gate
(`CaseTrackingService.EnsurePortalCaseAsync`); there is no child endpoint that
skips it. File downloads additionally require `CaseAssetLink.PortalVisible`
(Feature 37 explicit sharing) — a copied URL is rechecked on every download.

## Default deny

- Unknown `CaseStatus` ⇒ `Unknown` (never a success state).
- Unknown `CaseEvent.Action` ⇒ excluded from the customer timeline; surfaced to
  staff only in internal diagnostics with `CustomerVisible=false`.
- Non-`Message` note kinds ⇒ never in portal responses.
- Lab-uploaded assets ⇒ hidden from the portal until `assets.share` marks them
  visible (migration backfills pre-existing links as visible to preserve
  Feature 36 behavior).
- Unknown/empty portal scope ⇒ 403.

## Realtime authorization

- Subscribe: full portal case gate before headers are sent.
- Per delivery: `CanAccessAsync` revalidated before every event write.
- Heartbeat (15 s): revalidated; revocation ⇒ `access-revoked` + stream close.
- Membership revocation, portal-scope deletion, account closure and org
  suspension all terminate delivery (verified by
  `Realtime_Stream_Delivers_Committed_Change_And_Reauthorizes_Before_Delivery`).
- Signals contain only `{kind, atUtc, sequence}`; no case data, no
  cross-tenant identifiers; clients refetch the authorized projection.

## Sensitive-data rules

The tracking projection never returns: task titles/notes, assignees, staff
identities, inspection reasons, NCR/investigation details, hold reasons,
equipment/material/supplier data, price snapshots, storage keys, or raw
internal event payloads. Actor identity is reduced to source categories
(“Laboratory”, “Your clinic”); timeline `Detail` is always null.
`PortalFile`/`PortalNote` keep the existing redaction contracts.

## Verified security tests

- `Tracking_Blinds_Other_Clinics_Staff_And_Anonymous_Callers` (404/403/401).
- `Internal_Lab_File_Is_Hidden_Until_Explicitly_Shared_And_Revoked`
  (list + download denial after revoke).
- `Internal_Preview_Shows_Source_Visibility_And_Portal_Timeline_Excludes_Internal_Notes`.
- `Clinic_Cannot_Mutate_Production_Or_Case_State_Through_Tracking`.
- `Realtime_Stream_..._Reauthorizes_Before_Delivery` (revocation mid-stream).
