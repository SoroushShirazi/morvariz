# Batch83 — Responsibility & Assignment Map

Ownership is shown per subsystem, never merged:

- Case owner: `AssignedMembershipId` (CaseDetail summary, roster name).
- Task assignee: per task row (ProductionSection + overview actions).
- Inspection: `InspectorMembershipId` on the record (QC section).
- Rework: standard task assignee (rework is a task).
- Reviewer: revision request `CreatedByMembershipId`; approval rows
  carry author + decision.
- Ticket owner: `OwnerMembershipId` (desk section).
- Handoff creator: `CreatedByMembershipId` (handoff row shows time;
  name via roster where the panel chooses to resolve it).

No new assignment operations, no bulk reassign, no rotation, no
workload limits. Unassigned work renders as "Unassigned" (existing
convention) with the assign affordance where the owning section already
provides it. Timestamps shown are stored values
(`CreatedAtUtc`/`Assigned...`); assignment history is not persisted by
the domain and is therefore not displayed (stated, not faked).
