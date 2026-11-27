# Batch84 — Digital Prescription Architecture

- Structure: header + `CaseLineInput` (tooth/shade/[shadeSystem]/
  material/[implant*]/quantity/notes/[group]/[role]) + attachments
  (case-bound upload) + portal dentist identity.
- Intake validation: FDI tooth format, shade required, lengths,
  quantity 1–32, catalog active. New fields length-gated only.
- Revision: `Revise*` (any change → immutable revision → Submitted);
  re-approval required before production/handoff can proceed.
- Laboratory vs clinician data: `Notes`/`UnitRole`/group are intake
  text; snapshots (`Snapshot*`), pins, handoffs, measurements are
  laboratory records. The two never merge (separate columns/endpoints).
- Clarification: portal notes (dentist) + support tickets (internal);
  no second ticketing system; original submission never rewritten
  (edits go through revision or draft replacement).
