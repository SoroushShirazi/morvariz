# Workflow Event Integrations (10 emissions, 8 policies, 5 areas)

One business event → one notification policy. Creation happens inside the triggering
service method, before its `uow.SaveChangesAsync`, so the row commits atomically with the
business change. Recipients resolve to stable user ids (active same-org members only);
the acting user is never notified; empty ids are skipped. Dedupe keys are
`{event}:{resourceId:N}:{recipientUserId:N}` (recipient-suffixed, so distinct recipients
never collide and re-assignment notifies the new assignee).

| # | Site | Event → recipient | Key resource |
|---|---|---|---|
| 1 | `CaseService.AssignAsync` | `case-assigned` → new assignee | case |
| 2 | `ProductionService.CreateTaskAsync` / `CreateSubtaskAsync` | `task-assigned` → assignee | task |
| 3 | `ProductionService.ReassignTaskAsync` (incl. `BulkReassignAsync` reuse — same policy, no duplication) | `task-assigned` → new assignee | task |
| 4 | `ProductionService.RecordInspectionAsync` (Fail) | `qc-failed` → inspected task's assignee, else case assignee; none → skip | inspection |
| 5 | `ProductionService.CreateReworkAsync` | `rework-created` → rework assignee; unassigned → skip (creation path only — the idempotent early-return notifies nothing; no parallel `task-assigned` row for the same action) | rework task |
| 6 | `DesignRevisionService.CreateAsync` | `review-requested` → case assignee; none → skip (never broadcast) | request |
| 7 | `DesignRevisionService.CloseAsync` | `review-resolved` / `review-rejected` → request creator | request |
| 8 | `SupportDeskService.AssignAsync` | `ticket-assigned` → new owner | ticket |
| 9 | `SupportDeskService.ResolveAsync` / `CloseAsync` | `ticket-resolved` / `ticket-closed` → creator + owner (distinct, non-actor) | ticket |

## Deliberately NOT integrated (with reason)
- **Portal/clinic pushes** ("design ready for clinic", case updates for clinics): recipients
  require a manual `ListByOrgAsync` + portal-scope join (no list-by-clinic store); internal
  notes vs clinic-visible content would need per-field redaction. Deferred, documented.
- **Procurement/inventory/stock alerts**: no recipient relationship exists in the data
  (no assignee/owner on requests, no thresholds); inventing them would be fake urgency.
- **Task status chatter** (started/blocked/completed), **QC pass**, **case status moves**,
  **design pin/unpin**: no legitimate per-user recipient, or the actor is the only party —
  notifying would be noise. Revisit only with a defined recipient policy.
- **Review request → clinic**: clinic users cannot see staff review queues; no link built.
