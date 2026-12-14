# Batch87 — Equipment Impact Analysis (implemented)

`EquipmentImpactAsync(equipmentId, from?, to?)`: operations carrying
an explicit `EquipmentId` in the window, joined to tasks and cases
(case numbers for navigation). Bounded (100, newest-first);
deterministic; tenant-scoped; blind 404 on foreign equipment.

Honesty rules enforced in output notes: only explicit operation
references count (jobs without one are unknown, not unaffected); a
shared time window alone never attributes an issue — the operation
link is the evidence; manually entered maintenance and unknown
operational states are not conflated with recorded operations.
