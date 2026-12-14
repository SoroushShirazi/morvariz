# Cross-Module Finance Integration

## Case 360° (existing, reused — verified present)
- `CaseDetail` FinanceSection + InvoiceCard: invoice list per case, create/issue/cancel/
  record-payment with snapshot validation, full lines/payments/balances. No changes needed;
  the workbench links back here (`/cases/{id}`) for every finance-touched record.
- No finance details leak to clinic users: case finance UI is permission-gated server-side;
  the workbench shows no finance rows at all.

## Workbench (deliberately unchanged)
No finance buckets were added. Rationale: an unpaid invoice is not an actionable work item
for a specific user (no assignee, no per-user action exists beyond org-level issue/collect
on the case page). Adding "overdue invoices" as tasks would invent urgency and ownership
the domain does not define. Finance navigation from the workbench = case links, which
already exist on every finance-touched record.

## Notifications (no new events)
No invoice/payment events were added to Batch68's closed policy set (assignment-centric).
Payment/issue actions notify nobody new; collection reminders were explicitly refused as
undeclared automation. If a finance event policy is ever defined, it plugs into the same
`NotificationService.CreateAsync` contract — no redesign needed.
