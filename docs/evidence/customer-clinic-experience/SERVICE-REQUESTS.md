# Phase 36 — Service requests

## Existing service desk (audited, reused foundation)

`SupportTicket` is a real case-bound service record:

- Required `CaseId`; clinic is denormalized from the case.
- Categories: `Request`, `Complaint`, `Correction`, `DeliveryFollowUp`.
- Priority reuses `Normal`/`Rush`.
- Status: `Open`, `InProgress`, `WaitingOnClinic`, `Resolved`, `Closed`,
  `Cancelled`.
- Owner membership, optional shipment link for delivery follow-ups, optional
  manual due date, first-response and resolved timestamps, status note, row
  version.
- `SupportDeskService` enforces transition rules, active-member assignment,
  tenant-org scope, `support.manage`/`support.assign`, audit and notifications.
- Overdue is a rule flag against a manual due date; there is no SLA policy and
  no invented universal response target.
- UI: Service desk (`/org/{orgId}/desk`) for internal users.
- `ClinicRelationshipService` reads open tickets for authorized internal users.

## Phase 36 this slice

- Audited and reused; no duplicate ticket aggregate.
- No account-level service request was added.
- No portal service-request submission was added.
- No QMS referral/link was added. A ticket with category `Complaint` remains a
  service record; it is **not** a Phase 35 NCR and closing it does not resolve a
  quality issue.

## Required distinction

General service requests include portal access, account correction, order/status
inquiry, document access, delivery inquiry, contact update, commercial inquiry
and general information. Product defect/nonconformance/safety concerns must
create or link an authoritative Phase 35 NCR through its real workflow, while
the service request retains its own reference and remains separate.

## Future slice

1. Allow an account/service request without a case when the request is
   account-level, while preserving case-bound tickets.
2. Add typed source references (account, clinic, case, shipment, document) and
   validation.
3. Expose customer-visible requests through the portal with internal notes
   excluded.
4. Add QMS referral using the real NCR service and retain the service-request
   reference; never close an NCR by closing a ticket.
5. Add customer reply/reopen, assignment history, and only then a configured
   service-target model when an approved policy exists.

## Not claimed

No account-level request, portal request, conversation, SLA or QMS referral is
operational in this slice.
