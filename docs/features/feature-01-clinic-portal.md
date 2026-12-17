# Feature 01 — Clinic Portal (Dedicated Clinic & Dental Professional Workspace)

Status: **IN TESTING** (core capabilities delivered; residual items listed at the end)
Owner: Product Expansion Program — Module 01
Last updated: 2026-12-17

## 1. Scope delivered in this increment

This increment audited the existing dentist-portal foundation and closed the
following real gaps against Section 4 of the program:

- **Granular clinic-portal permissions and role presets**
  - `portal.read`, `portal.orders.create`, `portal.files.upload`,
    `portal.revision.request`, `portal.communicate`, `portal.approve`,
    `portal.profile.manage`, `portal.users.manage`, `portal.invoices.read`,
    `portal.payments.read`.
  - Built-in presets: **Clinic Owner, Clinic Administrator, Dentist, Clinic
    Coordinator, Clinic Billing, Clinic Read-only** (`PortalRolePresets`).
  - Existing `Dentist` role baseline expanded from 3 to 6 portal permissions;
    only the exact legacy seeded shape is migrated, customized roles are left
    untouched.
  - New organizations receive all presets at creation; pre-existing
    organizations receive an idempotent backfill when roles are listed or the
    portal team surface is first opened.
- **Clinic team management from inside the portal** (`/portal/team`)
  - List clinic-scoped portal members and pending clinic invitations.
  - Invite a roster dentist into the caller's clinic (clinic forced from the
    server-side scope; portal-only roles; anti-escalation ceiling; single-use
    expiring invitation through the existing delivery/outbox pipeline).
  - Revoke pending invitations, reassign roles (token version bumped), suspend,
    reactivate, remove portal members with mandatory reasons and audit events.
  - Cross-clinic targets are blind 404s; self-modification is forbidden.
- **Clinic profile, onboarding checklist and authorized contacts** (`/portal/profile`)
  - Read/update permitted clinic fields (contact name, email, phone, address,
    preferences, preferred channel, contact consent) behind
    `portal.profile.manage`; registered legal clinic name and activation stay
    laboratory-controlled.
  - Real setup checklist derived from clinic data (contact details, at least one
    active contact, preferred channel/preferences). No settings are offered that
    the platform does not actually support.
  - Authorized contacts: list (including inactive), create, update,
    activate/deactivate. Categories are classifications and never permissions.
- **Invoice and payment-status visibility** (`/portal/invoices`)
  - Read-only list/detail/payments for the caller's own clinic only.
  - Draft invoices are never returned to clinics. Internal fields
    (`CreatedByMembershipId`, idempotency keys, commercial snapshots) are never
    exposed.
  - Gated by `portal.invoices.read` / `portal.payments.read` on top of
    `portal.read` and the customer-account read gate.
  - Case detail includes a scoped invoices section when the caller has billing
    permission.
- **Scoped case search and sorting** (`/portal` and `GET /api/v1/portal/cases`)
  - `q` searches case number and patient reference only — internal case notes
    are never searchable through the portal.
  - `sort` supports `due` (default), `newest`, `number`; invalid values are
    rejected. Pagination and status filter remain backward compatible.
- **Dashboard summary** (`GET /api/v1/portal/dashboard`)
  - Real counts: active cases, awaiting clinic action (draft), in production
    (accepted), completed, open shipments, outstanding invoice count and
    outstanding balances grouped by currency (never combined across
    currencies). Displayed on `/portal` with real-data cards.
- **Navigation and mobile**
  - Portal header navigation (desktop) and mobile tab bar now include Invoices,
    Team (permission-gated) and Profile in addition to Cases and New order.
  - All new surfaces are localized in fa/en/ar/de/ru with RTL support and 44px
    touch targets.
- **Pre-existing portal bug fixed**
  - `/api/v1/portal/commercial/agreements` previously returned 403 for every
    clinic user because it reused a staff `crm.read` check. A portal-specific
    read path (`ClinicAgreementService.ListForPortalAsync`) now authorizes only
    the caller's server-forced clinic.
  - Portal case-row identifier chip contrast raised to WCAG AA (`--ink` on
    `--bg-deep`).

Already present before this increment and verified by the existing suite:
clinic-scoped portal sessions, order draft/submit/revision, files
upload/download, approval decisions bound to exact file versions, messages and
notes, collaboration sessions/tickets/annotations, tracking and updates,
prescription history, customer-account read-only/closed gates, and the
`DentistPortalScope` request-time isolation.

## 2. Domain model (reused, no duplicate truth)

| Concept | Source of truth |
|---|---|
| Clinic profile / contacts | `Clinic`, `ClinicContact` (`crm` schema) |
| Membership status / roles | `Membership`, `OrgRole`, `MembershipRoleGrant`, `RolePermission` |
| Portal clinic scope | `DentistPortalScope` (one row per membership) |
| Invitations | `Invitation` (`ClinicId` binding, token hash, expiry, single-use state) |
| Cases / revisions | `Case`, `CaseLine`, case history |
| Approvals | `DesignApproval` (asset/version bound) |
| Files | `DigitalAsset` + tenant-prefixed local file store |
| Invoices / payments | `Invoice`, `InvoiceLine`, `Payment` (balances derived) |
| Shipments | `Shipment` |
| Agreements | `ClinicAgreement` |
| Audit | `AuditLog` via `IAuditWriter` |

New application-only contracts live in `DentalLab.Application.Identity`
(`PortalRolePresets`, `PortalTeamContracts`) and `DentalLab.Application.Portal`
(`PortalProfileService`, `PortalBillingService`, `PortalDashboardService`).

## 3. Business invariants

- A clinic principal is always the tuple (user → membership → org → portal
  scope clinic). No clinic id is accepted from the browser for portal account
  operations.
- A portal membership can hold only roles whose permissions are all inside
  `PermissionCatalog.PortalCeiling`; any `portal.*` grant requires `portal.read`.
- A portal manager can grant only permissions they hold themselves.
- Invitations are single-use, expire, are bound to the organization, clinic and
  recipient email (roster-verified), and consume a seat through the existing
  SaaS quota guard.
- Suspending/removing a member or changing roles bumps `TokenVersion`, killing
  live tokens at the membership middleware; removed members cannot reactivate.
- A manager cannot change their own membership or roles.
- Draft invoices and internal cost/membership fields never cross the portal
  boundary.
- Case search never matches internal notes.

## 4. API contracts added

All routes live under `/api/v1/portal` and derive the clinic from the caller's
`PortalClinicId` scope. Errors use the existing problem+json contract
(`validation`, `forbidden`, `not-found`, `conflict`).

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/portal/dashboard` | `portal.read` | Real status counts, open shipments, outstanding balances by currency |
| GET | `/portal/profile` | `portal.read` | Clinic profile |
| PUT | `/portal/profile` | `portal.profile.manage` | Update permitted clinic contact/preference fields |
| GET | `/portal/contacts` | `portal.read` | Authorized contacts (incl. inactive) |
| POST | `/portal/contacts` | `portal.profile.manage` | Create contact |
| PUT | `/portal/contacts/{contactId}` | `portal.profile.manage` | Update own-clinic contact |
| POST | `/portal/contacts/{contactId}/status` | `portal.profile.manage` | Activate/deactivate own-clinic contact |
| GET | `/portal/team` | `portal.users.manage` | Members, pending clinic invitations, assignable portal roles |
| POST | `/portal/team/invitations` | `portal.users.manage` | Invite roster dentist into own clinic |
| POST | `/portal/team/invitations/{invitationId}/revoke` | `portal.users.manage` | Revoke own-clinic pending invitation |
| PUT | `/portal/team/members/{membershipId}/roles` | `portal.users.manage` | Replace portal roles (ceiling + anti-escalation) |
| POST | `/portal/team/members/{membershipId}/suspend` | `portal.users.manage` | Suspend with reason |
| POST | `/portal/team/members/{membershipId}/reactivate` | `portal.users.manage` | Reactivate suspended member (quota guarded) |
| POST | `/portal/team/members/{membershipId}/remove` | `portal.users.manage` | Remove with reason |
| GET | `/portal/invoices?caseId=&status=&page=&pageSize=` | `portal.invoices.read` | Issued/paid/cancelled invoice summaries for own clinic |
| GET | `/portal/invoices/{invoiceId}` | `portal.invoices.read` | Invoice lines and payments (draft/foreign clinic = 404) |
| GET | `/portal/invoices/{invoiceId}/payments` | `portal.payments.read` | Payment list for own-clinic non-draft invoice |

Extended existing contract (backward compatible):

- `GET /api/v1/portal/cases` adds optional `q` (max 100 chars) and `sort`
  (`due` | `newest` | `number`).

## 5. Database and persistence

- **No EF migration required.** All new state uses existing tables and
  constraints.
- Store read additions (application ports + Infrastructure EF implementations):
  - `ICaseStore.SearchPortalAsync`, `ICaseStore.CountByStatusForClinicAsync`
  - `IInvoiceStore.SearchPortalAsync`, `IInvoiceStore.ListOutstandingByClinicAsync`
- `PortalRolePresets` are ordinary `OrgRole` rows + `RolePermission` rows; they
  are created at organization creation and lazily backfilled for legacy
  organizations. Built-in preset names are protected from rename/delete.
- Audit events added:
  `portal.invitation.revoked`, `portal.member.roles-changed`,
  `portal.member.suspended`, `portal.member.removed`,
  `portal.member.reactivated`, `portal.profile.updated`,
  `portal.contact.created`, `portal.contact.updated`,
  `portal.contact.reactivated`, `portal.contact.deactivated`.

## 6. Frontend surfaces

- `/portal` — dashboard cards, attention panel, search + sort + status filters,
  paginated case list, recent completed, agreements.
- `/portal/team` — permission-gated team members, pending invitations, role
  editor, invite form.
- `/portal/profile` — onboarding checklist, clinic profile editor, contacts
  manager.
- `/portal/invoices` — status filter, paginated invoice cards, expandable
  detail with lines and payments; supports `?caseId=` filter.
- `/portal/cases/:caseId` — added invoices section with link to billing view.
- Shared portal shell: desktop nav and mobile tab bar include new destinations.

Localization: all new UI copy lives in `portalAccountStrings` (123 keys × 5
locales) with parity tests; 7 new permission labels added to `strings.ts` and
`lib/permissionLabels.ts` (catalogue now 148 scopes, labelled in fa/en/ar/de/ru).

## 7. Verification evidence

- Backend unit tests: **858 passed**.
- Targeted backend integration tests: **39 passed** across
  `PortalAccountTests` (new, 4), `DentistPortalScopeTests`,
  `DentistPortalTests`, `PortalCollaborationTests`, `PortalPrescriptionTests`.
- New `PortalAccountTests` cover:
  - seeded presets and profile/contact permission boundaries;
  - portal team invite/accept/replay/revoke, role change token invalidation,
    escalation rejection, suspend/reactivate/remove, self-protection,
    cross-clinic isolation;
  - invoice draft hiding, clinic isolation, billing permission gating,
    internal field redaction, payment visibility, dashboard counts/currency
    grouping, agreements endpoint read access;
  - case search excluding internal notes, sort validation, clinic scoping.
- Frontend `npm run verify`: encoding 1900 files clean, i18n 5296 keys + 5
  locales clean, permissions 148 scopes labelled, TypeScript clean, **452 unit
  tests passed (33 files)**, production build clean.
- Live browser check (real dev API + Vite, clinic-owner/coordinator/billing
  accounts): new routes at 1440×900 and 390×844 across fa/ar/en/de/ru — no axe
  violations, no horizontal overflow, no interactive control under 44×44, no
  unexpected 403s; dashboard, team, profile, invoices, invoice expansion, case
  search and case invoices verified with real data.

## 8. Known residual items (why this module is IN TESTING, not COMPLETE)

1. **Membership history UI**: audit events exist, but a dedicated
   membership-history timeline is not exposed in the portal team screen.
2. **Dashboard communication/approval counters**: the dashboard returns case
   status counts, open shipments and receivables; pending-approval count and
   recent-message summary are still surfaced through the attention list/updates
   stream rather than dedicated dashboard metrics.
3. **Clinic onboarding preferences depth**: only real existing clinic fields
   (`Preferences`, `PreferredChannel`, `ContactConsent`) are editable; there is
   no default-product/ordering-method settings model in the database yet.
4. **Roster administration from portal**: inviting requires the dentist to be
   on the active roster (conservative security policy); adding roster dentists
   remains a laboratory-side action.
5. **Legacy organizations**: portal role preset backfill runs on role listing
   or portal team access; until then only the seeded Dentist role exists.

No Feature 02 work was started because the program gate requires Feature 01 to
pass first.
