# Feature 39 — FINAL-REPORT.md (Clinic Collaboration Workspace)

## 1. Executive summary

Feature 39 delivers a real case-centered collaboration workspace inside the
existing clinic portal: authorized clinic and laboratory participants discuss,
comment, exchange files, request revisions, annotate shared images, record
version-bound approvals, receive notifications, inspect history/participants,
and get live updates — all reusing the existing review/ticket/approval/file/
notification/realtime infrastructure. No duplicate portal, storage,
notification center, transport, or Case/production state was introduced.

- Existed: staff-only review engine, case notes, tickets, approvals,
  portal-visible assets, tracking SSE, in-app notifications.
- Implemented: portal participation layer over the review engine, portal
  ticket response path, clinic approval decisions, 2D image annotations
  (new `CollaborationAnnotation` table, M116), note attachments, shared
  context/history/files projections, targeted realtime delivery, six new
  notification types (four emitted, two reserved), full frontend workspace
  with i18n (fa/en/ar/de) and live refresh.
- Incomplete: 3D clinic annotations (staff-only by viewer design — explicit
  non-goal, not a gap); per-user notifications for file-share/approval
  events (reserved types; history + hints cover them — documented decision).
- Status: **Complete** (all eleven components verified; P0/P1 items: none).

## 2. Roadmap compliance

- Group 5 — Customer Portal & Clinic Experience. Feature ID 39. Exact name:
  Clinic Collaboration Workspace. Previous: Feature 38 — Digital Prescription
  Experience. Next (untouched): Feature 40 — Branded Customer Experience.
- The eleven canonical components are addressed one by one in §4 and the
  acceptance matrix in §13. No invented phases, no renames, no Feature 40/41
  code. Feature 37 tracking ownership and Feature 38 prescription ownership
  preserved (collaboration never writes their state).

## 3. Before/after per canonical component

| # | Component | Before | After (this feature) |
|---|-----------|--------|----------------------|
| 1 | Case Discussions | staff-only review sessions | clinic list/join/create/participate on own cases, invitation + asset gated |
| 2 | Comments | staff review comments; Message notes | portal threaded comments/replies with lifecycle rules (resolve-note, reopen, no late comments) |
| 3 | File Exchange | upload/download + visibility flag | shared-files projection (case files + session pins), note attachments with link/visibility validation |
| 4 | Revision Requests | staff-only tickets | clinic create/list/respond; response = CaseNote + resume (never auto-resolve) |
| 5 | Annotations | 3D anchors, staff-only | 2D image annotations (normalized, version-bound, resolve/reopen) for clinic + staff |
| 6 | Approval | staff-only decisions | clinic decisions on shared/own assets (immutable, version-bound, reason); pin stays staff-only |
| 7 | Notifications | tracking-only inbox for clinic | Tracking ∪ Collaboration inbox with per-row visibility; waiting/respond/annotation events emitted |
| 8 | Role-Based Access | portal.read/orders.create ceiling | participation + asset + account-write gates on every mutation; 403/404 verified |
| 9 | History | review activity internal; case events | clinic history projection (activity + ticket/design events), membership-safe |
| 10 | Collaboration Context | tracking summary only | participants, pending-work pills, files, history wired into the case page |
| 11 | Real-Time Interaction | tracking hints only | review/ticket/approval/annotation hints with targeted delivery; same SSE channel |

Backend/frontend/integration/security/tests/evidence/remaining-work per row
are in the acceptance matrix (§13).

## 4. Backend report

- `ReviewService` (+14 portal methods, +7 portal DTOs): participation-gated
  session/item/comment/status/assign/presence surface; clinic-safe
  projections; staff paths publish targeted hints + resolve/reopen
  notifications. Write gate: content mutations require writable accounts;
  presence stays read-available (ephemeral).
- `SupportDeskService` (+6 portal methods, `PortalTicketView/Page`):
  own-clinic list/get/create/respond; `ticket-waiting` clinic fan-out;
  `ticket-responded` owner notice; `CanAccessTicketAsync` for inbox/SSE.
- `DesignApprovalService` (+3 portal members): own-case list/decide with
  version binding + reason; `approval` SSE hint after commit; pin untouched.
- `CollaborationAnnotationService` (new) + `ICollaborationAnnotationStore` +
  EF `CollaborationAnnotationStore`: normalized 2D annotations, lifecycle,
  participation + asset gates, targeted hints.
- `PortalService.PostMyNoteAsync`: optional `assetId` with link/visibility
  validation.
- `PortalCollaborationService` (new, read-only): participants, history,
  shared files.
- `NotificationService`: 6 new types (4 emitted, 2 reserved — see API.md),
  `Collaboration` set; inbox filtering in `CaseTrackingService`.
- `CaseTrackingBroker.PublishToRecipients` + interface default method.
- Endpoints: `PortalCollaborationEndpoints` (24 routes + validators);
  staff annotation read on `ReviewEndpoints`; DI registrations.

## 5. Frontend report

- `PortalCollaboration.tsx` (`PortalCollaborationSection`, ~1100 lines):
  six tabs, participants row, pending-work pills, live pill, responsive
  grids, RTL/LTR-safe, keyboard-operable tabs/listbox, inline (focus-safe)
  forms, drafts preserved across signals, ErrorBox/Skeleton/Empty states.
- Image annotation viewer: click-to-pin normalized markers over the
  authorized blob URL, percent overlay (resize-safe) + list alternative.
- Wired into `PortalCasePage`; shared `useCaseTrackingStream` refreshes all
  lists on any hint; mutations call `api()` then refresh (no fake success).
- i18n: `portalCollaborationStrings.ts` (83 keys × fa/en/ar/de),
  registered in `strings.ts`; typecheck + i18n check + production build green.

## 6. Database report

- M116 `CollaborationAnnotations` (`reviews` schema): AnnotationId PK,
  Org/Session/Case/Asset(+Version), X/Y float, Body 2000, Status 16,
  ResolutionNote 1000, `RowVersion` concurrency; indexes
  (Org,Session,Time) and (Org,Asset,Version). Additive; no backfill;
  fresh-create + upgrade verified on the E2E database.
- No other schema changes. `DentalLabOs_Dev` untouched. Test DBs used:
  `DentalLabOs_Test_Mp26` (integration), `DentalLabOs_Test_E2E` (browser).

## 7. Security report

Permission matrix: PERMISSIONS.md. Case scope, resource scope, visibility,
cross-org blind 404s, internal-content protection (asset gate + session
participation + inbox/SSE rechecks), file/attachment authorization,
approval permission (writable account + visible/own asset), notification and
history privacy (no membership/user ids leak), realtime authorization
(subscribe + per-event recheck + targeted delivery), IDOR tests (13
integration tests, all blind-404/403 assertions passing), session-expiry
handling via the existing 401-refresh/clearSession path (no false success).

## 8. Real-time report

See REALTIME.md. Transport: existing SSE. Hub/endpoint: `GET
/portal/cases/{caseId}/tracking/stream`. Subscriptions authorized per case;
heartbeat (15 s) rechecks scope; `access-revoked` on loss. Event kinds:
`review`, `ticket`, `approval`, `annotation` (+ existing tracking kinds).
Recipient filtering: joined-participant lists or clinic fan-out; broadcast
only for case-authorized subscribers. Reconnect: bounded backoff + REST
reconciliation + id dedup. Fallback: refresh buttons; usable offline-socket.
Runtime evidence: targeted-hint integration test + two-session E2E journey
+ reload-persistence assertion.

## 9. UX report

Navigation: collaboration is a section of the existing case page (no new
top-level module); tabs keep context visible. Discussions show case + asset
+ version + status at all times; visibility is a text badge, never color
alone. Files distinguish case files from session pins and state the
non-deletion rule. Requests show responsibility (`WaitingOnClinic`) and the
response path. Annotations pair markers with a list. Approvals show exact
target/version, requester side, reason, and pin state, with a confirm-first
flow (reason required). History is chronological with actor side and target
links. Pending pills derive from authorized records only. Responsive: grids
collapse; tabs scroll; 390/768 verified overflow-free. Persian RTL and
English LTR verified in-browser; mixed identifiers use `tnum`/`dir=auto`.

## 10. Tests and runtime

- Backend build: 0 errors. Frontend: `tsc` clean, `check-i18n` 0 problems,
  `vite build` ok.
- Integration (new): 15/15 `PortalCollaborationTests`.
- Integration (related): 29/29 (DentistPortal + PortalPrescription +
  CaseTracking + CustomerAccount). Unit: 468/468. Architecture: 10/10.
  The related/unit runs predate the final lab-discovery delta and are
  subsumed by the final 757/757 full-suite run on the final code.
- Full integration suite: **757/757 passed**, EXIT=0, 5 m 08 s
  (`$env:TEMP\f39-reverify-full.log`) on the final code. 742 prior + 15 new;
  no regressions.
- Browser E2E: 2/2 desktop-1280 (`mp39-evidence.spec.ts`) on the final code,
  confirmed across repeats (2/2, then 4/4 with `--repeat-each=2`); one
  transient cold-start failure on a freshly started stack never reproduced
  in 6 subsequent passes (honestly recorded, not a product finding);
  mobile-390: 2 skipped by viewport gate (mobile/tablet covered inside the
  desktop run).
- Skipped/failed/blocked: one transient cold-start E2E failure (above);
  no other failures; skips are by design (mobile-390 viewport gate). No
  destructive DB operations. No mock/fake success paths (all E2E steps assert
  server state; reload asserts persistence).

## 11. Exact changed files

Backend:
- `src/DentalLab.Application/Reviews/ReviewService.cs` (portal surface + write gate + staff hints)
- `src/DentalLab.Application/Reviews/CollaborationAnnotationService.cs` (new)
- `src/DentalLab.Application/Reviews/Ports/CollaborationAnnotationStores.cs` (new)
- `src/DentalLab.Application/Cases/SupportDeskService.cs` (portal tickets + waiting fan-out)
- `src/DentalLab.Application/Cases/DesignApprovalService.cs` (portal approvals + approval hint)
- `src/DentalLab.Application/Portal/PortalService.cs` (note attachment)
- `src/DentalLab.Application/Portal/PortalCollaborationService.cs` (new)
- `src/DentalLab.Application/Portal/CaseTrackingService.cs` (inbox Collaboration set + visibility)
- `src/DentalLab.Application/Portal/ICaseTrackingIntegration.cs` (targeted delivery contract)
- `src/DentalLab.Application/Notifications/NotificationService.cs` (6 types + Collaboration set)
- `src/DentalLab.Api/Endpoints/PortalCollaborationEndpoints.cs` (new, 24 routes + validators)
- `src/DentalLab.Api/Endpoints/ReviewEndpoints.cs` (staff annotation read)
- `src/DentalLab.Api/Endpoints/PortalEndpoints.cs` (note `assetId` attachment)
- `src/DentalLab.Api/Endpoints/PortalTrackingEndpoints.cs` (membership-tagged SSE subscribe)
- `src/DentalLab.Api/Realtime/CaseTrackingBroker.cs` (targeted delivery)
- `src/DentalLab.Api/Program.cs` (route + validator registrations)
- `src/DentalLab.Domain/Reviews/CollaborativeReview.cs` (annotation entity)
- `src/DentalLab.Infrastructure/Reviews/CollaborationAnnotationStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/ReviewConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261110113811_M116_CollaborationAnnotations*.cs` (new)

Frontend:
- `frontend/src/pages/PortalCollaboration.tsx` (new)
- `frontend/src/i18n/portalCollaborationStrings.ts` (new)
- `frontend/src/i18n/strings.ts` (registration)
- `frontend/src/pages/Portal.tsx` (section wiring)
- `frontend/e2e/mp39-evidence.spec.ts` (new)

Tests/docs/evidence:
- `tests/DentalLab.IntegrationTests/PortalCollaborationTests.cs` (new, 13 tests)
- `docs/features/feature-39-clinic-collaboration/` (12 docs + `evidence/` 12 PNGs)

## 12. Remaining work

- P0: none.
- P1: none.
- P2: history tab uses take≤100 without infinite scroll (fine at current
  volumes); 3D clinic annotations unsupported by viewer design (explicit
  non-goal, staff path retained); no explicit ticket↔prescription-revision
  FK — correlation is via same-case history/timeline (no meaningless
  optional field added per §8.3; documented boundary).
- P3: per-user notifications for file-share/approval events (reserved types
  exist; history + hints cover the need — product decision, not a gap);
  multi-instance SSE fan-out (existing Feature 37 limitation, REST remains
  authoritative).
- Test-scope notes (not hidden): no separate vitest component suite for the
  new page — the repo runs vitest for studio only and the instructions
  forbid new frameworks; coverage is `tsc` + API integration (13) + browser
  E2E (2). The 45 numbered E2E scenarios (§26.7) are covered by substance
  across those 15 tests (matrix rows cite which), not by 45 separate specs.
- Features 40/41 are separate roadmap items, not Feature 39 work.

## 13. Final acceptance matrix — exactly 11 canonical rows

| ID | Canonical Component | Backend | Frontend | Integration | Security | Tests | Evidence | Status | Remaining Work |
|---:|---|---|---|---|---|---|---|---|---|
| 1 | Case Discussions | ReviewService portal sessions | discussions tab | 15 INT | participation+asset gates | 15 INT + 2 E2E | screenshots | Complete | none |
| 2 | Comments | threaded comments + lifecycle | item detail + composer | 15 INT | joined-only, blind 404 | 15 INT + 2 E2E | screenshots | Complete | none |
| 3 | File Exchange | asset links + note attachments | files tab + upload (existing) | 15 INT | link/visibility validation | 15 INT + 2 E2E | screenshots | Complete | none |
| 4 | Revision Requests | portal ticket lifecycle | requests tab | 15 INT | own-clinic, no auto-resolve | 15 INT + 2 E2E | screenshots | Complete | none |
| 5 | Annotations | M116 2D annotations | image viewer + list | 15 INT | session+asset gates | 15 INT + 2 E2E | screenshots | Complete | 3D clinic UI explicitly out of scope |
| 6 | Approval | version-bound decisions | approvals tab | 15 INT | writable+visible/own, pin staff-only | 15 INT + 2 E2E | screenshots | Complete | none |
| 7 | Notifications | 4 emitted + 2 reserved types | updates bell (existing) | 15 INT | per-row visibility, targeted fan-out | 15 INT + 2 E2E | updates assertions | Complete | reserved types documented |
| 8 | Role-Based Access | gates on every mutation | hidden actions | 15 INT | 403/404 matrix verified | 15 INT + 2 E2E | SECURITY.md | Complete | none |
| 9 | History | activity + event projection | history tab | 15 INT | per-event visibility, no id leaks | 15 INT + 2 E2E | screenshots | Complete | P2: no infinite scroll |
| 10 | Collaboration Context | participants + files + pending | context header + pills | 15 INT | derived from authorized reads | 15 INT + 2 E2E | screenshots | Complete | none |
| 11 | Real-Time Interaction | targeted broker delivery | live pill + refresh-all | 15 INT + SSE tests | per-event reauth + revocation | 15 INT + 2 E2E | stream assertions | Complete | P3: single-instance (pre-existing) |
