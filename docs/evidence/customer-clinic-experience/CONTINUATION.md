# Phase 36 — Continuation checkpoint

## Repository

- Branch `master`, HEAD `1526ebc5e9d3104ee265ae0c0d60667a64c79f74`.
- Uncommitted Phase 36 work is present; nothing was committed or pushed by this
  session.
- Unrelated uncommitted landing/docs/screenshot work is preserved.
- Migration: `M114_CustomerAccounts` (`20261109182409`).
- `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp33_E2E` at M114.
- `DentalLabOs_Dev` at `M103_UniqueEmail`, untouched.
- Normal API output is locked by stale PID 14672; use the clean copy
  `%TEMP%\qms-p36-verify` or a fresh copy for builds.

## Completed slice

**Customer account and relationship foundation**

- `crm.CustomerAccounts` one-to-one with `crm.Clinics`.
- Account type, customer code, lifecycle, verification, owner, activation time.
- Append-only `crm.CustomerAccountEvents`.
- New clinic creation creates the account profile in the same unit of work.
- Legacy clinic backfill from `Clinic.IsActive` with no invented verification or
  actor.
- Exact duplicate detection and review links.
- Lifecycle policy, reason/verification/clinic-active guards, permission matrix.
- Internal CRM list/detail workspace, owner/verification/lifecycle forms,
  duplicates and history.
- Four-locale strings, nav/route, Vite build.
- 8 unit tests, 2 integration tests, 2 browser tests.

## Exact test counts

- Unit: **456 passed**, 0 failed.
- Integration: **728 passed**, 0 failed.
- Architecture: **10 passed**, 0 failed.
- Browser E2E: **11 passed** (Phase 33/34/35 regression + 2 Phase 36).
- Frontend: i18n 4347 keys × 4 locales, 0 problems; Vite build passed; Phase 36
  type-clean. Full `tsc`/`npm run build` blocked only by unrelated
  `frontend/src/pages/Landing.tsx` TS18046 errors.

## Changed files (this slice)

New:
- `src/DentalLab.Domain/Crm/CustomerAccount.cs`
- `src/DentalLab.Application/Crm/CustomerAccountService.cs`
- `src/DentalLab.Application/Crm/Ports/CustomerAccountStores.cs`
- `src/DentalLab.Infrastructure/Crm/Stores/CustomerAccountStore.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/CustomerAccountConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261109182409_M114_CustomerAccounts.cs`
- `...M114_CustomerAccounts.Designer.cs`
- `tests/DentalLab.UnitTests/CustomerAccountPolicyTests.cs`
- `tests/DentalLab.IntegrationTests/CustomerAccountTests.cs`
- `frontend/src/pages/CustomerAccounts.tsx`
- `frontend/src/i18n/customerAccountStrings.ts`
- `frontend/e2e/mp36-evidence.spec.ts`
- `docs/evidence/customer-clinic-experience/*`

Modified:
- `src/DentalLab.Application/Crm/CrmService.cs` (creates account profile/event)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/CustomerEndpoints.cs`
- `src/DentalLab.Api/Endpoints/CustomerValidators.cs`
- `src/DentalLab.Api/Program.cs`
- `frontend/src/App.tsx`
- `frontend/src/components/layout.tsx`
- `frontend/src/components/navMeta.ts`
- `frontend/src/i18n/strings.ts`
- `docs/evidence/customer-clinic-experience/*`

## Browser routes verified

- `/org/{orgId}/customer-accounts` — list/search/filter, real account rows.
- `/org/{orgId}/customer-accounts/{accountId}` — metadata, verification,
  lifecycle, duplicates, history.
- Cross-tenant account detail 404 and unauthenticated 401 via API.
- Full Phase 33/34/35 regression remains green.

## Screenshots

- `docs/evidence/customer-clinic-experience/screenshots/customer-accounts-en.png`
- `.../customer-account-detail-en.png`
- `.../customer-account-history-en.png`

## Known defects/risks

- Account lifecycle does **not** gate portal access; membership/portal scope still
  does. Do not claim account restriction suspends a portal user.
- No merge/split/hierarchy/individual-dentist model.
- No account-level service request, conversation, document share, commercial
  summary, feedback or analytics.
- Owner loss does not reassign automatically.
- Support ticket categories include `Complaint`, but there is no QMS referral;
  closing a ticket must never be presented as resolving an NCR.
- External landing work currently blocks the full frontend `tsc`; not caused by
  Phase 36.

## Exact next task

Integrate the account lifecycle with existing portal authorization and expose the
authorized account context (Stage 2/3):

1. In `PortalService`/portal authorization, load the `CustomerAccount` for the
   membership's portal clinic; deny/read-only for `Restricted`/`Closed` only when
   the policy is explicitly configured, and keep membership/clinic status as the
   primary authority.
2. Add `GET /api/v1/portal/account` returning account status, clinic, safe owner
   display and customer code (no internal notes/history).
3. Add a portal account banner and ensure account state changes invalidate the
   session/visibility on the next request.
4. Tests: active account allowed; restricted/closed denied or read-only;
   membership revocation still denied; cross-clinic isolation; no internal
   history leak; browser evidence.
5. Then extend `SupportTicket`/portal to account-level service requests, with a
   real QMS referral and no SLA invention.

Do not merge identities, invent verification, claim provider delivery, or expose
internal notes/Case details.
