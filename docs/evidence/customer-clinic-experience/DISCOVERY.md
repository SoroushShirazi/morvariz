# Phase 36 — Discovery

## Repository baseline

- Repository: `C:\Users\sydev01\source\repos\Dental Lab Management`.
- Branch `master`, HEAD `1526ebc5e9d3104ee265ae0c0d60667a64c79f74`
  (external commit; contains prior Phase 35 work and a landing refresh).
- Uncommitted work exists: Phase 36 files, prior Phase 35 evidence refinements,
  regenerated evidence screenshots and unrelated landing follow-up changes.
  Nothing was reset, cleaned or deleted.
- Baseline migrations: M113 `CapaEffectiveness`; the Phase 36 migration is
  M114 `CustomerAccounts`.
- Test databases: `DentalLabOs_Test_Mp26`, `DentalLabOs_Test_Mp33_E2E`.
  `DentalLabOs_Dev` was at `M103_UniqueEmail` and was not migrated.
- The normal API output directory is locked by a stale `DentalLab.Api.exe`
  (PID 14672). Verification used a clean copy of the same source
  (`%TEMP%\qms-p36-verify`) and the isolated test databases.

## Existing customer/organization model (verified)

| Area | Actual implementation | Ownership decision |
|---|---|---|
| Organization | `Organization`, `OrganizationService`, `/orgs` | Reuse; no second hierarchy |
| Membership | `Membership`, `MembershipService`, invitations | Reuse; no second identity |
| Permissions | `crm.read`, `crm.write`, `crm.deactivate`, `support.manage`, `support.assign`, `portal.read` | Reuse |
| Clinic | `Clinic` (`crm.Clinics`), createdAt, contact details, preferences, `IsActive` | Authoritative customer identity |
| Dentist | `Dentist`, one clinic reference per row | Reuse; individual-account model remains future work |
| Contacts | `ClinicContact` with category/email/phone/active; categories never grant access | Reuse |
| Notes | `ClinicNote` internal-only; portal never reads it | Reuse |
| Agreements | `ClinicAgreement` reference/validity only | Reuse; no duplicate contract engine |
| Onboarding | `ClinicOnboardingService` derived checklist | Reuse; did not invent steps |
| Relationship view | `ClinicRelationshipService` counts cases/deliveries/feedback/finance/tickets with permission gates | Reuse |
| Timeline | `CustomerTimelineService` over real source records | Reuse; account lifecycle events are not yet merged into it |
| Customer metrics | `CustomerMetricsService`, metric catalog with stated sources | Reuse; no new fabricated metrics |
| Case | `Case`, CaseService, clinic/branch-scoped visibility | Reuse; CRM does not edit |
| Portal | `/api/v1/portal/*`, portal scopes, case list/detail, notes, files, orders, shipments, catalog, agreements | Reuse; no second portal |
| Support tickets | `SupportTicket` — case-bound, categories Request/Complaint/Correction/DeliveryFollowUp, statuses Open/InProgress/WaitingOnClinic/Resolved/Closed/Cancelled, owner, due date, first response/resolution timestamps | Reuse as the service-request foundation; not yet account-level or portal-exposed |
| Feedback | Case feedback (1–5) | Reuse; no new survey model |
| Documents | Versioned asset infrastructure | Reuse; no new storage |
| Notifications | In-app notifications, outbox, dev file inbox for email confirmation/invitations | Reuse; no delivery-provider claim |
| Shipment | Authoritative shipment records | Reuse as projection source |
| Finance | Invoices/payments/pricing under Finance | Reuse; no duplicate ledger |
| Quality | Phase 35 inspections/NCR/CAPA/holds/release | Reuse; no ticket-as-NCR |

## Gaps found in actual code

1. Clinic has only `IsActive`; no CRM lifecycle, verification, customer code or
   relationship owner.
2. No account-level duplicate detection or merge/split workflow.
3. No account-profile history; clinic deactivation is the only lifecycle action.
4. Portal access is membership + clinic portal-scope based; it does not consult a
   CRM account lifecycle.
5. Support tickets require a `CaseId`; there is no account-level service request,
   customer conversation, internal-note/message separation or inbound provider
   pipeline.
6. No account-level service-request UI in the portal.
7. No conversation or provider delivery-state model; existing case notes are
   not a generic communication center.
8. Feedback is case-level; no survey versioning or account-level response model.
9. Account merge/split and hierarchy permissions do not exist.
10. No account-level CRM analytics beyond the existing clinic/customer metrics.

## Reuse decisions for this slice

- The `Clinic` remains the customer master. The new `CustomerAccount` is a
  one-to-one profile, not a second customer master.
- Every clinic creation now also creates its account profile in the same unit of
  work. Legacy clinics are backfilled from `Clinic.IsActive`; verification is
  `Unverified` and no actor/activation date is invented.
- Existing clinic creation remains the account-creation path. No duplicate
  create-account API.
- Contacts, notes, agreements, onboarding, timeline, portal, case and support
  ticket records were not copied.

## Baseline tests observed before the new slice

Phase 35 final baseline (same repository): unit 448, integration 726,
architecture 10, browser E2E 9. The Phase 36 slice adds 8 unit tests, 2
integration tests and 2 browser tests; final counts are in `TEST-REPORT.md`.
