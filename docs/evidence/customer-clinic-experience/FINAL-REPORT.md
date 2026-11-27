# Phase 36 — Final report

## 1. Executive summary

Implemented a real first vertical slice of Phase 36: an internal customer-account
and relationship foundation over the existing Clinic master. It adds explicit
account lifecycle, verification, customer code, relationship ownership,
append-only account history, conservative duplicate detection and a four-locale
CRM workspace.

Phase 36 is **not complete**. The partner portal, communication center,
account-level service requests, QMS referral, merge/split, hierarchy, feedback
and account analytics remain future slices and are not claimed.

## 2. Repository baseline

- Repository: `C:\Users\sydev01\source\repos\Dental Lab Management`.
- Branch `master`, HEAD `1526ebc5e9d3104ee265ae0c0d60667a64c79f74`.
- Uncommitted Phase 36 work plus preserved unrelated landing/docs work.
- Existing test DBs: M114 `CustomerAccounts`; dev at `M103_UniqueEmail`.
- API output locked by stale PID 14672; verification used a clean copy of the
  current source.

## 3. Existing system reuse

Reused `Clinic`, `Dentist`, `ClinicContact`, `ClinicNote`, `ClinicAgreement`,
clinic onboarding, relationship intelligence, customer timeline, customer
metrics, the dentist portal, case visibility, case notes/files/orders, support
tickets, feedback, shipments, documents, notifications/outbox, pricing, invoices
and payments. No duplicate customer master, identity, Case, quality, shipment or
finance aggregate was created.

## 4. Customer account model

`CustomerAccount` is a one-to-one profile over `Clinic` with type, customer code,
lifecycle, verification, owner and activation time. `CustomerAccountEvent` is
append-only. Clinic creation creates the profile transactionally; legacy clinics
were backfilled with `Active/Closed` derived from `Clinic.IsActive`, verification
`Unverified`, no owner/actor/activation invention.

## 5. Clinic, practitioner and contacts

Existing clinic, dentist, contact, note and agreement models were preserved.
Dentists remain children of a clinic; individual-dentist accounts and
practitioner multi-clinic association management are not implemented. Contact
categories remain classifications, not permissions.

## 6. Onboarding and invitations

Existing clinic onboarding, identity invitations and memberships were audited
and reused. Account lifecycle does not yet drive onboarding steps or portal
invitations. No duplicate invitation/identity system was added.

## 7. Partner portal

The existing `/portal` routes and API were audited and reused unchanged. No new
portal route was added. The internal account workspace is not a customer portal.
Account status is not yet consulted by portal authorization; portal access
remains membership + clinic portal scope.

## 8. Case/order customer experience

Existing case visibility and portal projections are unchanged. The CRM account
does not read or edit Case, production, quality, shipment or finance state in
this slice. No customer-visible status was invented.

## 9. Communication

In-app notifications, case notes and the development file inbox remain as found.
No conversation aggregate, provider delivery confirmation, templates or inbound
pipeline was added. No message is claimed delivered, read or acknowledged.

## 10. Service requests

`SupportTicket` remains the case-bound service foundation. No account-level or
portal service request was added. No QMS referral was added; closing a ticket is
not a quality resolution and is not presented as one.

## 11. Account activities and follow-ups

Account events (`Created`, `CodeChanged`, `TypeChanged`, `OwnerChanged`,
`VerificationChanged`, `StatusChanged`) are persisted and displayed. No CRM
follow-up task system or merged customer timeline was added.

## 12. Commercial integration

Agreements, pricing, invoices and payments remain authoritative and unchanged.
No quote engine, account balance panel, margin or fabricated commercial metric
was added.

## 13. Customer documents

No new file store or sharing surface. Existing document infrastructure and
portal-scoped document access remain authoritative. Account-level document
classification/sharing is not implemented.

## 14. Feedback and customer analytics

Existing case feedback remains. No survey versioning, account feedback, CSAT/NPS
calculation, sample-size reporting, health score or account analytics was added.

## 15. Phase integrations

- Identity/membership/invitations: operational existing; reused.
- Organization/clinic/contacts/notes/agreements: operational existing; extended
  only by the account profile.
- Case/portal: operational existing; unchanged.
- Phase 31/32/33/34: existing read models remain; no new customer projection.
- Phase 35: existing QMS untouched; no ticket→NCR referral yet.
- Shipment: existing source; unchanged.
- Notifications/documents/finance: existing; no duplicate systems.
- Outbox: no Phase 36 event publication.

## 16. Backend

New `CustomerAccountService` with lifecycle policy, verification, owner, code,
duplicate detection and history. New store/config/API routes/validators. New
`ICustomerAccountStore` + EF implementation. Clinic creation adds the account
profile and `Created` event in one unit of work. Server-side authorization;
no controller business rules.

## 17. Database and migrations

M114 creates `crm.CustomerAccounts` and `crm.CustomerAccountEvents`, with unique
clinic profile and filtered customer-code indexes, owner/status indexes, row
versions and an idempotent legacy backfill. Applied to both isolated test
databases; dev untouched. `has-pending-model-changes` is clean.

## 18. Security and privacy

Tenant checks, blind 404s, active-member owner validation, permission separation
(`crm.write` vs `crm.deactivate`), row-version conflicts and audit are
implemented. Account history is internal. No patient data or internal notes are
exposed. No retention/legal claim is made. Portal gating, export and
anonymisation remain future work.

## 19. Frontend

New internal routes `/org/{orgId}/customer-accounts` and
`/org/{orgId}/customer-accounts/{accountId}`, plus navigation and four-locale
copy (`cust_*` namespace, deliberately isolated from Phase 35 `ca_*` keys).
Search/filter list, metadata form, owner assignment, verification, lifecycle,
duplicates and history. Shared responsive components and RTL-capable layout.
Vite build passes; full `tsc` is blocked only by unrelated external Landing work.

## 20. Tests

- Unit **456 passed** (8 new policy tests).
- Integration **728 passed** (2 new account tests + regression).
- Architecture **10 passed**.
- Browser E2E **11 passed** (9 existing + 2 Phase 36).
- Frontend i18n 4347 keys × 4 locales, 0 problems; Vite build passed.

## 21. Visual evidence

Three genuine screenshots:
`docs/evidence/customer-clinic-experience/screenshots/customer-accounts-en.png`,
`customer-account-detail-en.png` and `customer-account-history-en.png`, captured
on the isolated E2E database at 1280×800, owner role, English. No fabricated
images.

## 22. Performance and reliability

List/search is server-paginated and org-filtered; duplicates are capped; history
is capped at 50 rows. Row-version conflicts return 409. No load test, cache
invalidation strategy, account-level outbox or retry pipeline was added.

## 23. Git and release state

HEAD `1526ebc`; Phase 36 files are uncommitted/untracked. Nothing was committed,
pushed, reset or cleaned by this session. Unrelated user work is preserved.
M114 is applied to test databases only.

## 24. Missing business policies and integrations

No approved account-verification policy beyond explicit internal review, no
duplicate-merge policy, no account hierarchy semantics, no portal account-gating
policy, no service targets/SLA policy, no provider delivery contract, no
survey/CSAT policy, no retention/export policy and no QMS referral contract were
invented.

## 25. Known limitations

See `LIMITATIONS.md`. Major gaps: merge/split/hierarchy/individual-dentist
accounts, portal account context/gating, account-level and portal service
requests, QMS referral, conversations/providers, account commercial summary,
account feedback/analytics, follow-up tasks, export/retention, and full
responsive/RTL screenshots.

## 26. Acceptance matrix

- A Discovery — **PASS**.
- B Account/relationship — **PARTIAL** (profile/lifecycle/owner/verification;
  merge/split/hierarchy/individual accounts absent).
- C Onboarding — **PARTIAL** (existing invitations reused; account linkage not
  implemented).
- D Customer portal — **PARTIAL** (existing portal reused; no Phase 36 portal
  extension/gating).
- E Communication — **BLOCKED** for this phase (existing notifications/case
  notes only; no conversation/provider center).
- F Service requests — **PARTIAL** (case-bound tickets reused; account/portal/QMS
  referral absent).
- G Account operations — **PARTIAL** (owner/history; follow-up tasks/timeline
  merge absent).
- H Commercial — **PARTIAL** (source reused; no account commercial UI).
- I Feedback/analytics — **BLOCKED** for account scope.
- J Security/privacy — **PARTIAL** (new routes tested; portal gating/export/
  anonymisation absent).
- K Integration — **PARTIAL** (identity/org/clinic/case/QMS/shipment/finance
  sources reused; no new Phase 31/32/34 customer projection or QMS referral).
- L Frontend/accessibility — **PARTIAL** (account UI, i18n, responsive shell;
  full typecheck blocked by unrelated landing work; no axe suite).
- M Testing/reliability — **PARTIAL** (456/728/10/11; no load/concurrency suite
  beyond row versions).
- N Database/release — **PASS** (additive M114, isolated targets, dev untouched).
- O Evidence — **PASS** (3 genuine screenshots, exact commands, limitations).

## 27. Exact continuation point

See `CONTINUATION.md`. Next: integrate account lifecycle with existing portal
authorization/account context, then account-level service requests with a real
QMS referral. Required classes/routes/tests are listed there.

## 28. Recommended Phase 37

Do not start a new phase yet. Complete Phase 36 portal gating/account context,
account-level service requests, communication, merge/split/hierarchy, and
feedback/analytics first; each requires its own verified vertical slice.
