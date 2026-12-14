# Batch83 — Notification & Workbench Integration

No new notification events, no second center (Batch82 rationale stands).

- Workbench: +2 buckets backed by real bounded queries (this batch);
  overview counts extended (nullable, backward compatible — old mocks
  without the fields render the team section as before).
- Recipients stay server-side ctx (`me`/unassigned/team-by-perm);
  team buckets require `tasks.read` and show only org rows.
- Dedupe/retry/Outbox untouched. Noisy-viewer-action rule preserved:
  overview reads and bucket paging notify nothing.

Genuinely meaningful future events (handoff created, rework completed,
shipment update) remain human/business decisions with explicit recipient
rules — not built.
