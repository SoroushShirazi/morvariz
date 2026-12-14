# Role and Team Views

## Role-appropriate workbench (no new roles, no invented segments)
Sections render iff the caller's permissions support them (server returns null otherwise):
- Technician (tasks.read): My tasks + Rework + Cases (if cases.read) + Notifications.
- Support operator (support.manage): My tickets + Notifications.
- Reviewer (cases.read): Cases + Reviews.
- Clinic/portal user (portal.* only): no sections — honest empty state (`workbenchEmpty`),
  no staff internals, no links. Portal itself is untouched.
- Owner/admin: everything their grants + ownership cover.

## Team queue (assign-perm gated, counts only from real records)
- Unassigned open tasks (`tasks.assign` gate) and unassigned open tickets (`support.assign` gate):
  counts on overview + paged bucket views with the same rows/actions as personal buckets.
- No per-technician breakdown (would need unbounded fan-out), no capacity/productivity/SLA/
  throughput metrics (no such data exists — refused as fake analytics).
- Roster-gated identity follows the existing convention wherever names appear.
