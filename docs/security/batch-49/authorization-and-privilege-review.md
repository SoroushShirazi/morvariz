# Authorization and Privilege Review

Classification: VERIFIED | POTENTIAL (1, decision-gated)

Method: endpoint-permission table (§2) × service `ctx.Has()` + ownership checks × negative tests (wire, not hidden UI).

- VERIFIED — Resource ownership checked server-side everywhere: `row.OrgId != ctx.OrgId → NotFound` (blind 404, no oracle); portal adds `ClinicId` equality; `Trusted tenant never overridden by payload` (route anchor + server-side scope; e.g. `PortalService` derives clinic from scope).
- VERIFIED — No IDOR: `SecurityAssuranceTests.CrossOrg_File_Download_Is_Blind_404` (org B → 404 on org A file/meta), `EnterpriseTenantIsolationTests` (case/task cross-org 404), portal cross-clinic 404 suites, `DentistPortalTests` (storage-key/uploader-identity non-leakage).
- VERIFIED — No horizontal escalation: role/perm changes require `roles.manage` + non-escalation (`RoleService:49-64`); ceiling blocks portal grantees; ownership transfer owner-only + same-org + RowVersion race.
- VERIFIED — No vertical escalation: owner bypass is per-org only (`IsOwner` in own tenant; portal session in another tenant gets clinic powers only); `platform.admin` reserved but zero-enforcement (no capability to abuse).
- VERIFIED — No mass assignment: DTO+`ValidationFilter` per mutation; entities never bound from requests; `PortalOrder` lines bounded (1–64, qty 1–32); bulk-tasks enforces per-record perms with partial-failure-as-data.
- VERIFIED — State transitions authorized + guarded (accept/reject `orders.approve`; inspection `quality.inspect` + fail-needs-reason; rework idempotent; no self-approval on leave; suspended org writes 403).
- VERIFIED — Revocation complete: `TokenVersion++` on suspend/remove/roles/branch; middleware 401; refresh-reuse family revoke.
- POTENTIAL (P3, DECISION REQUIRED, no change made): `POST /portal/cases/{caseId}/notes` authorizes with `perm:portal.read` (write-under-read). Rationale for current shape: clinic thread needs dentist replies without a separate grant. Changing it (new `portal.notes.create`) alters product behavior + all portal clients → requires Product decision. Risk accepted-small: scope-confined to own clinic case, blind-404 otherwise, audited.
