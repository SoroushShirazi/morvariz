# Phase 36 — Limitations

Phase 36 is **not complete**. This slice delivers the account/relationship
foundation only.

## Account model

- `CustomerAccount` is a one-to-one profile over `Clinic`; there is no separate
  prospect/individual-dentist master. `ClinicGroup` is a label, not a hierarchy.
- No account merge, split, alias redirect or hierarchy transfer.
- No automatic owner reassignment when a member leaves; no unassign endpoint.
- No branch-specific account profile or account-level contacts beyond existing
  clinic contacts.
- No account-level export/anonymisation/closure deletion workflow.
- Account lifecycle is not used to suspend portal access. `Clinic.IsActive`,
  membership status and portal scope remain the portal authority.
- Clinic deactivation and account status are not automatically synchronized;
  activation is blocked while the clinic is inactive, and the UI shows both
  states separately.

## Portal

- Existing portal is reused as-is.
- No account context switch, clinic switch, portal account administration,
  customer-visible action center, portal service requests or portal
  conversations were added.
- Customer-visible production/delivery projection is existing case/shipment
  data; no new projection was added.
- No new responsive/RTL portal screenshots are claimed.

## Communication

- No provider-backed email/SMS delivery confirmation.
- No general conversation/message aggregate, templates, delivery states,
  inbound replies or retry pipeline.
- The development file inbox is not delivery proof.
- No AI-generated messaging.

## Service requests

- Existing `SupportTicket` is case-bound and internal; no account-level request,
  portal submission, customer reply, QMS referral or SLA policy was added.
- Closing a support ticket does not close an NCR and will not be presented as
  doing so.

## Commercial

- Agreements/pricing/invoices remain authoritative and unchanged.
- No quote engine, account balance panel, renewal automation or new commercial
  document sharing was added. No prices or margins are fabricated.

## Documents

- No new document sharing/visibility/revocation UI or account-level document
  classification was added.
- Existing asset infrastructure remains authoritative.

## Feedback/analytics

- Case feedback exists; no survey versioning, account feedback, CSAT/NPS
  computation or sample-size reporting was added.
- No account health score, pipeline or fabricated revenue/metrics.

## Platform

- No new event/outbox types for account lifecycle; audit and account events are
  persisted but no external publication exists.
- No load/capacity test.
- Full frontend typecheck/build currently fails on unrelated uncommitted
  `Landing.tsx` work; Phase 36 files are type-clean and Vite builds.
- Normal API output is locked by stale PID 14672; verification used a clean copy.
