# Work-Item Domain Inventory (source-verified)

All queries below exist or are additive single-query extensions. Recipient is always
the server-side `ctx` (UserId/MembershipId); statuses are stored enums, never inferred.

| # | Record | Owner field | Statuses (stored) | Existing query (pinned) | Perm | Action (existing endpoint) |
|---|---|---|---|---|---|---|
| 1 | ProductionTask (Standard) | AssignedMembershipId | Open/InProgress/Blocked/Completed/Cancelled | SearchTasks(assignedTo=me, status=⟨one⟩) | tasks.read | Start: `POST /tasks/{id}/start` (tasks.update; assignee or tasks.assign) |
| 2 | ProductionTask (Rework) | AssignedMembershipId (+SourceInspectionId) | same | SearchTasks(assignedTo=me, kind=Rework, status=⟨one⟩) | tasks.read | Start (same) |
| 3 | Production subtask | AssignedMembershipId (+ParentTaskId) | same | same as 1 (ParentTaskId shown) | tasks.read | Start (same) |
| 4 | SupportTicket | OwnerMembershipId (+CreatedBy) | Open/InProgress/WaitingOnClinic/Resolved/Closed/Cancelled | Tickets search(owner=me, status=⟨one⟩) | support.manage | Start: `POST /tickets/{id}/start` |
| 5 | Case | AssignedMembershipId | Draft/Submitted/Accepted/Rejected/Cancelled/Completed | Cases search(assignedTo=me, status=⟨one⟩) | cases.read | Open Case 360° (read-only link) |
| 6 | DesignRevisionRequest | case.AssignedMembershipId (no request-level assignee) | Open/Resolved/Rejected | **NEW** `ListOpenForCaseAssigneeAsync` (join, capped) | cases.read | Open review (link; resolve/reject live on case page) |
| 7 | QualityInspection | InspectorMembershipId (verdict author) | Pass/Fail (append-only) | ListForCase (per-case only) | quality.inspect | No per-user action item — fail verdicts surface as rework tasks (#2). Deliberate exclusion, documented. |
| 8 | Notification | RecipientUserId | read/unread (ReadAtUtc?) | Batch68 list/unread-count | notifications.read | Mark read; deep link to record |

## Classification rules (presentation only, never persisted)
- **RequiresAction**: task-open assigned to me (startable) · ticket-open owned by me (startable) ·
  review-open on my case · rework-open assigned to me. Each maps to an existing mutating endpoint.
- **Assigned**: any non-terminal record above owned by me.
- **InProgress**: status == InProgress and owned by me.
- **Waiting**: task Blocked owned by me · ticket WaitingOnClinic owned by me (explicit foreign-actor states only).
- **Recently**: recent notifications with case links (Batch68, recipient-scoped) — no fake updatedAt.
- **Completed**: excluded from workbench (history pages own the past); terminal states never queried.

## Exclusions (audited, not overlooked)
- Inspections (no owner; append-only) · portal orders (clinic scope, no staff path) ·
  procurement (no recipient relation) · asset review (no workflow state) · team capacity/
  productivity/SLA/throughput (no such data anywhere — refused as fake metrics).
