# Feature 39 — DOMAIN-MODEL.md (Clinic Collaboration Workspace)

No new aggregate roots for discussions, comments, files, approvals, or
notifications. One bounded addition: 2D image annotations (the existing anchor
system is 3D-mesh-specific and cannot represent image locations).

## Ownership map (all reuse)

| Concept | Owner (existing) | F39 portal rule |
| --- | --- | --- |
| Discussion space | `ReviewSession` (+participants/roles) | Clinic sees sessions on own case **iff active participant**; join requires invitation (blind 404 otherwise); create allowed with own-case + portal-visible asset pin; close/reopen stays staff (`design.review`) |
| Threaded comments | `ReviewComment` (append-only; `EditedAtUtc` never written → **immutable policy**) + `CaseNote` Message threads | Same lifecycle for clinic; author display reduced to mine-vs-laboratory |
| Items / annotations 3D | `ReviewItem` (+`AnchorJson` validated vs mesh geometry/SHA) | Portal create/resolve/reopen on shared sessions; anchors immutable once set |
| Image annotations | **NEW** `CollaborationAnnotation` (M116): SessionId required, AssetId+Version, normalized X/Y 0..1, body ≤2000, Open/Resolved, RowVersion | Visibility inherited from session participation; asset must be case-linked |
| File exchange | `DigitalAsset` + `CaseAssetLink.PortalVisible`; `CaseNote.AttachmentAssetId` | Portal may attach **own-case-linked** assets it can see (visible OR own upload); share = link (no copy); version pins preserved |
| Revision requests | `SupportTicket` lifecycle (Open→InProgress→WaitingOnClinic→Resolved→Closed→Cancelled) | Clinic: list/respond own-clinic tickets; create Correction/Request; response = `CaseNote` Message + Resume→InProgress (one use case, one transaction) |
| Approval | `DesignApproval` (immutable, version-bound, reason 3–1000) + `CaseDesignPin` (staff-only moves) | Clinic may record own-case decisions on portal-visible assets (author = clinic membership); never auto-pins; never changes workflow state |
| Notifications | `Notification` + `DedupeKey` (+1 new type `ticket-waiting`) | Portal inbox = Tracking ∪ Collaboration sets, per-row visibility rechecked |
| History | `ReviewActivity` + `CaseEvent` (incl. `case.ticket-*`) | Participation/case-scoped projection; no new audit |
| Context | Tracking views + session/ticket/approval reads | Read-only aggregator; statuses never duplicated |
| Real-time | `CaseTrackingBroker` + targeted delivery (additive) | Kinds `review`/`ticket`/`approval`; hints only; REST reconciles |

## Key invariants

1. Participation is visibility: no session/activity/comment/ticket/approval
   payload reaches a clinic user unless (a) active session participant, or
   (b) own-clinic case resource explicitly shared (PortalVisible / WaitingOnClinic).
2. Join is invitation-only (existing `RequireParticipantAsync` → blind 404).
3. Comments/notes/decisions are append-only; corrections are new rows.
4. Resolved/dismissed items need notes; reopening is explicit; terminal
   tickets (Closed/Cancelled) and terminal cases refuse collaboration writes.
5. Assignments target session participants only (existing rule, both sides).
6. Approval binds exact asset version; new version ⇒ new decision (no
   carry-forward); requester≠approver is attribution-based (author recorded),
   pin moves stay staff-only.
7. Clinic response to WaitingOnClinic never auto-resolves; staff resolve.
8. No collaboration write mutates Case status, production, quality, inventory,
   shipment, or prescription revisions (Feature 38 owns those).

## Notification types

Existing reused for both inboxes where visible: `review-session-invited`,
`review-item-assigned`, `review-comment-added`, `review-resolved`,
`review-rejected`, `review-session-closed`, `ticket-assigned`,
`ticket-resolved`, `ticket-closed`. New: `ticket-waiting` (lab→clinic fan-out
to the ticket clinic's active portal users). Portal inbox =
Tracking ∪ {above review/ticket types} with per-row participation/own-case
verification; revoked participants see nothing new.
