# Feature 39 — DISCOVERY.md (Clinic Collaboration Workspace)

Verified against the actual repository (branch `master`, HEAD `f8566e3`;
Features 36–38 as implemented in this working tree, uncommitted).
No prompt/report was trusted without code evidence.

## 1. Solution / project map (collaboration-relevant)

| Layer | Projects / areas |
| --- | --- |
| Domain | `DentalLab.Domain` — `Cases` (CaseNote, DesignApproval, DesignRevisionRequest, SupportTicket, TaskComment via Production.cs), `Reviews` (CollaborativeReview), `Files` (DigitalAsset), `Notifications` |
| Application | `DentalLab.Application` — `Reviews/ReviewService`, `Cases` (CaseService notes, ProductionService task comments, SupportDeskService, DesignApprovalService, DesignRevisionService), `Notifications/NotificationService`, `Portal/PortalService` + `Portal/CaseTrackingService`, `Files/DigitalAssetService` |
| API | `DentalLab.Api` — `Endpoints/ReviewEndpoints`, `CaseEndpoints` (notes, tasks/comments, revision-requests, approvals, tickets, handoffs), `PortalEndpoints` (notes/files), `PortalTrackingEndpoints` (tracking + SSE stream), `NotificationEndpoints`, `Realtime/CaseTrackingBroker` (SSE) |
| Frontend | `frontend/src/pages` — `ReviewRoom.tsx` (staff), `Portal.tsx` (notes/files), `PortalTracking.tsx`, `PortalUpdates.tsx`, `PortalPrescription.tsx`, `CaseDetail.tsx` (notes/files/tasks), `Desk.tsx` (staff tickets), `Shipments.tsx`; `components/useCaseTrackingStream.ts` (SSE) |
| Infra | Outbox (`OutboxRelay` + `IOutboxWriter`), `CaseTrackingMonitor`, EF stores, `LocalFileStore` |
| Tests | `DentistPortalTests`, `CaseTrackingTests`, `PortalPrescriptionTests`, `CaseTrackingProjectionTests` (unit) |

No second chat/messaging framework, no SignalR/WebSocket hub, no second
notification center, no duplicate comment tables exist.

## 2. Existing collaboration engines (all staff-side unless noted)

### 2.1 Collaborative Review (MP17) — the discussion/annotation engine
- Domain `Domain/Reviews/CollaborativeReview.cs`: `ReviewSession` (pins ONE
  immutable asset version: AssetId+Version+Sha256; CaseId; status
  Open/Closed/Archived), `ReviewParticipant` (membership-bound, roles
  Initiator/Reviewer/Observer, Invited/Joined/Removed), `ReviewItem`
  (category Observation/Question/Concern/Measurement/Finding/Comparison;
  status Open/InDiscussion/Resolved/Dismissed; optional FDI `Tooth`;
  `AnchorJson`; exact record refs MeasurementId/MeshAnalysisId/MeshFindingId/
  ComparisonId; resolution note), `ReviewComment` (threaded via
  ParentCommentId, **editable**: EditedAtUtc), `ReviewAssignment`
  (assignee + note, ended), `ReviewActivity` (append-only event log),
  `ReviewPresenceConnection` (persisted heartbeat presence, online = LastSeen
  window).
- Service `Application/Reviews/ReviewService.cs`: create/list/get session,
  join, invite/remove participant (any **active org membership** — no portal
  exclusion at the membership check), close/reopen, create/get item, comment,
  assign, status change, presence heartbeat/leave. Guards: `design.review`
  for writes, `cases.read` for reads. **No portal scope handling.**
- Endpoints `Api/Endpoints/ReviewEndpoints.cs`: `/api/v1/cases/{id}/review-sessions`
  + `/api/v1/review-sessions/{id}/...` (join, participants, items, comments,
  assign, status, close, reopen, presence). All `perm:cases.read` minimum.
- Frontend `pages/ReviewRoom.tsx`: staff route (`/org/.../reviews/...`),
  lazy-loaded. Viewer capabilities to verify during implementation.
- Notifications already wired: `review-requested/review-resolved/
  review-rejected/review-session-invited/review-item-assigned/
  review-comment-added/review-session-closed`.

### 2.2 Case notes (CaseNote) — the case message feed
- Append-only, no edits/deletes; Kind Message/Decision/Approval; one-level
  threading (`ReplyToNoteId`); optional `AttachmentAssetId` (must reference a
  file already linked to the case).
- Lab: `CaseService.AddNoteAsync` (any kind + attachment). Portal:
  `PortalService.PostMyNoteAsync` (Message only, **no attachment**, replies
  only to Message notes). Feature 37 surfaces Message notes in timeline +
  realtime `comment` signals; internal kinds stay hidden (tested).

### 2.3 Task comments (ProductionService)
- Flat append-only per-task thread with author + optional case-linked asset
  ref. Staff-only (`tasks.read/update`).

### 2.4 Design revision requests (G09-S3)
- `DesignRevisionRequest`: asset-version-anchored review text, lifecycle
  Open→Resolved/Rejected (terminal, rows never edited), optional FDI tooth,
  resolution who/when/why. Staff-only service (`DesignRevisionService`).

### 2.5 Design approvals (G09-S2)
- `DesignApproval`: immutable version-bound decision (Approved/Rejected +
  reason 3–1000) + `CaseDesignPin` (single pinned decision per case, explicit
  pin ≠ decision). Staff-only (`cases.update` to decide). **Clinic cannot
  approve today — verified gap.**

### 2.6 Support tickets / service desk (G37)
- `SupportTicket`: case-bound structured request with lifecycle
  Open→InProgress→WaitingOnClinic→Resolved→Closed→Cancelled, owner, category
  (Request/Complaint/Correction/DeliveryFollowUp), priority, optional
  ShipmentId/DueDate, status notes, RowVersion. Staff-only
  (`support.manage/assign`). No comment thread on the ticket itself;
  discussion happens via CaseNote. **No portal surface today.**

### 2.7 Files / Digital Asset
- `DigitalAsset` + `CaseAssetLink` (+ `PortalVisible`, Feature 37/38):
  SHA-256, version chains, soft delete. Portal upload/list/download enforced
  per case + visibility flag. `CaseNote.AttachmentAssetId` references linked
  files. Mesh analysis/compare (`MeshAnalysis`, `MeshComparison`) feed review
  evidence.

### 2.8 Notifications
- In-app `Notification` rows (recipient = UserId, `DedupeKey` idempotent).
  Types: case/task/quality/review/ticket/tracking families. Portal inbox =
  `tracking-*` only (`PortalUpdates.tsx`); clinic never sees review/ticket
  types today. No email/SMS provider configured (in-app only — verified).

### 2.9 Real-time
- `CaseTrackingBroker` (in-process, per-case SSE) + `GET
  /portal/cases/{id}/tracking/stream` with per-event reauthorization,
  `access-revoked`, heartbeat, `useCaseTrackingStream` client. Hints only
  (`{kind, atUtc, sequence}`); REST snapshot reconciles. No SignalR/WS.

## 3. Portal (clinic) surface today
- Case detail: notes (Message-only compose/reply), files, shipments,
  tracking (Feature 37), prescription history + revision (Feature 38),
  intake clarifications, updates bell (tracking-* only).
- **Missing for Feature 39**: review-session participation, ticket
  visibility/response, design-approval decisions, note attachments from
  portal, annotation UI, collaboration history/activity feed, pending-work
  summary, collaboration realtime kinds.

## 4. Reuse decisions (no duplicate systems)
| Need | Reuse | Bounded extension |
| --- | --- | --- |
| Discussions | `ReviewSession` + items/comments/activity | Portal participation/projection layer (service-level auth via portal scope + active participation) |
| Case-level messages | `CaseNote` Message threads | Portal attachment ref on notes (asset must be own-case linked) |
| File exchange | `DigitalAsset` + `CaseAssetLink.PortalVisible` | Share-into-session = case link (no new storage); keep version pins |
| Revision requests | `SupportTicket` lifecycle + `WaitingOnClinic` shuttle | Portal list/respond on own-clinic tickets; link to Feature 38 revision where applicable |
| Annotations | `ReviewItem.AnchorJson` + geometry validation | Portal read/create on shared sessions; image-space anchors only if validated (verify viewer) |
| Approval | `DesignApproval` rows + pin | Authorized clinic decision path on own case (reason required) |
| Notifications | `NotificationService` + DedupeKey | New `collab-*` types for portal recipients |
| History | `ReviewActivity` + `CaseEvent` + notification rows | Visibility-filtered projection (no new audit) |
| Context | Tracking views + session summaries + pending queries | Read-only aggregator (no duplicated status) |
| Real-time | `CaseTrackingBroker` SSE | New hint kinds, same revalidation pattern |

## 5. Risks / open verifications (resolve during implementation)
1. `ReviewRoom` viewer: which asset types support anchors (3D mesh vs image vs
   PDF)? Portal annotation scope follows the answer; unsupported types are
   documented, not faked.
2. `JoinSessionAsync` rule (open vs invited-only) — portal join must require
   invitation/active participation.
3. `SupportDeskService` transitions: exact clinic-response mapping
   (WaitingOnClinic↔InProgress) and who may set owner/close.
4. `DesignApprovalService` decision rules (approver eligibility, pin rules).
5. Anchor validation details (coordinate spaces accepted).
6. Presence heartbeat cost on portal (reuse window, no new transport).

## 6. Non-goals (explicitly excluded)
No second portal/identity, no new file storage, no new notification center,
no SignalR/new transport, no Feature 40 branding, no Feature 41 analytics,
no QMS/CAPA/production state changes from collaboration.
