# Module 01 — Clinic Portal Implementation Inventory

Audit date: 2026-12-17. Source of truth: running application + repository tests +
live browser checks. Classification uses the Section 2 definitions:
`Existing and verified`, `Existing but incomplete`, `Broken`, `Missing`,
`Blocked by external dependency`.

| Area / item | Baseline classification | Final state | Evidence |
|---|---|---|---|
| Explicit clinic-user relationship via `DentistPortalScope` | Existing and verified | Verified; preserved | `DentistPortalScopeTests`, portal request middleware |
| Membership status (Active/Suspended/Removed) | Existing and verified | Verified; portal suspend/reactivate/remove added | `PortalAccountTests.Team_*`, `DentistPortalScopeTests` |
| Role assignment (portal-only ceiling) | Existing but incomplete (only 3 portal permissions, 1 seeded role) | Implemented: 10 portal permissions, 6 built-in presets, ceiling + anti-escalation | `PortalRolePresets`, `PermissionCatalog`, presets test |
| Invitations (create/expire/accept/revoke; single-use) | Existing and verified; clinic-team invite/revoke missing | Implemented portal invite/revoke; expiry/single-use preserved | `MembershipService.PortalInviteAsync`, team test (replay/revoke), existing scope tests |
| Membership history | Missing | Implemented audit-derived clinic history with actor/reason redaction | `GET /portal/team/history`, `PortalAccountTests.Team_*` |
| Clinic access control (server-side scope on every operation) | Existing and verified | Extended to profile, contacts, team, billing, approvals, shipments, preferences | Service gates + cross-clinic tests |
| Clinic onboarding | Existing but incomplete (no guided setup view) | Implemented real-data setup checklist + profile/contact/preferences editing | `/portal/profile`, presets test |
| Clinic dashboard (real metrics) | Existing but incomplete (3 client-derived counts; no receivables/approvals/recent) | Implemented real dashboard: active/awaiting/pending approvals/production/completed/open shipments/outstanding by currency/recent messages; each metric links to filtered records or worklist | `/portal/dashboard`, `PortalApprovalsPage`, `PortalShipmentsPage` |
| Clinic case list (search/filter/sort/pagination) | Existing but incomplete (status filter only) | Added scoped search (`q` case number/patient ref only), `sort` (due/newest/number), `bucket=active`, clinic scoping | `CaseStore.SearchPortalAsync`, search/bucket tests |
| Case creation + draft saving | Existing and verified | Preserved; four-step wizard with autosave drafts + review + duplicate warning | `PortalOrderPage`, `PortalPrescriptionTests` |
| Prescription submission (validation, duplicate prevention) | Existing and verified | Preserved | `PortalOrderValidator`, `PortalOrderPage`, tests |
| Case status tracking / customer-visible status | Existing and verified | Preserved; case detail status + tracking panel | `DentistPortalTests`, `PortalTracking` |
| Case detail & authorized history | Existing and verified | Preserved; breadcrumbs + invoice section added | `PortalCasePage`, `PortalPrescriptionTests` |
| File upload / drag-drop / mobile picker / preview / download | Existing and verified | Preserved; version metadata added to portal file contract and UI (v badge) | `PortalFile.Version`, `DentistPortalTests` version assertion |
| File validation & formats (incl. STL/OBJ/PLY) | Existing and verified | Verified allowlist + content sniffing (`model/stl`, `model/obj`, `model/ply`) | `LocalFileStore`, `DigitalAssetService` |
| Upload status | Existing and verified (honest busy/pending list; no fabricated progress %) | Preserved | `PortalCasePage`, `PortalOrderPage` |
| Design version viewing + approvals (exact version) | Existing and verified | Preserved; pending approvals worklist links to case approvals tab (`?tab=approvals`) | `DesignApprovalService`, `PortalCollaborationTests`, `PortalApprovalsPage` |
| Reject with reason / revision requests / decision history | Existing and verified | Preserved | `PortalCollaborationTests`, `PortalPrescriptionTests` |
| Invoice visibility + payment status | Missing for portal | Implemented read-only portal billing with draft exclusion, clinic scoping, internal field redaction, `outstanding` filter | `PortalBillingService`, `PortalInvoicesPage`, `PortalAccountTests.Invoices_*` |
| Case communication integration | Existing and verified (messages/notes + collaboration) | Preserved; reusable boundary for Module 02 (case notes + collaboration engines) | `PortalCollaborationTests`, `DentistPortalTests.Portal_Notes_*` |
| Clinic user management (portal side) | Missing | Implemented members/invitations/roles/status/history | `/portal/team` + API |
| Clinic settings (profile/contacts/preferences) | Missing | Implemented permitted field updates + contacts CRUD | `PortalProfileService`, `PortalProfilePage` |
| Notification preferences | Missing | Implemented per-membership preferences (M139), API, UI, dispatcher enforcement for outbox in-app notices | `PortalNotificationPreferenceService`, `PortalNotificationPreferenceTests`, integration test |
| Notifications inbox | Existing and verified (`PortalUpdates`) | Preserved in shell header | `/portal/updates`, `PortalUpdates.tsx` |
| Portal application shell | Existing but incomplete (no user profile chip, breadcrumbs, mobile nav only 2 tabs) | Implemented user chip (`/me/overview`), breadcrumbs, desktop nav + permission-aware 5-item mobile tab bar | `PortalShell` live browser checks |
| Role-aware navigation | Existing but incomplete | Implemented permission-gated invoices/team links and tab bar entries | live coordinator/billing checks |
| Mobile-first experience | Existing and verified for baseline pages; new surfaces built mobile-first | Validated 390×844 across fa/ar/en/de/ru with axe + overflow + touch-target checks | live Playwright audits |
| Localization (fa/en/ar/de/ru) | Existing but incomplete for new copy | Implemented 168 `portalAccountStrings` keys ×5 + 7 permission labels ×5 | `check-i18n`, `check-permissions`, parity tests |
| Security controls (IDOR/BOLA, cross-clinic/tenant, files, approvals, finance, invitations, mass assignment, state transitions) | Existing partly; new surfaces untested | Verified via integration + live tests; no unresolved critical/high defects in module scope | `PortalAccountTests`, `DentistPortalScopeTests`, `DentistPortalTests`, `PortalCollaborationTests` |
| Automated tests (unit/integration/frontend/e2e/responsive) | Partial | Units 861, targeted integration 39, frontend verify 452, live Playwright+axe; full-suite baseline failures remain documented | test logs |
| File version visibility | Missing in portal listing | Implemented `version` field + `v{n}` UI badge | `PortalService`, `PortalCasePage`, `PortalOrderPage` |
| Dashboard metrics link to records | Missing | Implemented clickable cards to filtered case list, approvals worklist, shipments list, outstanding invoices | `Portal.tsx`, live link checks |
| Upcoming deliveries / shipments view | Missing as a portal worklist | Implemented `/portal/shipments` + header/dashboard link | `PortalDeliveryService`, `PortalShipmentsPage` |
| Multiple clinic memberships per user in one org | Not supported by existing architecture (one active membership per user/org, one `DentistPortalScope` per membership) | Preserved architecture; documented boundary | `MembershipService.AcceptAsync`, `DentistPortalScope` PK |
| External email/push notification provider for clinic updates | Blocked by external dependency (SMTP/dev inbox only; no push channel) | Invitation emails work through existing delivery outbox/dev inbox; notification preferences cover in-app outbox notices only | `DeliveryDispatcher`, `DevInboxPaths` |

## Notes
- The full advanced Smart Prescription Template Builder is intentionally deferred
  to Module 03; Module 01 reuses the existing validated order/prescription intake
  and preserves its versioned schema boundary.
- Full Case Communication domain (threads/mentions/read state) is delivered as
  the existing portal collaboration + message infrastructure; the full
  Case Collaboration Center remains Module 02.
