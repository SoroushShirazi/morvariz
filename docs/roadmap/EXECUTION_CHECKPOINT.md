# Execution checkpoint (generated)

- Generated records: 5000 (P0001–P5000)
- VERIFIED: 773 (domains D01–D04, D06, D09 + D07 case/attachment capabilities, D10 7/10 asset capabilities, D45 rate-limit API slices — with embedded evidence)
- BLOCKED: 126 (external credential/device/vendor gates with reasons)
- PLANNED: 4101
- Next: run `node scripts/validate-roadmap.mjs`; then implement lowest-ID READY/PLANNED phases in dependency order.




















## P0 authentication blocker — IMPLEMENTED + VERIFIED (2026-10-19)

- Symptom: register 201 then repeated identical 401s (unconfirmed strikes burned lockout; correct password kept failing).
- Fix: unconfirmed rejections no longer record lockout strikes (AuthService split, generic client error preserved); register shows pending-confirmation state; neutral lockout hint on login.
- Evidence: backend 89/89 (incl. Unconfirmed_Retries_Do_Not_Lock_Account, Confirmed_Wrong_Passwords_Still_Lock_Account); E2E register-pending journey green; live matrix (identifier variants, confirm, lockout) verified. Relevant phases D03 lockout slices P0271–P0280: VERIFIED.
- Standing: no product-code changes needed beyond this turn; next ready work: D07 intake slices in dependency order (require M06 backend scope per roadmap).

## M06 Cases & rate limiting — IMPLEMENTED + VERIFIED (2026-10-20)

- Scope: D07 capabilities case-ids, prescription-capture, intake-validation, tooth-notation,
  materials-shade, due-dates, duplicate-prevention, revisions, incomplete-flow (90 phases;
  only attachments stays PLANNED) + D45 rate-limit API slices (P4444, P4448, P4450).
- Delivered: `cases` schema (Cases/CaseLines/CaseRevisions/CaseEvents, M06_Cases migration),
  CaseService (intake, draft correction, submit/accept/reject/revise/cancel/complete/assign,
  snapshots, history), 16 case endpoints, cases UI (queue + intake + detail + draft edit +
  history), rate limiting (auth-login/auth-register policies, 429 problem+json).
- Design held: Administrator role keeps NO case powers by default (M04 escalation test
  untouched); owners bypass; explicit grants unlock case work (M06 least-privilege test).
- Evidence: backend 108/108; E2E 70/70 (incl. cases journey, desktop+mobile); tsc + builds green.
- Still PLANNED in D07: attachments (needs file API — next slice). Rush pricing weight waits
  on OQ-B03 (no surcharge invented).

## 503 incident — root cause and repair (2026-10-20)

- Reported: register/login returned HTTP 503 and the owner could not enter the product.
- Revalidated live: API `:5199` live/ready/info all 200; Vite `:5173` proxied info 200; direct
  and proxied register both 201. The 503 was therefore NOT a dead upstream this time.
- Actual root cause (log evidence, `dentallab-20261020.log`): a canceled request's SQL batch
  ("Operation cancelled by user" / "batch is aborted … abort signal sent from client") was
  classified by `GlobalExceptionHandler` as any-`SqlException` → **503 dependency-unavailable**,
  and the handler then threw `OperationCanceledException` while writing the error onto the
  already-aborted response ("exception was thrown attempting to execute the error handler").
  Browser navigation/reload/double-submit produces exactly this, so a healthy system looked dead.
- Second real defect: `AuditLogHandler` used check-then-insert on `UX_Audit_Event`, so concurrent
  deliveries raced into duplicate-key `SqlException` (5 occurrences in the log) — also a 503 source.
- Fix: `DatabaseFailureClassifier` (Infrastructure, unit-tested) separates client cancellation /
  conflict (2601,2627,547,1205 → 409) / genuine connectivity-timeout (→503) / unknown (→500).
  Handler returns without writing on abort; `ProblemFactory.WriteResponseAsync` refuses on
  aborted-or-started responses and swallows transport exceptions. Audit sink relies on the unique
  index and treats a duplicate as idempotent success.
- Verification: 12-request abort storm → **zero** new "Unhandled exception" entries (previously one
  per abort); `FailureHandlingTests` 8/8; full suites green.

## M06 frontend completion + auth journey (2026-10-20)

- Cases UI was already routed (`/org/:orgId/cases`, `cases/:caseId`) and is now covered by the
  real-browser `cases.spec.ts` journey; the E2E suite counts were re-measured, not assumed.
- New defect found by the journey: the documented "create first org → re-login" flow failed with
  a misleading `authentication.failed`, because the API client attached the stale **memberless**
  bearer to `/auth/login` and the membership middleware rejected it before the handler ran.
  Fixed in `frontend/src/api/client.ts` (anonymous auth calls never send Authorization).
- Development confirmation journey: `ConfirmEmailPage` (`/confirm-email`) redeems the real token;
  Register shows the truthful pending state plus a dev-only "local dev-inbox" action backed by
  `GET /api/v1/dev/confirmation/{userId}` mapped **only** in Development (flag `DevTools:Enabled`).
  Production is 404 by construction; no auto-login, no confirmation bypass.
- Also fixed: `<button>` nested inside `<Link>` swallowed navigation on the confirm screen.
- Evidence: `confirm-journey.spec.ts` green (register → pending → confirm → login → org → refresh →
  logout → denied → re-login).

## M07 files & digital assets — IMPLEMENTED (2026-10-20)

- Scope: D07 `attachments` (10 phases) + D10 capabilities upload-validation, secure-storage,
  metadata, checksums, case-links, access-control, deletion (70 phases). D10 `versions`,
  `retention`, `processing-queue` remain PLANNED — not implemented, not claimed.
- Delivered: `files` schema (`DigitalAssets`, `CaseAssetLinks`, `M07_DigitalAssets` migration,
  Test 6/6), `DigitalAssetService` (streaming upload → IFileStore, SHA-256, attach/detach with case
  events, authorized download, soft delete that removes bytes), 6 endpoints under
  `assets.read/upload/download/delete`, case-detail Files panel (upload/list/download/delete).
- Reuse over duplication: the existing `IFileStore`/`LocalFileStore` (allowlist + size cap +
  magic-byte sniffing + tenant-prefixed keys) is used as-is; no second storage stack.
- Security: cross-org ids are blind 404s (tested for metadata, download, list, delete, attach);
  anonymous download 401; duplicate attach 409; rejected type and spoofed PNG refused.
- Evidence: `M07AssetTests` 5/5, `files.spec.ts` green (real bytes round-trip, reload persistence,
  401 anonymous, delete → 404, cross-org 404); backend 121/121; E2E 74/74; tsc + builds green.
- Not implemented: asset versioning, retention policy/job, preview/processing queue, 3D metadata
  extraction; Studio still loads only the bundled sample + local file.

## M10 Studio: real case geometry + persisted surface measurements

- Scope: the Studio now opens the case's own M07 asset (authorized download, parsed in-browser),
  computes real geometry stats from that mesh, measures between two surface clicks by raycasting
  the actual triangles, and persists measurements per case + asset in SQL (`studio.CaseMeasurements`).
- Delivered: `CaseMeasurement` domain root + `studio` schema migration `M10_StudioMeasurements`;
  `StudioService` with `design.read`/`design.upload` permissions, org + case re-checks, an
  "asset must be attached to this case" rule (foreign/cross-case ids are blind 404s), server-side
  distance recomputation (a client cannot declare a distance its own points deny), and case events
  + audit rows on create/delete. Endpoints: `GET/POST /cases/{caseId}/measurements`,
  `DELETE /cases/{caseId}/measurements/{id}`.
- 3D file intake: `model/stl` and `model/obj` are now accepted by the existing `IFileStore` with
  structural sniffing (binary STL header + exact facet length, or ASCII `solid`/`facet`; OBJ must
  declare `v`/`f` geometry). Extension alone is never trusted. Because no malware scanner exists,
  these are limited to inert geometry formats and remain private, authenticated downloads.
- Real bugs fixed in the viewport: geometry swap re-ran on every render because the stats callback
  was an inline arrow (now refs); preset/fit targets used the pre-centering local center (now
  world center); new models did not auto-fit (now they do) and near/far planes follow model size.
- Honest units: STL/PLY/OBJ carry no physical unit, so distances render as model units (`u`)
  unless the operator explicitly asserts "this model is in millimetres"; that assertion is stored
  and shown as `mm`, and is never inferred from the file.
- Evidence: `M10StudioTests` 5/5 (roundtrip + server distance, foreign asset 404, NaN/Infinity/
  degenerate rejection, delete leaves asset bytes intact, STL/OBJ sniffing);
  `studio.spec.ts` green on desktop + mobile (upload real STL -> load -> 1 triangle/real extents ->
  two surface clicks -> save -> reload -> recovered -> tenant 404 -> delete leaves asset).
  Backend 126/126 (26 unit + 4 arch + 96 integration); E2E 76/76; tsc + both builds green.
- Not implemented / not claimed: D11 stays PLANNED because `large-mesh-perf`, `comparison`,
  `load-progress` and full `mesh-checks` (holes/normals/components diagnostics) are still missing.
  Also missing: Web Workers (parsing is on the main thread), decimation/LOD, landmark/annotation
  entities, margin/preparation curves, segmentation, and any CAD/mesh-repair operation. Roadmap
  counts are unchanged on purpose - a shipped slice is not a whole inspection domain.


## Case Preflight: deterministic readiness checks (2026-10-20)
- Scope: a rule-based preflight over persisted case data (no AI, no clinical judgement). Each finding carries a stable code, severity (blocker/warning/info), optional reference and detail; the API never returns UI strings, so all four languages translate the same codes.
- Backend: `CasePreflightService` (Application/Cases) + `GET /api/v1/cases/{id}/preflight` under `cases.read`. Rules: closed case, empty/cancelled lines, invalid FDI tooth, missing shade, non-positive quantity, missing/retired catalog item (snapshot-aware), accepted-without-snapshot integrity, no files, files-without-3D-model, empty asset, no due date, overdue (with day count), rush without due date, due-before-created, accepted-unassigned, possible duplicate (same clinic + patient ref). Cross-org ids are blind 404s.
- Frontend: a `Case readiness` panel on the case detail screen with a Ready/Blocked verdict, blocker/warning counts and severity chips; refreshes after status transitions and after upload/delete of a file. 25 new keys x 4 languages.
- Evidence: `PreflightTests` 6/6 (minimal draft ready with warnings; legacy invalid tooth blocker; closed case blocked; attached STL clears asset findings; overdue reports 3 days; foreign case 404); `preflight.spec.ts` green (real STL upload clears the warning; API cancel turns the panel Blocked); backend 132/132; E2E 110/110; tsc + build clean; i18n audit PASS (361 keys x 4).
- Not claimed: geometric/clinical validity of the scan (no mesh analysis here), malware scanning, AI findings, and any automatic blocking of submissions beyond the existing intake validation.

## Dental chart: FDI odontogram from persisted case lines (2026-10-20)
- Decision: no new chart/patient table was invented. The odontogram is a projection of the existing CaseLine source of truth (tooth, catalog item, shade, material, quantity, status) plus case assets, so acceptance and lab work stay on one model.
- Backend: `CaseChartService` + `GET /api/v1/cases/{id}/chart` (`cases.read`). Emits the full FDI catalog (32 permanent + 20 deciduous), maps each line to its tooth with real catalog code/name, reports tooth codes outside the catalog as `unmappedLines` instead of dropping them, and keeps file counts at case level because the domain has no per-tooth asset link. Tenant/unknown ids are blind 404s.
- Frontend: `Odontogram` component with quadrant groups (UR/UL/LR/LL), anatomical ordering that does not mirror with UI direction, filled teeth = has recorded items, selected-tooth detail panel (catalog item, shade, quantity, status, file count) and an explicit `No item is recorded on this tooth` state. Integrated into the case detail screen; refreshes with the case. 16 new keys x 4 languages.
- Honest semantics: an empty tooth means 'nothing recorded', not 'healthy'; no findings, surfaces, clinical statuses or treatment-plan transitions are claimed.
- Evidence: `DentalChartTests` 4/4 (52-tooth catalog, line mapping with catalog data, deciduous/unmapped handling, tenant 404); `dental-chart.spec.ts` green on desktop + mobile (2/2); backend 136/136; E2E 112/112; tsc + build clean; i18n audit PASS.
- Not implemented (not claimed): Patient/EMR workspace, visits, follow-ups, vitals, investigations, per-tooth findings/surfaces, treatment-plan items with pricing, printing, and doctor portal access.

## Treatment lines and chart-to-order link (2026-10-20)
- Decision: in this architecture the Case IS the laboratory order, and CaseLine IS its order item. No second Order entity was created; the treatment plan is a server-derived view of the same lines.
- Backend: `CaseService.AddLineAsync` + `POST /api/v1/cases/{id}/lines` (`cases.update`). Draft-only, reuses the existing FDI/shade/catalog validation, enforces the 64-line cap, rejects a duplicate (same tooth + catalog item among active lines) with 409, writes a case event + audit row.
- Chart payload now carries server-side counts (`caseStatus`, `activeLines`, `cancelledLines`, `canAddItems`) so tab counters are not computed from partial client data.
- Frontend: Treatment plan section on the case detail screen with Planned/Completed/All/History tabs, tooth filter tied to the odontogram, an Add-treatment dialog (catalog-backed) and history from real case events. The old lines section now renders only for accepted/completed cases, where immutable price snapshots and per-line cancellation still apply (no duplicate list for drafts).
- Evidence: `DentalChartTests` 7/7 (add persists and updates the chart; duplicate 409; non-draft rejected; catalog/mapping/tenant cases); `dental-chart.spec.ts` green on desktop + mobile including add + duplicate conflict + reload persistence; backend 139/139; E2E 112/112; tsc + build clean; i18n audit PASS.
- Known flake: one integration test failed once in a full-solution run and passed on immediate rerun and on the following full run (shared test DB reset race); not hidden.
- Not implemented: per-tooth findings/surfaces, clinical statuses, visit/vitals/investigations, treatment-plan pricing beyond existing snapshots, printing, doctor-portal view.

## Chart hardening: DB duplicate guard, test-isolation fix, navigation proof (2026-10-20)
- Duplicate rule moved from check-then-insert to a filtered unique index `UX_CaseLine_Org_Case_Tooth_Item_Active` on cases.CaseLines (OrgId, CaseId, Tooth, CatalogItemId where Status = Active); cancelled lines may still repeat a tooth+item. `AddLineAsync` translates the 2601/2627 violation into the same 409 as the sequential pre-check (existing `EfUnitOfWork` -> `ConcurrencyConflictException` pattern). Migration `M13_CaseLineActiveUnique` applied to Test and Dev; both DBs verified free of conflicting rows before applying. The 64-line cap remains application-enforced (documented residual race, bounded impact).
- Test flake root-caused (not re-run-and-hoped): `TestDatabaseSetup.ResetAsync` respawned only 6 of 9 business schemas, so `cases`/`files`/`studio` rows leaked across tests. All 9 schemas now reset together. Backend suite green on two consecutive full runs (140/140 each).
- Reachability proven end-to-end: new `chart-navigation.spec.ts` walks the real path (sidebar Cases link, or the mobile More drawer, into the list, into the detail) and exercises tooth selection, add-treatment, duplicate conflict, reload persistence and the preflight verdict on the same screen.
- Minor fixes from the same pass: singular/plural chart count (`chartWithItemsOne` x4 languages), filter-chip aria-label, one dead key removed, Members `Status` header translated.
- Evidence: `DentalChartTests` 8/8 (incl. 6-way parallel duplicate race -> exactly 1 row + 5 conflicts); E2E 114/114 (desktop+mobile); backend 140/140; tsc + build clean; i18n audit PASS (387 keys x 4).
- Not implemented: per-tooth findings/surfaces, visits/vitals/investigations, treatment pricing beyond snapshots, printing, doctor portal.

## Work queue: assignee + due-date filters over the case search (2026-10-20)
- Decision: no new entity. The queue is a filtered view of the existing Case search (assignee comes from the existing `AssignedMembershipId` + `cases.assign` path; due windows are computed server-side from whole days).
- Backend: `SearchAsync` accepts `assignedTo` ("me" = caller membership, "unassigned", or a membership id; foreign/unknown ids filter to empty, never leak) and `due` ("overdue" | "today" | "week"). New query params validated by `CaseQueryValidator`; permission stays `cases.read`; pagination/sort contract unchanged.
- Frontend: `/org/:orgId/queue` route + sidebar/drawer nav entry with assignee/due/status filters, server-side totals, pagination and links to case detail. 13 new keys x 4 languages.
- Evidence: service-level filter tests (mine/unassigned/overdue/today/foreign/garbage); `queue.spec.ts` green on desktop + mobile (assign via API, filter in UI, open detail from a row); backend 141/141; E2E 116/116; tsc + build clean; i18n audit PASS (400 keys x 4).
- Known transient: one integration failure in a full-solution run (name not captured by the console logger), green on the immediate rerun and on three subsequent full runs (141/141 x3); the earlier proven Respawn leak is already fixed, so this is recorded as unreproduced, not as a product defect.
- Not implemented: task entities, production stages, QC inspections, scheduling, notifications for assignments.

## Landing premium rebuild: journey, tour, AI, problems, roles (2026-10-20)
- Kept the existing page/route/design tokens; extended in place. New sections: problems (4 editorial rows), interactive 8-step order journey with Live/Partial badges (submit/accept/complete live, stage QC + dispatch planned), 6-tab product tour with distinct illustrative previews and real /login CTAs, AI section (live rule-based preflight vs clearly-badged concept previews with "no model connected"), 5 roles with live/planned badges, +3 FAQs (case-vs-order, AI scope, evaluation path).
- Honesty preserved: demo-labeled previews, no customer logos/counts/ROI/testimonials/certifications, vendor-free integration list, QC/production-stage claims stay "planned".
- i18n: +84 keys x 4 languages (485 total x 4); tsc enforces parity; check-i18n PASS.
- Fixes from verification: header nav breakpoint moved to 1400px (8 German labels overflowed at 1280); German singular/plural verified.
- Evidence: `landing.spec.ts` 26/26 (journey interaction + keyboard, tour tabs + arrows + CTA href, AI live/preview separation, anchors, mobile menu, 4-width overflow, fa/de fonts); full E2E 122/122; backend 141/141; tsc + build clean.
- Not done: standalone /platform|/security pages, demo-request backend (CTA goes to real register), pixel-baseline visual regression, app-shell restyle.

## Case notes: append-only production commentary (2026-10-20)
- Decision: no workflow duplication. Notes never mutate case state; they are timestamped evidence (author + body + time) on the existing Case aggregate. New `cases.CaseNotes` table via `M14_CaseNotes` (Test + Dev applied); no edits, no deletes.
- Backend: `AddNoteAsync` (`cases.update`, body 1-2000 else 422) + `ListNotesAsync` (`cases.read`); `GET/POST /cases/{id}/notes` with 201 + Location; cross-org ids are blind 404s; every add writes an audit row.
- Frontend: Notes section on the case detail screen (add form with double-submit guard, chronological list with localized timestamps, loading/empty/error states); 4 keys x 4 languages.
- Evidence: service test (append/list/empty+oversize 422/tenant 404); `notes.spec.ts` green (two notes via UI, reload persistence, API list order, empty-body 422); backend 141/141; E2E 124/124; tsc + build clean; i18n audit PASS.
- Regression caught honestly: the new notes field collided with the revise-form field in `cases.spec.ts` (both match /Note/); fixed by scoping the journey test to the revision disclosure, not by weakening it.
- Not implemented: note editing/deletion (by design), tasks, production stages, QC records, notifications.

## M08 production workflow, tasks, QC and rework (2026-10-20)
- Decision: no parallel Order/Workflow universe. ProductionTask and QualityInspection are bound to the Case aggregate; production starts at acceptance (tasks/inspections require Accepted cases); notes stay commentary-only.
- Backend: `ProductionService` (task lifecycle Open->InProgress->Blocked->Completed/Cancelled with assignee/note/reason guards, assignment to active org members, append-only inspections with mandatory fail reasons, idempotent per-inspection rework creation, rowversion concurrency -> 409). 12 endpoints (`/cases/{id}/tasks|inspections|inspections/{iid}/rework`, `/tasks/{tid}/start|block|unblock|complete|cancel|assign`, org-level `/orgs/{orgId}/tasks` search). Migration `M15_ProductionTasksAndInspections` (Test + Dev).
- Frontend: Production section on case detail (task create/assign/start/block/resume/complete/cancel, inspection record with verdict+reason, rework creation from fails, history-linked); Tasks tab on the Work queue (assignee/status filters, server totals). 34 keys x 4 languages.
- Evidence: `ProductionTests` 8/8 (lifecycle, guards, QC history, rework idempotency, tenant 404, permission denial, concurrent-start conflict); `production.spec.ts` 4/4 incl. full QC-fail -> rework -> reinspect loop with history preservation; backend 150/150; E2E 128/128; tsc + build clean; i18n audit PASS.
- Honest gaps fixed en route: Playwright substring name matching bit twice (scoped locators, not weaker tests); journey reason-field collision scoped to the status section; mobile drawer navigation for the queue.
- Not implemented: notifications, scheduling/calendar, production stages beyond tasks, finance/inventory/doctor portal/AI provider.

## Operations overview on Home + URL-driven queue filters (2026-10-21)
- Decision: no new endpoints. Home composes five existing server-side totals (open/overdue/week cases, my tasks, unassigned open tasks; pageSize=1 keeps payloads tiny) into an Operations section whose cards deep-link to the matching filtered queue. Queue initializes all filters from URL params so shared links reproduce the same view.
- Honesty updates: the planned-domains strip no longer lists Production (tasks/inspections/queues are live); Quality/Finance/Inventory/Delivery stay planned. Week window is labeled as including overdue (matches the `due=week` contract).
- i18n: 12 keys x 4 languages.
- Evidence: `dashboard.spec.ts` operations test (seeded case+assigned task, exact figures, overdue/my-tasks drill-downs land on filtered URLs with data); backend 150/150; E2E 130/130; tsc + build clean; i18n audit PASS.
- Not implemented: finance/inventory/portal/AI provider/notifications/scheduling/reports.
\

## M18 Language-aware error system (2026-10-21)
- Backend: ApiLocales (explicit ?locale=/X-Locale > Accept-Language > en fallback; no invented user/org preference columns) + ErrorTitles (8 codes x 4 locales). ProblemFactory localizes title, adds locale + detail + structured errors to the contract; code/correlationId/status unchanged. All 6 endpoint Fail() paths + ValidationFilter (per-field errors dict) + rate-limit/401/403/404 paths flow through it. No migration, no new model.
- Frontend: client sends Accept-Language on every call (incl. upload/download/refresh); new i18n/errors.ts interpreter resolves user text from stable code (unknown -> safe fallback; transport/TypeError/timeout patterns -> errNetwork/errTimeout; authored client Errors stay verbatim). ErrorBox renders one localized message + field names + muted correlation ref; backend prose is never displayed. 15 keys x 4 languages (547 total).
- Audit: check-i18n.mjs now fails on raw problem.title/detail outside client+errors, on quoted new Error() literals (provider/bootstrap invariants allowlisted), and counts CODE_TO_KEY usages.
- Evidence: ErrorLocalizationTests 11/11 (fa/en/ar/de titles, fallback, explicit-wins, 422 field errors, no internals); errors-i18n.spec 12/12 (per-locale login 401, bogus-case 404 with live fa->de->ar switches incl. mobile drawer, offline errNetwork + retry recovery); backend 161/161; E2E 142/142; tsc/build clean; i18n audit PASS.
- Landing: kept as-is (audit: already meets honesty/responsive/RTL rules); local problem->concern rename only (removes ambiguity with API problems).
- Not implemented: finance/inventory/portal/AI provider/notifications/scheduling/reports.
\
\

## M19 Audit refresh + mutation-hygiene slice (2026-10-21)
- Phase 0: repo mapped via parallel exploration (backend endpoints/entities/services/schemas/migrations/auth/error-contract; frontend routes/pages/i18n/tests/docs). Baseline on current tree: build 0/0, backend 161/161, tsc clean, i18n audit PASS, E2E 142/142 (post-change run, zero regressions). No P0 open.
- Docs: capability-map.md statuses corrected to [V]/[P]/[D]/[-]/[B] with evidence (was all [D]/[F]); gap-analysis.md dated addendum superseding the stale 0% verdict where proven. No duplicate docs created.
- Code: removed dead Stat/Toasts/useToasts from ui.tsx (Timeline retained, in use); unified 4 per-page run() copies into useMutation() (busy+error+refresh-on-success) across Members/Governance/ClinicDetail/CatalogItemDetail. AUD-005 documented as service-enforced-by-design; AUD-006 accepted low-risk.
- Evidence: backend 161/161 re-ran; E2E 142/142 incl. members/invite/crm/catalog/governance paths exercising the migrated pages; vite build clean.
- Not implemented: finance/inventory/portal/AI provider/notifications/scheduling/reports (unchanged).
\
\

## M20 FIN-1 Invoicing and payments (2026-10-21)
- Domain: billing schema (Invoices/InvoiceLines/Payments, decimal(19,4), INV-YYYY-NNNN, filtered uniques for live-invoice-per-case + idempotency keys, RowVersion on Invoice). Balances derived, never stored; no physical deletes; no tax/FX/gateway (explicit A1-A12).
- Service: FinanceService (create from accept-time snapshots / issue / cancel-void / record-payment with overpayment rejection / get / search), perms finance.read/invoice.issue/payment.record, audit on all mutations.
- API: 6 endpoints (search/create/get/issue/cancel/record-payment; replay answers 200, new payment 201), ValidationFilters, M16 applied to Test+Dev.
- UI: FinanceSection in case workspace (create/issue/pay/void, lines/payments/balance, loading/empty/error states); 15 keys x 4 languages (562 total).
- Evidence: FinanceTests 13/13, finance.spec (Journey E) 4/4, backend 174/174, E2E 146/146, tsc/build clean, i18n audit PASS.
- Finding (CORRECTED 2026-10-21 by UnicodePersistenceTests 1/1): no defect. Persian/Arabic
  user data round-trips codepoint-faithfully; the earlier suspicion was an artifact of console
  codepage decoding plus an invalid LIKE-without-wildcards probe. The ASCII `-` separator stays
  as harmless convention.
- Not implemented: credit notes/refunds/adjustments/tax/FX, clinic statements, inventory, portal, AI provider.
\
\

## M21 Reconstruction audit + Unicode probe (2026-10-21)
- Stage 0: master/d6f52dc, 74 paths preserved; ZIP snapshot (parent dir, 13105 entries) verified as pristine HEAD (sha d6f52dc, no session files) - repo tree is ahead of it, nothing to merge.
- Stage 1-2: parallel inventories (backend 130+ endpoints/entities/perms, frontend 21 routes, docs-vs-code). Zero TODOs; no dead buttons; no mocks in prod paths; ~70 forward-declared perms unused by design; job queue has no production producer; outbox carries audit only.
- Stage 3: fixed stale docs (milestone-status M05-M20 table + correction note; DESIGN-SYSTEM Stat/Toasts/honesty/i18n-count; gap-analysis FIN-1 line). No duplicate matrix created (capability-map is the authority).
- Stage 5 slice: UnicodePersistenceTests 1/1 - Persian/Arabic round-trip codepoint-faithful; FIN-1 suspicion disproven (console-decode + invalid-LIKE artifacts); M20 journal corrected.
- Evidence: backend 175/175; frontend prod code untouched (tsc/i18n/E2E standing 146/146 from M20, no delta to re-verify).
- Open: OQ-B03/B05/B06/B07, OQ-S1-S7; next slice INV-1 or dispatch per roadmap.
\
\

## M22 INV-1 Inventory ledger and reservations (2026-10-21)
- Domain: inventory schema (InventoryItems/SKU unique, closed UoM set, StockLocations, append-only StockMovements, Reservations Active/Consumed/Released). Balances derived (onHand-reserved=available); no projections; no conversions; no valuation (receipt unit-cost recorded only).
- Service: InventoryService (items/locations/receive/opening/adjust/transfer/reserve/consume/waste/release/balances/history), perms inventory.read/item.manage/receive/adjust/reserve/consume, audit on all mutations. Allocation paths run serializable; EfUnitOfWork maps deadlock 1205 to conflict (consistent with classifier).
- API: 18 endpoints (items CRUD/deactivate, locations, balances, movements, receipts/opening/adjustments/transfers, reservations CRUD/consume/waste/release/direct), ValidationFilters, M17 applied to Test+Dev.
- UI: InventoryPage route (overview/items/locations/receive/adjust/transfer/reservations/history) + case material history; 34 keys x 4 languages (596 total).
- Evidence: InventoryTests 13/13, inventory.spec (Journey I) 4/4, backend 188/188, E2E 150/150, tsc/build clean, i18n audit PASS.
- Real bugs fixed: finance-style store scope convention (IgnoreQueryFilters); UoW deadlock mapping; stale child dropdowns lifted to page lookups; test-scope tracked-entity hygiene.
- Deferred: lot/expiry enforcement, reorder automation, procurement/PO, recipes/BOM, valuation methods, multi-currency.
\
\

## M23 Studio workbench completion (2026-10-21)
- Premise corrected: no default triangle exists; sample is a real labeled crown STL, case assets load real geometry (proven). No healthy code removed; three.js kept.
- Backend: PATCH rename endpoint + RenameAsync (validation/audit/history) + IMeasurementStore.UpdateAsync; M10 6/6. No migration (boolean scale + asset immutability suffice); delete/rename stay under design.upload (documented).
- Frontend: empty state (test-pinned), case-switch workspace reset (real stale-data bug fixed), measurement select+camera focus, visibility toggle, inline rename, two-tap delete, back preset, explicit scale radios (unknown vs operator-verified); 9 keys x 4 languages (604 total).
- Evidence: backend 189/189, E2E 152/152 (incl. studio.spec 4/4 + repaired workspace.spec), tsc/build clean, i18n audit PASS, zero pageerrors.
- Deferred explicitly: Angle/Surface-Path tools, face-index storage, single-GET endpoint, 3D text labels, export.
\
\

## M24 Landing premium redesign + 3D hero (2026-10-21)
- Identity: midnight blue-black (#081226/#0d2140) + cyan #5eead4 reserved for dark surfaces; porcelain/teal body kept. Dark-glass sticky header (scroll-solidify), refined wordmark, same anchors/routes/ids.
- Hero: asymmetric editorial + procedural upper-incisor lathe mesh (no external model/license), porcelain physical material + room environment, key/rim lights, measurement ring, particles, floor glow; idle spin + fine-pointer parallax; RAF pauses off-screen/hidden; static frame under reduced-motion; lazy chunk (HeroTooth 7.5kB, three off critical path); WebGL-failure fallback panel.
- Motion: staged hero entrance via motion/react (existing dep), pre-existing scroll reveals kept.
- Content: new honest hero copy x4, credibility strip (cases/invoices live, inventory partial, portal planned), inventory FAQ9, CasePreview band kept labeled.
- Evidence: landing.spec 30/30 (incl. canvas-or-fallback + reduced-motion), full E2E 156/156, backend 189/189, tsc/build clean, i18n audit PASS (610 keys), hero screenshots reviewed desktop/mobile/fa.
- Fixed in passing: reduced-mode effect-cleanup leak (double canvas under StrictMode); E2E locator disambiguation after intentional UI additions.
\
