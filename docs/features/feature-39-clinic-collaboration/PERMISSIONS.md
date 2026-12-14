# Feature 39 — PERMISSIONS.md (Clinic Collaboration Workspace)

All authorization is server-side, per request. The frontend never grants
access; it only hides actions the server would reject.

## Actor model (existing identity, no new roles)

| Actor | Membership | Portal scope |
| --- | --- | --- |
| Laboratory staff | Active org membership with lab permissions (`cases.read`, `design.review`, `support.manage`, `cases.update`, …) | none (`PortalClinicId == null`) |
| Clinic user | Active org membership + `DentistPortalScope` row binding it to exactly one clinic | `PortalClinicId == clinic`, `portal.read` (+ `portal.orders.create` for ticket creation) |

Staff users have **no** portal scope, so every portal endpoint rejects them
with 403. Clinic users have only `portal.*` permissions, so every staff
endpoint rejects them with 403. Verified by test
`Portal_Session_Is_Participation_Gated` and `Portal_Staff_Only_Actions`.

## Permission matrix (portal surface)

| Action | Required | Case scope | Extra rule |
| --- | --- | --- | --- |
| List/get session | `portal.read` | own clinic, blind 404 otherwise | active participation (invited counts as participant, removed does not); pinned asset must be portal-visible |
| Join session | `portal.read` + writable account | same | invitation required (blind 404 without it); read-only accounts get 403 |
| Create session | `portal.read` + writable account | same | asset must be case-linked and (portal-visible OR own upload) |
| Create item / comment / reply | `portal.read` + writable account | same | joined + session Open; comments blocked on resolved/dismissed items |
| Resolve / dismiss / reopen item | `portal.read` + writable account | same | resolution note 3–1000 chars; terminal transitions validated |
| Assign item | `portal.read` + writable account | same | assignee must be a session participant |
| Presence heartbeat / leave | `portal.read` (read accounts allowed) | same | ephemeral only; no business state |
| List/get/respond ticket | `portal.read` (+ writable account for respond) | own-clinic ticket, blind 404 | respond only from `WaitingOnClinic`; never auto-resolves |
| Create ticket | `portal.orders.create` + writable account | own case | category/priority validated |
| Decide approval | `portal.read` + writable account | own case | asset case-linked + (portal-visible OR own upload); reason 3–1000; immutable row, version-bound; **pin moves stay staff-only** (`cases.update`) |
| Create/resolve/reopen annotation | `portal.read` (+ writable for mutations) | same | joined + session Open; normalized X/Y 0–1; asset case-linked + visible-or-own; version pinned at creation |
| Attach file to note | `portal.read` + writable account | own case | asset must be case-linked and (portal-visible OR own upload) |
| Collaboration participants/history/files | `portal.read` | own case | per-row participation/ownership recheck; history hides membership ids |
| Portal updates inbox (tracking + collaboration types) | `portal.read` | own clinic | per-row visibility recheck (`CanAccessSessionAsync` / `CanAccessTicketAsync`) |
| SSE tracking stream | `portal.read` | own case (`CanAccessAsync`) | per-event reauthorization; `access-revoked` on scope loss; targeted delivery to joined memberships |

## Staff-only (unchanged, never exposed to portal)

Close/reopen session, invite/remove participant, ticket assign/start/wait/
resume/resolve/close/cancel, approval pin move, asset portal-visibility flag.

## Tenant isolation

Every query is scoped by `OrgId`; cross-org and cross-clinic ids return blind
404 (never 403, to avoid id probing). Verified for sessions, items, tickets,
approvals, annotations, files, history, notifications and the SSE stream.
