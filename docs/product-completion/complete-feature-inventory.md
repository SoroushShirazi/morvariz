# Complete Feature Inventory (Verified Against Source — HEAD bacb410)

Classification per item: VERIFIED COMPLETE | IMPLEMENTED — TESTING REQUIRED | PARTIALLY IMPLEMENTED | FRONTEND ONLY | BACKEND ONLY | DESIGN ONLY | NOT IMPLEMENTED | BLOCKED BY DECISION | INTENTIONALLY DEFERRED | OUT OF SCOPE. Evidence = code + 366-test suite + tsc/vite green (no browser e2e re-run here).

## A. Authentication & account access — VERIFIED COMPLETE
Routes/components: Login, Register, Password, ConfirmEmail, AcceptInvite, gate (`auth/`). Endpoints: 12 auth routes (register/login/refresh+CSRF/logout+CSRF/csrf/reset×2/email×2/otp×2/link/change-password). Services: `AuthService` (login/verify/refresh-reuse/logout/reset), `OtpService` (TTL/attempts/cooldown/pepper). Entities: Identity (Users/Roles/Tokens/Challenges). Rules: PBKDF2, lockout 5/10min, anti-enumeration generics, single-use rotation + reuse→family-revoke. Perms: anonymous except change-password/otp-link. Tenant: user-level pre-org; membership-bound post-login. Tests: M04/M35/M36 suites + Assurance (enumeration, revocation, CSRF, cookies). UX/i18n: segmented tabs, resend cooldown, 4 locales, RTL, focus management. Defects: none open (standalone-Kestrel authed-401 anomaly documented in Batch 58 as env-harness follow-up, not product behavior — ApiFactory wire coverage green).

## B. Organization onboarding & settings — VERIFIED COMPLETE (closure path DECISION REQUIRED)
Routes: Org create/memberless, Governance (branches/audit), Home dashboard. Endpoints: org CRUD + branches + transfer-ownership + audit/export. Services: `OrganizationService` (suspend-blocks-writes), `HomeLayoutService`, `AuditExportService`. Entities: Organization/Branch. Rules: NameExists 409, RowVersion transfer race, REQ-ORG-01 suspension. Perms: organization.manage/branches.manage/audit.read|export. No closure/deletion path (by design; DEL: never physical). Tests: M04 + Ent + Stabilization.

## C. Users, memberships, roles, permissions — VERIFIED COMPLETE
Routes: Members, Invitations, Roles, Account. Endpoints: invitations, memberships suspend/remove/reactivate/roles/branch/home/skills/credentials, roles CRUD + permissions, audit. Services: `MembershipService` (invite hash/TTL/roster/ceiling, TokenVersion++), `RoleService` (unknown-perm rejection, escalation guards), `SkillService`, audit trail. Entities: Membership/OrgRole/Grants/Invitations/Skills/Credentials. No impersonation, no platform admin (reserved string unenforced — documented). Tests: M04 suites + Ent (removal + TokenVersion bump).

## D. Dentist & clinic management — VERIFIED COMPLETE
Routes: Clinics, ClinicDetail, portal shell. Endpoints: clinics CRUD/deactivate/reactivate, dentists, price-overrides, onboarding, intelligence, statement. Services: `CrmService`, `ClinicOnboardingService` + `ClinicRelationshipService` (read-only derived). Entities: Clinic/Dentist (+roster). Portal scope via `DentistPortalScope` (pre-scope lookup justifies unfiltered read — Batch 57 proof). Tests: portal suites (scope blinds, no-leak asserts).

## E. Patient & case management (intake/acceptance) — VERIFIED COMPLETE
Routes: Cases, CaseDetail (anchored sections). Endpoints: ~40 case routes (lines/notes/approvals/revisions/events/preflight/chart/tasks/tickets/inspections/feedback + transitions). Services: `CaseService` (Draft→Submitted→Accepted/Rejected→Completed/Cancelled, snapshots, immutable revisions), `CasePreflightService`, `CaseChartService`. Entities: Case/Line/Revision/Event/Note. PatientRef opaque, never parsed clinically. Tests: M06 + flow suites.

## F. Production management — VERIFIED COMPLETE
Routes: Queue, Production, Desk. Endpoints: tasks CRUD/transitions/assign/bulk/dependencies/checklist/comments/subtasks/views. Services: `ProductionService` (20 guarded mutating methods), `TaskSavedViewService`, `SupportDeskService` (8 transitions). Rules: Accepted-only tasks, assignee-required start, fail-needs-reason, rework idempotent per inspection. Tests: Production suites + concurrent-start conflict + cross-tenant blinds.

## G. QC, rework, approvals — VERIFIED COMPLETE
Routes: CaseDetail QC sections, design approvals/revision threads, Studio measurements. Endpoints: inspections + rework, approvals/pin, revision requests/resolve/reject, measurements CRUD. Services: `ProductionService` (QC), `DesignApprovalService` (immutable version snapshots + explicit pin), `DesignRevisionService` (terminal states), `StudioService` (server-recomputed distances, explicit mm assertion). No QC checklist catalog entity (per-task items — documented, not a gap). Tests: G09, M10, rework idempotency.

## H. Digital assets & files — VERIFIED COMPLETE (AV scanner gated P2)
Routes: asset lists/attach/download, Import center. Endpoints: upload/download/delete/attach, import preview/execute. Services: `DigitalAssetService` (allowlist→streaming 200MB cap→SHA→sniff→atomic move→version chain→soft-delete), `ImportService` (RFC-4180 subset, 2MiB/1000/32/2000 caps). Storage: tenant-prefixed keys, traversal-proof resolve. Tests: M07, sniff/spoof/traversal/cross-org suites.

## I. 3D viewer — IMPLEMENTED WITH LIMITATIONS (client-only by design)
Routes: Studio (lazy three.js chunk), Odontogram (derived chart component), ModelViewport. No server mesh parsing (points-only API). Limitations (documented, no fake claims): mouse-only measurement, no reduced-motion RAF gate, no mobile GPU validation, `MODEL_EXTENSIONS` vs registry duplication (P3). Tests: viewer unit/integration paths + e2e history (not re-run here).

## J. Notifications — NOT IMPLEMENTED (no system; do not advertise)
Zero entities/routes/workers. Closest seams: dev-inbox/test mailbox, fail-closed SMS. Decision required before any build (tracker selection recorded).

## K. Reports & analytics — VERIFIED WITH LIMITATIONS
Routes: Reports, Finance (forecast/ledger/PDF), Ops, Release. Services: Ops/DemandOutlook/SupplierIntel/CaseChart (counted-facts, capped, blind-404, no cross-org rollup). Tests: Ops/Demand/Supplier suites + export injection guards.

## L. Settings & configuration — VERIFIED COMPLETE (no generic engine by design)
Per-org: time zone, branches, roles/permissions, catalog/pricing/overrides, notification prefs explicitly absent (documented, not faked). No `OrgSetting` table (intentional — untyped settings engine rejected).

## M. Audit history — VERIFIED COMPLETE
Append-only `AuditEvents` (UQ EventId, no update/delete API), same-UoW enqueue, relay dispatch, reader + CSV export with formula-injection guard, retention windows undecided (decision open).

## N. Organization-level operations — VERIFIED COMPLETE
Ops health (DB/queues/storage/version/backup-honest-unverified), Release page (version + migration list + install guidance), memberless onboarding, ownership transfer. No second admin portal; no platform-admin capability (correctly absent).
