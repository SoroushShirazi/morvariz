# Phase 36 — Requirement-to-code-to-test matrix

Status reflects this slice, not the full Phase 36 specification.

| Requirement | Status | Code / source | Test / evidence |
|---|---|---|---|
| Reuse authoritative customer master | Implemented | `Clinic`, `CustomerAccount.ClinicId` | `CustomerAccountTests`, migration backfill |
| Customer account profile | Implemented | `CustomerAccount`, `CustomerAccountService` | account tests, E2E |
| Account lifecycle | Implemented | `CustomerAccountPolicy`, `TransitionAsync` | 8 policy tests, lifecycle integration tests |
| Verification separate from activation | Implemented | `VerificationState`, `SetVerificationAsync` | activation-before-verification test |
| Relationship owner | Implemented | `OwnerMembershipId`, `AssignOwnerAsync` | owner validation/history test |
| Customer code uniqueness | Implemented | `UX_CustomerAccount_Org_Code`, service conflict | duplicate-code integration test |
| Duplicate detection | Implemented (exact) | `SearchDuplicatesAsync`, detail duplicates | email/phone duplicate assertion |
| Automatic merge | **Not implemented** | — | — |
| Account split/transfer | **Not implemented** | — | — |
| Account hierarchy/permission inheritance | **Not implemented** | `ClinicGroup` is a label | — |
| Individual-dentist account | **Not implemented** | Existing `Dentist` remains clinic-child | — |
| Account owner loss handling | **Not implemented** | — | — |
| Clinic reuse | Implemented | existing `Clinic` CRUD/onboarding | existing + targeted tests |
| Contact model reuse | Reused (existing) | `ClinicContact` | existing customer platform tests |
| Contact-to-portal-user link | Partially existing via memberships/portal scopes; not modelled on contacts | Identity | existing portal scope tests |
| Practitioner multiple clinics | **Not implemented** (existing dentist is one-clinic) | — | — |
| Onboarding reuse | Reused (existing checklist); not linked to account status | `ClinicOnboardingService` | existing tests |
| Invitation/membership reuse | Operational existing | Identity invitation/membership | existing tests |
| Portal reuse | Operational existing; not changed | `PortalService`, `/portal` | existing portal tests |
| Account-status portal gating | **Not implemented** | — | — |
| Portal account context/switch | **Not implemented** | — | — |
| Case visibility | Existing; unchanged | `CaseService`, portal scope | existing tests |
| Customer-visible status projection | Existing; unchanged | Case/shipment | existing tests |
| Communication center | **Not implemented** | Existing notifications/case notes only | — |
| Provider delivery confirmation | **Not implemented** | — | — |
| Internal/customer note separation | Existing for `ClinicNote`/case notes; not a new conversation model | `ClinicNote`, portal notes | existing tests |
| Service request foundation | Reused (case-bound `SupportTicket`) | `SupportDeskService` | existing `SupportDeskTests` |
| Account-level service request | **Not implemented** | — | — |
| Portal service request | **Not implemented** | — | — |
| QMS referral from request | **Not implemented** | — | — |
| SLA/service targets | **Not implemented** (no policy) | — | — |
| Follow-up tasks | **Not implemented** for CRM | existing task systems not extended | — |
| Account activity timeline | Account event history implemented; not merged into customer timeline | `CustomerAccountEvents` | account history tests |
| Customer preferences | Existing clinic preference fields only | `Clinic` | existing |
| Commercial source reuse | Operational existing; account summary not added | pricing/finance/agreement | existing |
| Quote/invoice/payment distinction | Preserved; no new UI | existing | existing |
| Document source reuse | Operational existing; account sharing not added | assets | existing |
| Feedback reuse | Existing case feedback; no account survey | `CaseFeedback` | existing |
| Account analytics | **Not implemented** | — | — |
| Tenant/branch security | Implemented for new account routes | service checks | cross-tenant integration + E2E |
| Permission enforcement | Implemented | `crm.read/write/deactivate` | permission integration tests |
| Concurrency | Row version + 409 | `CustomerAccount.RowVersion` | integration conflict handling |
| Audit | Implemented | `IAuditWriter`, account events | service tests |
| Event/outbox | **Not implemented** for account events | — | — |
| Four-locale/RTL UI | Implemented keys/layout; account page English captured | `customerAccountStrings`, `CustomerAccounts.tsx` | i18n check, Vite build |
| Accessibility | Shared components/labels; no axe suite | — | partial |
| Browser E2E | Implemented for account lifecycle/security | `mp36-evidence.spec.ts` | 2 passed + full 11 |

## Explicit non-claims

- An account profile is not a second customer master, Case, order, portal
  identity, support ticket, NCR, shipment or invoice.
- Account `Active` does not grant portal/Case access.
- A duplicate warning is not a merge.
- A verification note is not legal/professional certification.
- No provider message is confirmed delivered.
- No SLA, satisfaction score, revenue or health score is fabricated.
