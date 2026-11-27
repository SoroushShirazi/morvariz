# Phase 36 — Privacy and security

## Data minimization

- The account profile stores CRM metadata only; clinic name, email, phone,
  address and preferences remain on `Clinic`.
- No patient data, clinical notes, credentials, access tokens or provider
  secrets are stored in the account/event tables.
- Account history is internal; no portal endpoint exposes it.
- Duplicate detection uses exact business identifiers already stored on the
  clinic; it does not scrape external sources.

## Tenant isolation

- Every account/clinic read and mutation checks `OrgId`.
- List queries filter by the caller's org before returning rows.
- Foreign account/clinic IDs are blind 404s.
- Owner membership must be an active member of the same org.
- The integration tests cover cross-tenant reads, transitions and owner
  assignment.

## Authorization

- `crm.read` for reads.
- `crm.write` for metadata, owner, verification and forward onboarding.
- `crm.deactivate` for restriction, dormancy, closure and reopen.
- Organization suspension blocks writes through `EnsureWritableAsync`.
- Owner bypass remains the existing platform policy; no new global role was
  invented.

## Communication safety

- Existing `ClinicNote` remains internal-only; the portal does not read it.
- No account-level conversation or provider message is claimed.
- No message is marked delivered/read/acknowledged in this slice.
- The development invitation file is not proof of email delivery.

## Document/commercial/quality boundaries

- No new document store or share URL was added.
- No invoice/payment/agreement value is copied into the account.
- No NCR/hold/quality record is duplicated by service tickets or CRM notes.

## Retention and correction

- Contact/normal profile changes are possible through existing clinic/contact
  workflows; account code/type/owner/status history is preserved.
- Account closure is a status, not physical deletion.
- No anonymisation/export workflow is implemented; no legal retention claim is
  made. Retention remains dependent on organization policy and existing
  platform policy.
- Account merge/split, which would affect historical relationships, is not
  implemented.

## Tested security properties

- Cross-tenant list/detail/transition/owner denial.
- Unauthenticated account list/detail refusal.
- `crm.read` cannot mutate.
- `crm.write` cannot perform `crm.deactivate` transitions.
- Owner must be an active same-org member.
- Concurrent updates use row versions and return a conflict.
