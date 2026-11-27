# ADR-0018 — Deletion, Retention & Financial-Data Policy

- **Status:** Proposed · **Date:** 2026-10-19.
- **Context/Problem:** INV-014/019 demand: no silent loss of business/history/financial data, yet storage must
  not grow unbounded and expired files must actually die — with authorization, audit, and reference checks.

## Options
1. Retire/cancel/credit instead of delete + retention jobs with ref-checks + legal holds; purge only terminal
   states (proposal). 2. Physical deletes on request. 3. Keep everything forever.

## Pros/Cons
- Opt1: + history/finance integrity, + bounded storage, + defensible purges; − retention rules need per-type
  periods (owner/legal input).
- Opt2: − destroys evidence, breaks snapshots; rejected. Opt3: − cost + PII surface; rejected.

## Decision (proposal)
Opt1. Per-type policy table (first draft, periods need approval): cases/orders per contract+law;
invoices/credit notes/payments per fiscal rules (never early); assets per NCR/finance linkage + expiry;
audit per policy (longest); notifications/outbox short. Purge job: authorized + audited + ref-check +
legal-hold gate; expired-download-grants and dead-letters (after review window) purge automatically.
Financial docs: void pre-issue only; issued → credit-note path always.

## Rationale
Only policy satisfying both integrity and hygiene mandates without inventing compliance claims (no GDPR/ISO
assertions without assessment — master prompt).

## Consequences
+ Predictable storage; + audit-proof deletions. − Needs period decisions + a retention calendar owner.

## Impact on contexts & M01
Implements INV-014/019 across C4/C6/C10/C13/C21/C22; SM `Archived/Purged/Cancelled` states gain job backing.

## Risks & mitigations
Purge with hidden refs → ref-check service (ADR-0008) + dry-run report before every purge. Legal exposure →
periods approved + holds first-class.

## Validation
M23: dry-run reports, blocked-purge-with-blockers tests, hold-overrides-purge tests.

## Needs owner approval
Retention periods per data type; legal-hold process owner; audit retention length.
