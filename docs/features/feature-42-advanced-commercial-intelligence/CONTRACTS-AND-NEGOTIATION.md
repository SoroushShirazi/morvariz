# Feature 42 — Contracts & Negotiated Pricing

## Contract lifecycle

- **Create** (`pricing.manage`): clinic + number (unique per org) + title + currency + window → Draft, version 1, version snapshot appended.
- **Lines** (`pricing.manage`): per-item unit price and/or discount % — only editable while Draft; active changes require an amendment.
- **Transitions** (enforced by `CommercialRules.IsValidContractTransition`): Draft→Active/Archived, Active→Suspended/Terminated/Expired, Suspended→Active/Terminated, Terminated/Expired→Archived.
- **Amend** (`pricing.manage`): bumps the version and appends an immutable snapshot with the change reason; historical versions never change.
- **Termination** keeps the row (retire-never-delete); historical invoices are unaffected (A1 snapshots).

Evaluation uses only `Active` contracts whose window covers the effective date. More than one covering active contract for a clinic/date → deterministic 409 conflict, never an arbitrary choice (verified by `CommercialTests.Contract_Overlap_ReturnsConflict`).

## Negotiated pricing lifecycle

1. **Propose** (`pricing.manage`): clinic + item + unit price + currency + window + reason → `Proposed`.
2. **Submit**: deviation vs the current effective price is measured against `negotiated-deviation-percent` policies. Below threshold → `Approved` immediately (audited as auto-approved). Above → `PendingApproval` + a `CommercialApproval` row.
3. **Approve** (`pricing.approve`, must not be the requester): `Approved`, recorded approver + timestamp; overlapping Approved/Active rows for the same clinic+item are superseded; a history row is written.
4. **Reject** (`pricing.approve`, reason required): `Rejected`, decision recorded.
5. **Revoke** (`pricing.manage`, reason required): window closed (half-open) + `Superseded`; the row and its history stay.

Only `Approved` rows whose window covers the date participate in pricing; expiry is date-based, never status-based. Precedence puts negotiated pricing above contract pricing — a specific agreement always wins over general terms.

## Historical behavior

Contract amendments snapshot versions rather than mutating them; negotiated supersession closes windows instead of deleting; every effective-price change writes `CommercialPriceHistory`. Issued invoices keep their accept-time amounts regardless of later contract or negotiation changes (verified by `CommercialTests.History_Preserves_IssuedInvoiceAmounts`).

## Scenarios covered by tests

Standard pricing, org-specific assignment, negotiated auto-approval + policy approval + self-approval block, contract pricing + amendment versioning, contract overlap conflict, discount eligibility/stacking, price increase submit/approve/apply, below-threshold auto-approval, rejected change, cross-org isolation, historical correctness, concurrent apply idempotency, case preview estimate, simulation non-persistence, permission denials.
