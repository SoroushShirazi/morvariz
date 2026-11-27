# Batch84 — Product Genealogy & Traceability (extends Batch82 loop)

order → intake lines (tooth/shade-system/implant/group/role) → revisions
(pinned by handoff `SourceRevisionNumber`) → asset versions → measurement
tooth context → handoff (exact asset version) → operations (equipment,
operator, movement refs) → material lots (+declared expiry) → inspections
(+observations/evidence) → fail → rework → revised asset → new handoff →
reinspection → shipment → delivery. Every arrow is a persisted row with
org/case scoping; unknown stays unknown; silent replacement is
structurally impossible (immutable revisions, version pins, append-only
events/observations).
