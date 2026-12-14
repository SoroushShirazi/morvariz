# Batch84 — Clinic Digital Intake (portal + staff)

- Portal order: line fields extended with shade-system, implant-system,
  implant-component-ref (free text, length-gated server-side); prefill
  round-trips them; review step shows them; dentist identity unchanged
  (clinic-scoped membership, `portal.orders.create`).
- Completeness: existing portal validation (tooth FDi format via staff
  re-validation server-side, shade required) + new length gates. No
  clinical completeness rules invented (technically-complete ≠ adequate).
- Statuses: Draft → Submitted → Accepted/Rejected (existing); clarification
  via portal notes (dentist-visible) and internal tickets (staff-only).
  Nothing silent: edits create revisions or new drafts.
- Staff intake (`/orgs/{id}/cases`, draft edit, add-line) accepts the same
  fields plus prosthesis grouping/roles (laboratory assembly concern).
