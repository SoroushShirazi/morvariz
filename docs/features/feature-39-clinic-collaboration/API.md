# Feature 39 — API.md (portal collaboration contracts)

Base: `/api/v1/portal`. Auth: bearer + `perm:portal.read`
(`perm:portal.orders.create` for ticket creation). Errors follow the existing
`problem+json` contract (`ProblemFactory`); unknown/foreign/other-clinic ids
are blind 404s.

## Discussions (`ReviewService` portal surface)

| Method | Route | Body → Result |
| --- | --- | --- |
| GET | `/cases/{caseId}/collaboration/sessions` | `PortalReviewSessionSummary[]` (participation + asset-visibility filtered, last-activity desc) |
| POST | `/cases/{caseId}/collaboration/sessions` | `{assetId, title 3–200, scope ≤2000, invitedMembershipIds} → 201 summary` |
| GET | `/collaboration/sessions/{sessionId}` | `PortalReviewSessionDetails` (participants mine-masked, items, activity ≤100, `newerVersion` ref) |
| POST | `/collaboration/sessions/{sessionId}/join` | join (invited→joined + activity) |
| POST | `/collaboration/sessions/{sessionId}/items` | `{category, title 3–300, body ≤4000, tooth ≤10, anchor?, evidence?, assignee?} → 201 details` |
| GET | `/collaboration/sessions/{sessionId}/items/{itemId}` | `PortalReviewItemDetails` (comments ≤500, assignments, evidence) |
| POST | `.../items/{itemId}/comments` | `{body 1–4000, parentCommentId?} → 201 view` (moves Open→InDiscussion) |
| POST | `.../items/{itemId}/status` | `{status, note?} → details` (resolve/dismiss need 3–1000 note; conflict rules enforced) |
| POST | `.../items/{itemId}/assign` | `{assigneeMembershipId?, note?} → view` (participant-only) |
| POST | `.../presence/heartbeat`, `.../presence/leave` | `{connectionId} → presence` (45 s online window) |

Staff annotations read: `GET /api/v1/review-sessions/{id}/annotations?assetId=`
(`perm:cases.read`).

## Revision requests (`SupportDeskService` portal surface)

| Method | Route |
| --- | --- |
| GET | `/cases/{caseId}/collaboration/tickets?status=&page=&pageSize=` → `{items, total}` |
| POST | `/cases/{caseId}/collaboration/tickets` (`portal.orders.create`) `{category, priority, title 1–200, description ≤2000, shipmentId?, dueDate?} → 201` |
| GET | `/collaboration/tickets/{ticketId}` |
| POST | `/collaboration/tickets/{ticketId}/respond` `{body 1–2000}` → ticket resumes to `InProgress` + `CaseNote` Message (409 unless `WaitingOnClinic`) |

## Approvals (`DesignApprovalService` portal surface)

| Method | Route |
| --- | --- |
| GET | `/cases/{caseId}/collaboration/approvals` → `{items, pinnedApprovalId}` (own + visible only) |
| POST | `/cases/{caseId}/collaboration/approvals` `{assetId, decision: Approved\|Rejected, reason 3–1000} → 201` (immutable, version-bound) |

## Annotations (`CollaborationAnnotationService`, portal + staff gates)

| Method | Route |
| --- | --- |
| GET | `/collaboration/sessions/{sessionId}/annotations?assetId=` → `PortalAnnotationView[]` |
| POST | `/collaboration/sessions/{sessionId}/annotations` `{assetId, x 0–1, y 0–1, body 1–2000} → 201` |
| POST | `/collaboration/annotations/{id}/resolve` `{note?}` (note required by service rule) |
| POST | `/collaboration/annotations/{id}/reopen` `{note?}` |

Staff uses the same service through `GET /api/v1/review-sessions/{id}/annotations`
with the staff gate; portal and staff share visibility inheritance (active
participation) plus the portal asset-visibility gate.

## Context / history / files (`PortalCollaborationService`, read-only)

| Method | Route |
| --- | --- |
| GET | `/cases/{caseId}/collaboration/participants` → mine-masked list |
| GET | `/cases/{caseId}/collaboration/history?take=` (1–100, default 25) → review activity + ticket/design case events, newest-first |
| GET | `/cases/{caseId}/collaboration/files` → portal-visible case files + session pins |

## Notes with attachments (`PortalService`, extended)

`POST /portal/cases/{caseId}/notes` accepts optional `assetId`: must reference
a case-linked, portal-visible-or-own-upload asset (blind 404 otherwise).
`GET` projections include `attachmentAssetId`.

## Notifications (existing `NotificationService`, extended)

New types: `ticket-waiting` (emitted: lab→clinic handoff fan-out),
`ticket-responded` (emitted: clinic response → ticket owner),
`review-annotation-added` / `review-annotation-resolved` (emitted: joined
participants except actor). Reserved and inbox-accepted but not emitted as
per-user rows: `collab-file-shared` (file shares surface through the shared
files list plus the existing attachment/comment realtime hints) and
`collab-approval-decided` (decisions surface through collaboration history
plus the `approval` realtime hint). No notification row is ever fabricated:
only emitted rows exist.
Portal inbox (`GET /portal/updates`) = Tracking ∪ Collaboration with per-row
visibility filtering; `POST /portal/updates/{id}/read` unchanged.

## Real-time

`GET /portal/cases/{caseId}/tracking/stream` (SSE, `perm:portal.read`).
Events are always `event: tracking` with `{kind, atUtc, sequence}` hints;
collaboration kinds (`review`, `ticket`, `approval`, `annotation`) reuse this
channel with targeted per-membership delivery. Client reconciles via REST.
