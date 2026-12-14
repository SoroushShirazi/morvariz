# Batch83 — Portal Visibility Contract (source-traced, no code changes)

Verified boundaries (Portal.tsx, PortalOrderPage, PortalEndpoints):

- Visible: case ref/number/status/priority/due/line teeth, shipments
  (number/status/method/tracking/handed/delivered), files (name/size +
  authorized preview/download + upload), notes (own + replies), stepper
  (submitted/accepted/ready/shipped/delivered from handover/delivery
  timestamps only).
- Explicitly excluded: prices/assignees/workflow internals/staff/internal
  notes (file header comment), internal audit, other customers' data,
  unreleased design files (portal files are case attachments, not
  workspaces), internal production commentary, cross-org identifiers.
- No internal state is mapped 1:1 to portal state: the stepper derives
  from shipment timestamps, never from task/handoff internals.
- Control Tower is NOT exposed to portal principals (gate forces
  clinic-scoped principals to `/portal`; separate route tree).
- Handoffs/inspections/rework internals are not portal-visible (no
  portal endpoint serves them; not claimed).

No portal code was modified in Batch83. Any future portal progress
projection must be a separate read model behind the existing portal
permission ceiling — recorded as a human decision, not built.
