# Phase 36 — Architecture

## Ownership boundaries

| Concern | Authoritative owner | Phase 36 use |
|---|---|---|
| Customer identity | `crm.Clinics` (`Clinic`) | Account profile references it; never copies identity |
| Account lifecycle | `crm.CustomerAccounts` (new) | CRM metadata only |
| Account history | `crm.CustomerAccountEvents` (new) | Append-only lifecycle/owner/verification/code events |
| User/credentials | Identity | Reuse; no second login |
| Organization/membership | Organization + Membership | Reuse; owner must be an active member |
| Contacts | `ClinicContact` | Reuse; role categories are not permissions |
| Cases/orders | `Case` domain | Read-only in this slice |
| Portal | Existing `/portal` + `PortalService` | Reused; account lifecycle gating is future |
| Support/service requests | `SupportTicket` (case-bound) | Reused as foundation; account-level extension future |
| Quality | Phase 35 QMS | No NCR/hold duplication |
| Production/Traveler | Production domain | No customer projection added in this slice |
| Shipment | Dispatch domain | No duplicate shipment |
| Documents | Asset infrastructure | No new storage |
| Notifications | Existing notification/outbox | No new notification platform |
| Finance | Finance domain | No duplicate invoice/payment |
| Agreements | `ClinicAgreement` | Reused/not duplicated |

## Account model

`CustomerAccount`:

- `AccountId` primary key.
- `OrgId` tenant.
- `ClinicId` unique per org → authoritative clinic.
- `AccountType` (`Clinic`, `ClinicGroup`); group is metadata only, no hierarchy
  or permission inheritance yet.
- `CustomerCode` optional, ≤40 chars, unique per tenant when set.
- `Status` (`Onboarding`, `PendingVerification`, `Active`, `Restricted`,
  `Dormant`, `Closed`).
- `VerificationState` (`Unverified`, `Verified`) — explicit internal review, not
  inferred from email ownership.
- `OwnerMembershipId` internal relationship owner, optional.
- `ActivatedAtUtc`, created/updated timestamps, row version.

`CustomerAccountEvent` is append-only: event type, from/to value, note, actor and
timestamp. It is not a replacement for the case/quality/shipment audit sources.

## Write path

1. API authenticates and resolves the membership context (tenant scope).
2. `CustomerAccountService` checks `crm.read`/`crm.write`/`crm.deactivate`.
3. Organization must be Active; account and clinic must belong to the caller's
   organization (blind 404 otherwise).
4. Domain policy verifies the transition, verification prerequisite, clinic
   active state and reason requirement.
5. The account row is updated and an event appended in one unit of work.
6. Audit writer records the action; concurrency conflicts return 409.

## Duplicate detection

Conservative exact matching only:

- customer code (case-insensitive),
- normalized clinic name (trimmed, lower-case letters/digits),
- email (case-insensitive),
- phone (digits only).

The service returns up to five candidates with reason codes. It never merges,
deletes or rewrites a record automatically. Merge/split is explicitly future work.

## Integration status

| Integration | Status |
|---|---|
| Identity invitation/membership | Operational existing; not extended in this slice |
| Organization/membership permissions | Operational; account service uses them |
| Clinic/contact/notes/agreements | Operational existing; account profile extends clinic |
| Portal | Operational existing; **not** linked to account lifecycle yet |
| Case read visibility | Operational existing; not changed |
| Support ticket | Operational existing, case-bound; account-level not implemented |
| Notifications/outbox | Operational existing; no new event types |
| Shipment | Operational existing; no new projection |
| Quality | Operational existing; no duplication |
| Finance/commercial | Operational existing; no new commercial UI |
| Documents | Operational existing; no new sharing UI |

## Security posture

- Tenant and branch checks server-side.
- `ClinicId` reference is validated in the org; no cross-tenant join is used.
- Owner must be an active org member.
- Owner assignment, verification and lifecycle are audited.
- Read models join only same-org clinic rows.
- Account events are append-only and scoped by org/account.

## Deliberate non-ownership

This slice does not make the CRM account a Case, order, portal identity,
membership, support ticket, NCR, shipment or invoice. Those remain in their
source domains.
