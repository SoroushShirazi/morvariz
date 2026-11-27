# Feature 39 — WORKFLOW.md (Clinic Collaboration Workspace)

## Discussion (ReviewSession)

1. Laboratory creates a session pinned to an exact asset version and invites
   the clinic participant (staff endpoint), **or** the clinic creates one on a
   shared/own asset (portal endpoint). Because the clinic cannot enumerate
   laboratory staff (membership ids are masked in every portal projection), a
   clinic-created session auto-invites the laboratory design team (active,
   non-portal members holding `design.review`, owners included via implicit
   rights; bounded by the participant cap). Staff-created flows are untouched.
2. Invited clinic user opens the case → sees the session → **Join**.
3. Participants post items (category + title + optional anchor/evidence) and
   threaded comments. Commenting moves an `Open` item to `InDiscussion`.
4. Items resolve with a mandatory note (`Resolved`/`Dismissed`), or reopen to
   `Open`. A session itself closes only via staff (`design.review`).
5. Closing a discussion never changes Case/production/quality state.

## Comments

Append-only. One-level threading (`ParentCommentId` validated to the same
item). No edits, no deletes — corrections are new comments. Commenting a
resolved item is rejected (409) until reopened.

## File exchange

No new storage. Either share an existing portal-visible case file (server
`portal-visibility` flag) or upload through the existing portal pipeline
(which links to the case). Sessions pin an exact version; a newer asset
version never rewrites existing pins, annotations or approvals. Removing a
discussion link never deletes the source asset. Note attachments reference
case-linked, visible-or-own assets only.

## Revision requests (SupportTicket)

`Open → InProgress → WaitingOnClinic → InProgress → Resolved → Closed`
(`Cancelled` terminal; assignment any non-terminal state).
Clinic: create (`Correction`/`Request`/…) → lab assigns/starts/waits with a
question → clinic responds (appended as a `CaseNote` Message, ticket resumes
to `InProgress`) → lab resolves/closes. A response never auto-resolves; a
resolved ticket is never modified by collaboration actions. Linkage to a real
Feature 38 prescription revision is by reference when the correction needs
one — the ticket never rewrites submitted prescription history itself.

## Annotations (2D image)

Tap image → normalized (x, y) 0–1 + body → persisted bound to the exact
asset version → `Open → Resolved` (note required) → `Reopen` (optional note).
Markers are positioned by percentage, so they survive resize/zoom/reload.
3D mesh anchors stay on `ReviewItem.AnchorJson` (staff viewer); the portal
does not claim 3D annotation support.

## Approval (DesignApproval)

Clinic records `Approved`/`Rejected` + reason on a shared/own asset: one
immutable row per decision, bound to the exact asset version. A newer version
needs a new decision — approval never carries forward. Pin moves
(`CaseDesignPin`) stay laboratory-only. Approvals never release holds,
complete production, or change case state.

## Notifications

`ticket-waiting` fans out to the ticket clinic's active portal users;
`ticket-responded` notifies the ticket owner; review/annotation events notify
joined participants except the actor. All idempotent per dedupe key (same-UoW
with the source change). The portal inbox shows Tracking ∪ Collaboration
types with per-row visibility rechecks.

## Access revocation

Removing a portal scope / deactivating a membership / restricting the account
takes effect on the next request **and** on the open SSE stream (heartbeat
rechecks `CanAccessAsync` → `access-revoked`, client stops). Stale data is
never delivered after revocation.

## Reconnect recovery

SSE carries opaque hints only. On reconnect the client refetches the
authorized REST snapshots (sessions, tickets, approvals, history, files) and
deduplicates by stable ids — the database is the source of truth, never the
socket buffer.
