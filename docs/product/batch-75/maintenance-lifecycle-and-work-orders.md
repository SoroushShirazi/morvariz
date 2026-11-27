# Batch75 — Maintenance Lifecycle & Work Orders (T3 detail)

Covered in maintenance-command-center.md (queue/schedule) plus, per order row:
- Creator/closer attribution (`CreatedBy/ClosedByMembershipId`, roster-resolved,
  ID-slice fallback when users.read is absent — server still gates).
- Close-note + notes shown together; Fail/Done/Cancelled pills via StatusText.
- Rework creation path untouched (production-owned `sourceInspectionId` link).
- `markDone`/`cancel` dialogs keep the mandatory-note rule with
  `reasonTooShort` messaging; 409s surface through ErrorBox; list + queue +
  overdue refresh after every mutation (`onChanged` chain extended to queue).
- Retire/out-of-service/return flows unchanged; retired stays terminal in UI
  (action buttons hidden, same as before).
- History is append-only: closes set CloseNote/ClosedBy/ClosedAt, never edit;
  audit rows (`maintenance.scheduled/completed/cancelled`) unchanged.
