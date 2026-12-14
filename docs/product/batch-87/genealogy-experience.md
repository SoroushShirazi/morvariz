# Batch87 — Genealogy Experience (implemented)

Quality Center (`/org/:orgId/quality-center`, nav + SVG icon,
EN/FA/AR/DE, RTL-safe): six tabs — Genealogy (case-id lookup →
sections for units, handoffs, operations, movements, inspections
with observations + NCRs, shipments, plus dashed missing-link
markers), Nonconformances (open list, create, detail with guarded
transition buttons, rework link, investigation panel), Templates
(list, create, revision editor, lifecycle buttons), Holds, Metrics
(cards with basis/window/exclusions), Impact (lot + equipment
lookups with proven-links-only notes).

Every node shows type, state, date, and actor where recorded; every
relationship shows its source record; missing links are styled as
missing (dashed, faint) — never filled with suggestions. Bounded
queries throughout; no unbounded graph traversal exists.
