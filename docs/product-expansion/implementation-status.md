# Product Expansion — Implementation Tracker

Program: 20-module enterprise product expansion (Sections 0–33).
Persistent tracker per Section 2.5. Only the main agent updates this file after
evidence-backed verification.

## Status legend

`NOT STARTED` · `IN DISCOVERY` · `IN DESIGN` · `IN DEVELOPMENT` · `IN TESTING` ·
`BLOCKED` · `COMPLETE`

## Current position

- **Module 01 — Clinic Portal:** `COMPLETE` (acceptance gate passed 2026-12-17;
  see `docs/features/feature-01-clinic-portal.md`).
- **Module 02 — Case Collaboration Center:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-02-case-collaboration-center.md`).
- **Module 03 — Smart Prescription Builder:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-03-smart-prescription-builder.md`).
- **Module 04 — Case 360° Workspace:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-04-case-360-workspace.md`).
- **Module 05 — Advanced Production Optimization:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-05-advanced-production-optimization.md`).
- **Module 06 — Workforce & Skills Management:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-06-workforce-skills-management.md`).
- **Module 07 — Advanced Quality Plans:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-07-advanced-quality-plans.md`).
- **Module 08 — CAPA & Root Cause Analysis:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-08-capa-root-cause-analysis.md`).
- **Module 09 — Job Costing & Profitability:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-09-job-costing-profitability.md`).
- **Module 10 — Advanced Inventory & Traceability:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-10-advanced-inventory-traceability.md`).
- **Next module:** Feature 11 — Procurement & Supplier Management (`NOT STARTED`;
  not started by this increment).
- **Rule in force:** Feature 11 begins only after Feature 10 acceptance (now
  satisfied). Sequential gate remains for every following module.

## Master tracker

| # | Feature | Status | Backend | Database | API | Frontend | UI/UX | Mobile | Security | Localization | Tests | Dependencies | Remaining Issues | Acceptance |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Clinic Portal | COMPLETE | Granular portal permissions + 6 role presets, team lifecycle, history, profile/contacts, notification preferences, billing reads, dashboard, scoped search, pending-approval worklist, shipment list | M139 `PortalNotificationPreferences`; 6 new read methods; preset backfill | `/portal/{dashboard,approvals/pending,shipments,profile,contacts,notification-preferences,team,team/history,invoices}`; `/portal/cases` `q`/`sort`/`bucket` | `/portal`, `/portal/approvals`, `/portal/shipments`, `/portal/team`, `/portal/profile`, `/portal/invoices`, case invoices, file version badges, breadcrumbs/user chip | Desktop+mobile live browser audit clean across 5 langs, 44px controls, RTL, clickable dashboard cards | Permission-aware nav/tab bar; responsive forms/lists | Cross-clinic, ceiling/anti-escalation, token kill, draft/foreign invoice 404, field redaction, actor/reason redaction, pending-approval clinic isolation | 168 satellite keys ×5, 7 permission labels ×5; 148 scopes | Unit 861; targeted integration 39 (PortalAccountTests 4); frontend 452; live Playwright+axe clean | Existing identity, CRM, finance, delivery/outbox, SaaS quota | Non-blocking boundaries only (roster lab-side, prefs cover outbox in-app, real settings fields, single clinic per membership by existing architecture) | PASS |
| 02 | Case Collaboration Center | COMPLETE | Case-scoped conversation/message domain: immutable Internal vs ClinicVisible, participants, threads/replies, mentions, read cursor, mute, edit revisions, soft withdrawal, idempotency, mutation/query stores | M140 `collab` schema: 6 tables + `MessageSequence`; fail-closed tenant filters; tested migration | `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration/*` + `/api/v1/portal/cases/{caseId}/collaboration/*`: conversations, messages, replies, edit/withdraw, revisions, attachments download/remove, mention candidates, participants, read/mute, search, targeted SSE stream, eligible participants | `CaseCollaborationCenter` shared panel in lab Case 360 (`#case-collaboration`) + portal case page (`#portal-case-collaboration`); notifications and audit labels | Two-pane desktop / mobile list-thread flow; unmistakable audience banner + composer reminder; replies, mentions, attachments, history, withdraw, archive, draft preservation/retry, states | Validated 390x844 in fa/ar/en/de/ru list+thread on both surfaces; back nav, 44px targets, zero overflow | Actor/tenant/case/clinic/participant recheck; blind 404 internal for clinic; immutable visibility; mention audience; attachment revalidation; SSE targeted+revoked; notification prefs/mute; audit body redaction | 126 keys x5 `collaborationCenterStrings`; notification + audit labels x5; satellite parity clean | Unit 868; targeted integration 59 (CaseCollaboration 9) + AuthorizationMatrix 10; frontend verify 460 (35 files); live Playwright+axe 22 audits + functional clean | Existing auth/membership/portal scope, DigitalAsset/FileStore, CaseAssetLink, NotificationService/Preferences, CaseTrackingBroker, Audit outbox | Non-blocking: no email/push provider; single-instance SSE broker; plain-text content; upload busy-state (no byte progress) | PASS |
| 03 | Smart Prescription Builder | COMPLETE | Declarative template/schema + closed condition AST + value validator + diff; template/version/lookup/draft/submission/amendment services; idempotent submit/amend using CaseService; org-configurable shade lookups | M141 `prescription` schema: 8 tables + filtered unique indexes (one Published/template, one Open amendment/submission, draft/submission idempotency, lookup kind/code) + fail-closed tenant filters | Staff `/api/v1/orgs/{orgId}/prescriptions/*` (templates/draft/validate/preview/publish/archive/duplicate/versions/compare/lookups/case panel/amendment request) + portal `/api/v1/portal/prescriptions/*` (templates/lookups/drafts/uploads/submissions/amendments) | Admin directory + lookup manager + builder (metadata, sections/fields, safe conditions/rules, preview, validate, publish, versions/compare) `/org/:orgId/prescriptions[/:templateId]`; clinic directory, guided fill/resume, detail, amendment `/portal/prescriptions/*`; staff Case 360 panel | Desktop builder with live desktop/mobile preview + validation report; mobile-first guided form step flow + review checklist + structured 422 jump-to-field + success snapshot; RTL logical layout | Validated 1440x900 + 390x844 in fa/ar/en/de/ru across 5 pages (50 audits): 0 axe, 0 overflow, 0 sub-44px controls, RTL/LTR correct | Creator/clinic/org-scoped drafts + blind 404; staged asset ownership/link validation; stale template 409; immutable published versions/snapshots; forged schema/keys rejected; structured 422; cross-tenant/cross-clinic/unauthorized/injection/double-submit/audit-redaction tests | New 5-locale satellite `prescriptionBuilderStrings` + notification/update labels; UI, validation, upload, tooth status and lookup copy in fa/ar/en/de/ru | Unit 875/875 (new engine 7); targeted integration 46/46 incl. `SmartPrescriptionTests` 5/5 + `AuthorizationMatrixTests` 10/10; frontend verify 472/472 (36 files); live Playwright+axe tag 6RQ86: 32 functional checks, 50 audits clean | Existing MembershipContext/permissions, CaseService, Catalog/Inventory, ToothNumbering, DigitalAssetService/IFileStore, NotificationService, audit outbox, UI/i18n/nav | Non-blocking boundaries: no outbound email/push; flat condition-group editor (nested AST readable in historical viewer); no auto-migration of old documents; lookup list page cap | PASS |
| 04 | Case 360° Workspace | COMPLETE | Read-only composition over Cases/Prescriptions/Collaboration/Files/Production/Quality/Approvals/Delivery/Finance via existing services + bounded read-only EF projection; no new domain entity/table; per-section Available/Forbidden/Unavailable; server-derived explainable attention; allowed-only action descriptors; cursor timeline with server-side visibility filtering | No migration (read-only over existing tables) | Staff `/api/v1/cases/{id}/workspace`, `/timeline`, `/attention` (`cases.read`); portal `/api/v1/portal/cases/{caseId}/workspace`, `/timeline`, `/attention` (`portal.read` + clinic scope) | Staff `/org/:orgId/cases/:caseId/workspace` linked from CaseDetail header + Cases desktop/mobile list; portal `/portal/cases/:caseId/workspace` linked from portal case page; embedded CasePrescriptionsPanel + CaseCollaborationCenter, portal snapshot, files upload/download, timeline load-more | Responsive mobile-first workspace; distinct Forbidden/Unavailable/empty states; 44px targets; logical RTL/LTR; wrapped content | Live 1440x900 + 390x844 in fa/ar/en/de/ru on both surfaces (20 audits): 0 axe, 0 overflow, 0 sub-44px, 0 dir/lang issues | Blind 404 cross-clinic/cross-tenant; branch-scope 404; portal internal data/identities/counts/detail stripped; forbidden financial isolated; allowlisted DTOs | `case360Strings.ts` 299 keys x5 merged into strings.ts; dynamic labels + server-English fallback for unknown/missing attention params | Unit 891/891 (new policy 16); targeted integration 41/41 incl. CaseWorkspaceTests 5/5 (Scenarios A-E); frontend verify 492/492 (38 files, +20) + encoding/i18n/permissions/build clean; live Playwright+axe tag B9BRA 52 checks + 20 audits clean | Existing Modules 01-03 services/panels/endpoints, DigitalAsset/FileStore, Finance/CaseTracking/Collaboration/Production/Quality/Shipment services, UI/i18n/nav | Non-blocking: full ArchitectureTests retain 6 pre-existing failures outside Module 04; workspace file preview bounded to 5 recent; attention fallback English for future codes/missing params; no new outbound provider | PASS |
| 05 | Advanced Production Optimization | COMPLETE | Deterministic resource-constrained heuristic engine (priority-dispatch list scheduling, 31-day/500-task bounds, 3 policies, configurable weights, hard constraints: dependencies/cycles, holds/blocked, calendars/breaks, workcell capacity slots, technician skill/availability/exclusive booking, equipment availability/link/exclusive booking, cumulative materials without reservation, horizon); planning snapshot builder + canonical SHA-256 input hash; versioned immutable routings + apply-to-case via ProductionService; calendars/profiles/manual unavailability; background run executor (idempotent/resumable/cancellable) + legacy plan/version/allocation mirror; proposal lifecycle with stale-input rejection, validation and concurrency-serialized activation/supersede; in-memory what-if simulations; planning overview/backlog/resources/capacity/insights and delegated hold | M142 `AdvancedProductionOptimization`: 12 tables in existing `scheduling` schema (routings/versions/case snapshots, task planning details, calendars/shifts/exceptions, unavailability, workcell profiles, optimization runs/simulations, schedule activation) + indexes/filtered unique idempotency + fail-closed tenant filters; applied test/dev DB | `/api/v1/orgs/{orgId}/production/*`: routings CRUD/draft/publish/archive/versions/apply-to-case; calendars CRUD; workcell profile; unavailability list/create/delete; optimization runs list/create/get/result/cancel/submit/approve/reject/publish; proposal schedule detail/move/reassign; planning hold; simulations create/list/get/result; planning overview/backlog/resources/capacity/insights (401 anonymous, permissions `scheduling.read/manage/approve/publish` + `tasks.update`, 422 validation, 409 stable conflict codes) | New route `/org/:orgId/production-planning` with 5 tabs: overview KPIs/insights/capacity/at-risk/recent; filtered backlog with material readiness + hold dialog; optimize form/run history/board+cards/manual move-reassign dialogs/proposal actions/metrics/unscheduled explanations/prior versions; what-if builder with downtime/absence/shortage/additional tasks/comparison/history; resources/setup (capacity profile, calendars, unavailability, routing create/publish/archive/apply). Nav entry + links from Scheduling and Production Control | Responsive desktop/mobile, 44px controls, logical RTL/LTR, explained conflict errors, AI-free deterministic messaging with explicit "not proven optimal" note | 1280×800 desktop + 390×844 mobile validated across 5 locales × 5 tabs = 50 checks: 0 axe violations, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page errors; functional flow 18/18 steps | Permission/branch/tenant isolation (blind 404s), rowversion + activation concurrency (one winner on concurrent publish), stale publish 409 keeps active schedule, validated manual overrides rejected/allowed with audit previous/new/user/timestamp/reason, no simulation/planning mutation or stock reservation, best-effort idempotent notifications | `productionOptimizationStrings.ts` 440 keys × fa/en/ar/de/ru merged into strings.ts; i18n/permissions gates 0 problems; encoding 2010 files clean | Unit 911/911 (new 20); targeted integration 44/44 (new 7 Scenario A–F + 2 API security/contract + 35 legacy Scheduling/Production/Control/Material tests); frontend verify 498/498 (39 files, +6 tests) + typecheck/build clean; live Playwright+axe 18 functional steps + 50 locale/responsive tab checks clean; benchmark endpoint avg 27–31ms/p95 34–35ms, engine 2–3ms, queue end-to-end 853–2213ms (12 tasks fixture) | Existing `scheduling` domain/store/endpoints, `ProductionService`/`MaterialRequirementService`, Equipment Center availability facts, Inventory ledger/reservations read seam, membership/skills/leave stores, NotificationService, audit outbox, IJobQueue/JobRunner, UI/i18n/nav | Non-blocking: heuristic not optimality-proven; no route pins in new optimizer (legacy pins unchanged); UI routing draft edit/material row editing omitted (API supports); calendar dialog edits one weekly window per selected day (API supports full exceptions/per-day); 6 pre-existing ArchitectureTests failures unchanged outside module | PASS |
| 06 | Workforce & Skills Management | COMPLETE | Existing identity.Skills/MemberSkills extended in place + workforce domain/services: authoritative profiles/org/work-center assignments/status history, skill taxonomy/categories/relations/applicability/versioning, proficiency frameworks/levels, evidence-based competency/assessment lifecycle with SoD guard, certification types/records/expiry/renewal/suspension, availability+shifts via calendars/leave/requests, capacity/workload planned vs actual, matrix/coverage/gaps with documented rules, development plans/milestones non-auto-verifying, private PDF/PNG/JPEG document store, deterministic explainable eligibility engine, schedule revalidation markers, idempotent maintenance scan/job, Module 05 qualification/availability providers + assignment gate, Module 04 safe staff workforce context | M143 `WorkforceSkillsManagement`: `workforce` schema 24 tables + indexes/fail-closed tenant filters; extends `identity.MemberSkills` + backfill (Verified/LegacyEvidence or LegacyUnverified/LegacyGrant); applied test/dev DB | `/api/v1/orgs/{orgId}/workforce/*`: settings, skills/categories/frameworks/requirements, certification-types/certifications lifecycle, technicians/profiles/status/workcenters/org-units/documents, competencies/assessments, availability/shifts, capacity/workload/assignments, matrix/gaps/coverage/overview, development plans/milestones, eligibility evaluate, schedule-revalidations/resolve, maintenance scan + scan-job (401 anonymous, permission-gated, 422 validation, blind cross-org isolation) | New `/org/:orgId/workforce` + Organization nav entry with 9 tabs (overview, people/documents dialog, skills/requirements, competencies/assessments/matrix, certifications/types, availability/shifts, insights capacity/coverage, development, settings/revalidation/scan); Case 360 staff workforce assignment section; 5-locale satellites 552 keys/locale + 9 permission labels + notification copy | Responsive 9-tab workspace, 44px controls, logical RTL/LTR, focusable scroll regions, explainable eligibility reasons, privacy-safe availability board, explicit planned-vs-actual and non-auto-verification notes | Validated 1440x900 desktop + 390x844 mobile × 5 locales × 9 tabs = 90 audits: 0 axe violations, 0 overflow, 0 sub-44px targets, 0 raw keys | Tenant/branch isolation + blind cross-org 404; private documents validated by type/magic/size, keys never exposed, authorized download audited; SoD/self-approval exception requires reason+permissions; pending assessment blocks direct verify; Module 04 portal omits workforce context; Module 05 strict/legacy gate rules; rowversion conflicts | `workforceStrings.ts` 294 keys + `workforceFeatureStrings.ts` 258 keys × fa/en/ar/de/ru; 9 `perm_workforce_*` labels; notification copy for all new event types; i18n/permissions gates clean | Unit 925/925 (new eligibility 14); new integration+API 9/9 (Scenarios A-G + API security/isolation) + legacy targeted 23/23; frontend verify 508/508 (41 files) + encoding/i18n/permissions/build clean; live Playwright+axe 10/10 functional + 90/90 audits; 6 pre-existing ArchitectureTests failures unchanged | Existing `identity.Skills/MemberSkills`, MembershipContext/permissions, org/branch stores, ProductionCalendar tables/`ProductionCalendarMath`, `ProductionService`/`TaskSkillGuard`, Module 05 optimizer/snapshot/publish validation, Module 04 CaseWorkspace port, IFileStore, NotificationService, audit outbox, IJobQueue/JobRunner, UI/i18n/nav | Non-blocking: payroll/HR/LMS/external cert-registry verification out of scope; `workforce.export` label-only (no endpoint); best-effort notifications; UI omits relation/applicability editing, per-skill requirement levels, assessment/availability edits (API supports); live browser did not populate Case 360 workforce card; 6 pre-existing ArchitectureTests failures unchanged | PASS |
| 07 | Advanced Quality Plans | COMPLETE | Versioned quality plans/templates (immutable published versions, independent approval, rowversion), stages/dependencies + qualification requirements, program settings, deterministic applicability (same-kind OR/different-kind AND, priority/specificity/code, mandatory combination, conflict detection, missing-plan policy), 18 typed inspection fields, safe declarative condition AST, exact decimal measurement units/precision/inclusive-exclusive or target+tolerance bounds, evidence rules, private PDF/PNG/JPEG store with magic-byte/SHA-256 checks, Module 06 inspector qualification provider, server decision engine (Pass/Fail/Incomplete/RequiresReview/NotApplicable), auto NCR/hold same unit of work, ProductionService rework tasks, reinspection linkage, controlled NCR closure/hold release, shared quality plan gate, release readiness/dispatch enforcement, staff Case 360 advanced quality composition (portal denied), analytics/overview | M144 `20261218090528_M144_AdvancedQualityPlans`: 14 tables in existing `quality` schema + indexes/fail-closed tenant filters + rowversions; applied test/dev DB | `/api/v1/orgs/{orgId}/quality/{settings,stages,plan-templates,plans,applicability,plan-inspections,evidence,plan-nonconformances,plan-holds,releases,analytics,overview}` (auth + permission-gated, 422 validation, 409 concurrency, blind cross-org isolation) | New `/org/:orgId/quality-plans` 9-tab command center (overview, plans, template builder with desktop/mobile preview, setup, inspections typed execution + evidence + review/conditional/reinspect, NCR/rework/closure, holds, release queue decisions, analytics); navigation entry/link from Quality Center; 257-key 5-locale satellite + 4 permission labels + 15 notification templates; Case 360 plan stages/NCRs/holds | Responsive desktop/mobile, 44px controls, logical RTL/LTR, semantic labels/captions, focusable table scroll regions, localized statuses, zero raw keys | Validated 1440x900 desktop + 390x844 mobile x 5 locales x 9 tabs = 90 audits: 0 axe violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys | Tenant/branch isolation, role permissions + owner bypass, creator/approver separation, inspector/reviewer separation, plan+org conditional policy, private evidence access/audit, immutable snapshots, rowversion/idempotency, dispatch re-check even with approved release, clinic portal quality denied | `qualityPlanStrings.ts` 257 keys fa/en/ar/de/ru + `perm_quality_*` labels + notification event mapping; i18n/permissions/encoding gates clean | Unit 938/938 (new engine 13); new integration 4/4 + API 2/2 + legacy quality/shipment 22/22; frontend verify 2102 files / 5310 base keys / Vitest 511/511 (42 files), Vitest includes qualityPlanStrings test, Vite build clean; live Playwright+axe 6/6 functional + 90/90 audits clean; 4 pre-existing ArchitectureTests baseline failures unchanged | Existing Quality domain/stores/endpoints, Cases/CaseWorkspace, ProductionService, Dispatch ShipmentService, Module 06 workforce roster/provider via Infrastructure, IFileStore, NotificationService, audit outbox, UI/i18n/nav | Non-blocking: CAPA/root cause Module 08 not started; nested condition groups & inspector skill/cert requirements API-authorable (preserved on edit); single-condition UI builder; release request remains on legacy Quality Center tab while new queue decides/restricts; evidence append-only until finalized; notifications best-effort in-app; 4 pre-existing ArchitectureTests failures outside module | PASS |
| 08 | CAPA & Root Cause Analysis | COMPLETE | CAPA initiation only from real owning-module sources or management source (source ownership/duplicate prevention), versioned problem/scope/impact, configurable versioned risk models (explicit scales/thresholds/limitations + server scoring), containment with independent approval + Module 07 `QualityPlanHoldService` integration, investigation/participants/activities + private PDF/PNG/JPEG `IFileStore` evidence (magic/SHA-256) + findings, structured RCA (branching Five Whys, Fishbone, DAG-validated Fault Tree, Cause-Effect), verified root causes/supersession/contributing factors, corrective/preventive actions with independent approval/dependencies/evidence/change-control verification/coverage/extensions/history, effectiveness plans + server evaluation + independent review (never override to Effective; failed result reopens actions), recurrence monitors, server-recomputed closure readiness + strict independent closure/reopening, analytics with definitions/drilldowns + idempotent maintenance scan/job | M145 `20261218114701_M145_CapaRootCauseAnalysis`: 31 tables in new `capa` schema + indexes/fail-closed tenant filters/rowversions; applied test/dev DB | `/api/v1/orgs/{orgId}/capa/{settings,classifications,risk-models,sources,overview,analytics,maintenance,from-source,problem-statement,scope,impact-assessments,related-incidents,containment-actions,risk-assessments,investigation,investigations,evidence,findings,root-causes,contributing-factors,actions,effectiveness,recurrence-monitors,closure,reopenings,collaboration}` (auth + granular permissions, 422 validation, 409 conflicts, blind cross-org 404) | New `/org/:orgId/capa` 4-tab command center (overview, directory filters/pagination + real source/management initiation, analytics subtabs, setup settings/classifications/risk-model builder) + 14-tab CAPA workspace (summary/lifecycle, problem/scope/impact, sources/related, risk, containment, investigation, evidence/findings, RCA, causes/factors, actions, effectiveness, closure/recurrence/reopen, history, internal collaboration); navigation entry | Responsive desktop/mobile, 44px controls, logical RTL/LTR, focusable scroll regions, localized statuses/forms, explicit loading/empty/error states, zero raw keys | Validated 1440x900 desktop + 390x844 mobile × 5 locales × 18 tabs = 180 audits: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors | Tenant/branch isolation + blind 404; separation of duties across problem/finding/risk/investigation/cause/factor/containment/action/plan/check/extension; strict closure requester separation (owner does not bypass); rowversion/idempotency; private evidence validation/audited download; audit/outbox/26 notification events; no cross-module direct writes | `capaStrings.ts` 300+ keys × fa/en/ar/de/ru merged into dictionaries; 11 `perm_capa_*` labels + nav label + 26 notification templates; encoding/i18n/permissions gates clean | Unit 948/948 (new engine 10); new integration 5/5 + API 2/2; architecture 27/31 (same 4 pre-existing failures outside module); frontend verify exit 0 (2149 files, 5321 keys, 172 permissions, 514/514 tests in 43 files, Vite build); live functional 10/10 + 180/180 audits; bounded perf 14–18 ms avg | Existing Identity permissions/orgs/notifications/audit, Module 07 quality plans/holds/change verifiers, Module 06 workforce qualification reads, production/equipment/knowledge/workflow reads, `IFileStore`, Module 02 `CollaborationService`, `IJobQueue`/`JobRunner`, UI/i18n/nav | Non-blocking: Module 09 not started; `Other` change type intentionally unverifiable without configured owning verifier; legacy CAPA tables left untouched; notifications best-effort in-app; 4 pre-existing ArchitectureTests failures outside module | PASS |
| 09 | Job Costing & Profitability | COMPLETE | Configurable costing settings/categories, versioned policies, effective-dated labor/equipment rates and recorded FX snapshots; versioned estimates with completeness/missing inputs/independent approval/revision; actual cost ledger supporting manual entries and source sync (Inventory consumption/waste valued from recorded receipt/lot costs, missing valuation issues), FX conversion/verification/reversal/history; minimum production labor and equipment capture plus shared equipment batches with independent approval and missing-rate issues; overhead policies incl. validated declarative formula, exact pro-rata allocations and reversal; variance, profitability, pricing intelligence, rework/trend/accuracy analytics with explicit definitions; server-recomputed finalization readiness, optional independent finalization approval, immutable snapshots, reconciliation, reopening and post-finalization adjustment versioning; idempotent maintenance scan/job; 24 permissions and 22 notification events | M146 `20261218160034_M146_JobCostingProfitability`: 21 tables in new `costing` schema + indexes/fail-closed tenant filters/rowversions; applied test/dev DB | `/api/v1/orgs/{orgId}/costing/{settings,categories,policies,rates,exchange-rates,estimates,jobs,entries,adjustments,labor,equipment,overhead,wip,finalizations,finalization-readiness,reopen,reconciliation,reconciliations,profitability,pricing-intelligence,analytics,maintenance,export}` (auth + granular permissions, 422 validation, 409 concurrency/state conflicts, blind cross-org 404) | New `/org/:orgId/costing` 4-tab command center (overview, directory filters/pagination/CSV export, analytics subtabs, setup settings/categories/policies/rates/FX) + 12-tab job workspace (summary, estimate, entries, materials, labor, equipment, overhead, variance, profitability, finalization, adjustments, wip); navigation entry | Responsive desktop/mobile, 44px controls, logical RTL/LTR, focusable labeled table regions, localized statuses/forms/alerts, explicit loading/empty/error states, zero raw keys | Validated 1440×900 desktop + 390×844 mobile × 5 locales × 16 tabs = 160 audits: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors | Tenant/branch isolation + blind cross-org 404; clinic portal denied and internal costs never exposed; separation of duties across estimate/entry verification/labor/equipment/policy/rate/overhead/adjustment/finalization approvals; rowversion/idempotency; finalized entries immutable; export permission-protected; audit/outbox/22 notification events | `costingStrings.ts` 400+ keys × fa/en/ar/de/ru merged into dictionaries; 24 `perm_costing_*` labels + nav label + 22 notification templates; encoding/i18n/permissions gates clean | Unit 958/958 (new engine 10); new integration 9/9 + API 2/2; full integration 1244/1250 (6 failures outside module); architecture 27/31 (same 4 pre-existing failures outside module); frontend verify exit 0 (2190 files, 5345 keys, 196 permissions, 517/517 tests in 44 files, Vite build); live functional 12/12 + 160/160 audits; bounded perf 16–89 ms avg across 24 endpoints (21 jobs) | Existing Cases/Inventory/Equipment/Catalog/Finance/Identity/Notifications/Audit/outbox/job runner reads via costing adapter; no owning-module writes; UI/i18n/nav | Non-blocking: Module 10 not started; UI omits inline edit of existing drafts/policies/rates and manual maintenance scan button (API supports); full integration retains 6 out-of-module failures; 4 pre-existing ArchitectureTests failures outside module; a few unit fragments remain English; notifications best-effort in-app; design DB note M137–M146 | PASS |
| 10 | Advanced Inventory & Traceability | COMPLETE | Extends existing `inventory` ledger (`StockMovements` sole quantity authority, `Reservations` allocation authority): settings, warehouses/explicit memberships, location/material storage profiles, variants, units, goods receipt workflow with inspection, effective expiry/open-package control, batch split/repackage/merge/genealogy, quarantine lifecycle, FEFO/FIFO/specific-batch availability and reservation requests, SoD transfers and adjustments, storage readings/deviations/auto-quarantine, forward/backward/manufacturer-lot/receipt traceability + CSV export, recall impact/contain/review/close, replenishment, valuation with explicit unavailable/partial status, analytics, reconciliation checks, maintenance scan/job; 13 permissions and 29 notification events; never fabricates stock/lot/expiry/cost/provenance | M147 `20261218183858_M147_AdvancedInventoryTraceability`: 19 new tables in existing `inventory` schema + additive columns on existing inventory tables, indexes/fail-closed tenant filters/rowversions/idempotency unique indexes; applied test/dev DB | `/api/v1/orgs/{orgId}/inventory-ops/*`: settings, warehouses/members, locations/profiles, profiles, variants, units, receipts (+submit/receive/line accept/reject), batches (+expiring/expired/open/split/repackage/merge), quarantines (+decision), availability/evaluate, reservations (+allocate/confirm/release/cancel), transfers (+approve/reject/dispatch/receive/discrepancy/cancel), adjustments (+approve/reject/post), storage-readings/deviations (+decision), traceability batch/case/manufacturer-lot/receipt/export.csv, recalls (+impact/contain/review/close), overview/valuation/replenishment/analytics/reconciliation/run/maintenance scan/scan-job | Existing `/org/:orgId/inventory-center` extended with 8 new tabs (14 total): Warehouses & profiles, Goods receipts, Batches & quarantine, Reservations & FEFO, Transfers & adjustments, Traceability & recalls, Storage conditions, Insights & settings; original 6 tabs intact; all controls wired to real APIs | Responsive wrapping grids/lists, 44px controls, logical RTL/LTR, accessible tabs/tabpanel, labeled fields, focusable labeled table regions, explicit loading/empty/error/forbidden/legacy/partial states, zero raw keys | Validated 1440x900 desktop + 390x844 mobile x 5 locales x 14 tabs = 140 audits: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors | Tenant/branch/warehouse explicit-membership isolation + blind cross-org 404s; 13 granular permissions; SoD adjustment/transfer approval + independent recall close; rowversion/idempotency (opKey/receipt keys); clinic portal no inventory-ops access and internal costs hidden; audit/outbox/29 notifications | `advancedInventoryStrings.ts` 619 keys x fa/en/ar/de/ru merged into strings.ts; 13 `perm_inventory_*` labels x5; 29 notification templates; check:permissions 209 scopes; encoding/i18n clean | Unit 965/965 (new rules 7/7); new integration 9/9 (`AdvancedInventoryTests` scenarios A-G + storage/transfer) + API 2/2 (`AdvancedInventoryApiTests`); legacy inventory/count/genealogy 53/54 (1 pre-existing QueryAudit baseline); pre-rebase full integration 1253/1261 (7 out-of-module baseline/stress failures + 1 Module 10 allocation-ordering failure fixed and re-verified); post-rebase targeted Module 10 + QueryAudit 12/12, architecture 31/31 (remote baseline fixes merged; only unrelated LoadConcurrency stress still fails); frontend verify exit 0 (2240 files, 5358 base keys, 209 permissions, 520/520 tests in 45 files, Vite build); live functional 17/17 + 140/140 audits; bounded perf 12-82 ms avg across 25 endpoints | Existing Inventory ledger/lots/reservations/quality holds/counts/issues, Cases/Production/Costing reads, Membership/Permissions, NotificationService/Audit/Outbox/IJobQueue, UI/i18n/nav | Non-blocking: Module 11 not started; UI focuses on primary workflows (variants/unit edit/CAPA-NCR recall linkage/per-line destination override API-only; adjustment cancel has no endpoint); server-generated notes/gaps/evidence strings and some compact tokens remain English server data; notifications best-effort in-app; pre-rebase full integration retained out-of-module baseline/stress failures; post-rebase unrelated LoadConcurrency stress test still fails | PASS |
| 11 | Procurement & Supplier Management | NOT STARTED | Existing supply/procurement code noted; not assessed | — | — | — | — | — | — | — | — | Feature 10 gate | — | — |
| 12 | Equipment Lifecycle Management | NOT STARTED | Existing equipment code noted; not assessed | — | — | — | — | — | — | — | — | Feature 11 gate | — | — |
| 13 | Smart Dispatch & Delivery Tracking | NOT STARTED | Existing shipment/dispatch code noted; not assessed | — | — | — | — | — | — | — | — | Feature 12 gate | — | — |
| 14 | Quotation & Pricing Workflow | NOT STARTED | Existing commercial/pricing code noted; not assessed | — | — | — | — | — | — | — | — | Feature 13 gate | — | — |
| 15 | Advanced Financial Operations | NOT STARTED | Existing finance code noted; not assessed | — | — | — | — | — | — | — | — | Feature 14 gate | — | — |
| 16 | Rules & SLA Automation Engine | NOT STARTED | Existing automation code noted; not assessed | — | — | — | — | — | — | — | — | Feature 15 gate | — | — |
| 17 | Global Search & Smart Workspaces | NOT STARTED | Existing global search/saved views code noted; not assessed | — | — | — | — | — | — | — | — | Feature 16 gate | — | — |
| 18 | Advanced Business Intelligence | NOT STARTED | Existing analytics/reporting code noted; not assessed | — | — | — | — | — | — | — | — | Feature 17 gate | — | — |
| 19 | SaaS Control Plane | NOT STARTED | Existing SaaS/billing code noted; not assessed | — | — | — | — | — | — | — | — | Feature 18 gate | — | — |
| 20 | Mobile PWA & Offline Operations | NOT STARTED | — | — | — | — | — | — | — | — | — | Feature 19 gate | — | — |

## Feature 01 completion log (2026-12-17)

Baseline commit: `1da8d9cb` (portal account/team/profile/billing/account surfaces).
Completion increment adds:
- `GET /api/v1/portal/team/history` + team history UI (audit-derived, clinic
  scoped; staff identities/reasons redacted, portal reasons visible).
- Dashboard: `pendingApprovals` + `recentMessages` (five latest clinic-visible
  messages) backed by new store queries; dashboard UI cards/list.
- Persisted notification preferences: `identity.PortalNotificationPreferences`
  table via migration `20261217183757_M139_PortalNotificationPreferences`,
  `GET/PUT /portal/notification-preferences`, profile UI checkboxes, dispatcher
  enforcement for outbox in-app portal notices, unit tests for mapping.
- Tests: backend unit **861/861**, targeted portal integration **39/39**
  (incl. `PortalAccountTests` 4), frontend `npm run verify` **452/452** (33
  files), encoding 1908 clean, i18n 5296 keys + satellites clean, permissions
  148 scopes labelled.
- Live dev browser (real API + Vite, Playwright + axe): `/portal`,
  `/portal/team`, `/portal/profile` at 1440×900 and 390×844 across fa/ar/en/de/ru
  — zero axe violations, zero overflow, zero sub-44px controls, history and
  recent-message panels populated, notification preference save+reload
  persisted, zero unexpected 4xx/5xx or page errors.
- Dev database: `identity.PortalNotificationPreferences` applied manually in
  `Morvariz_Platform_Dev` (matches M139). Test DB applies M139 through normal
  EF migration path.

## Files added/changed in completion increment

- `src/DentalLab.Domain/Identity/PortalNotificationPreference.cs` (new)
- `src/DentalLab.Application/Identity/PortalNotificationPreferences.cs` (new)
- `src/DentalLab.Application/Identity/Ports/Stores.cs`
- `src/DentalLab.Application/Identity/PortalTeamContracts.cs`
- `src/DentalLab.Application/Identity/MembershipService.cs`
- `src/DentalLab.Application/Portal/PortalNotificationPreferenceService.cs` (new)
- `src/DentalLab.Application/Portal/PortalDashboardService.cs`
- `src/DentalLab.Application/Delivery/DeliveryDispatcher.cs`
- `src/DentalLab.Application/Cases/Ports/CaseStores.cs`
- `src/DentalLab.Application/Files/Ports/AssetStores.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs`
- `src/DentalLab.Infrastructure/Files/AssetStores.cs`
- `src/DentalLab.Infrastructure/Identity/Stores/Stores.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/IdentityConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217183757_M139_PortalNotificationPreferences*.cs` (new)
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/PortalAccountEndpoints.cs`
- `frontend/src/pages/Portal.tsx`, `PortalTeam.tsx`, `PortalProfile.tsx`
- `frontend/src/i18n/portalAccountStrings.ts` (+28 keys ×5)
- `tests/DentalLab.IntegrationTests/PortalAccountTests.cs`
- `tests/DentalLab.UnitTests/PortalNotificationPreferencesTests.cs` (new)
- `docs/features/feature-01-clinic-portal.md`, this tracker

## Module 01 final directive pass (2026-12-17, after d4660770)

- Added pending-approval worklist (`GET /api/v1/portal/approvals/pending`,
  `/portal/approvals` page) with deep link to case `?tab=approvals`.
- Added clinic shipment list (`GET /api/v1/portal/shipments`,
  `/portal/shipments` page) used by the dashboard "Open shipments" card.
- Dashboard cards/outstanding metric are now links to meaningfully filtered
  records (`?bucket=active`, `?status=Draft|Accepted|Completed`, approvals
  worklist, shipments list, `invoices?status=outstanding`).
- Added portal case filter `bucket=active` and invoice filter
  `status=outstanding`.
- Portal files now expose immutable `version`; UI shows `v{n}` badges.
- Portal shell: user identity chip from `/me/overview`, breadcrumbs on all
  non-home routes, permission-aware navigation; mobile tab bar preserved.
- Localization additions: +5 keys ×5 locales (168 keys per locale total).
- Tests extended: pending-approval positive/negative isolation, shipments,
  outstanding invoice filter, active bucket filter, file version metadata.
- Full inventory: `docs/product-expansion/module-01-implementation-inventory.md`.

## Files added/changed in final directive pass

- `src/DentalLab.Application/Portal/PortalApprovalService.cs` (new)
- `src/DentalLab.Application/Portal/PortalDeliveryService.cs` (new)
- `src/DentalLab.Application/Portal/PortalService.cs`, `PortalBillingService.cs`
- `src/DentalLab.Application/Cases/Ports/CaseStores.cs`
- `src/DentalLab.Application/Files/Ports/AssetStores.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs`
- `src/DentalLab.Infrastructure/Files/AssetStores.cs`
- `src/DentalLab.Infrastructure/Finance/Stores/FinanceStores.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/PortalEndpoints.cs`, `PortalAccountEndpoints.cs`
- `frontend/src/App.tsx`, `pages/Portal.tsx`, `PortalApprovals.tsx` (new),
  `PortalShipments.tsx` (new), `PortalInvoices.tsx`, `PortalOrder.tsx`,
  `PortalCollaboration.tsx`, `i18n/portalAccountStrings.ts`
- `tests/DentalLab.IntegrationTests/PortalAccountTests.cs`, `DentistPortalTests.cs`
- `docs/features/feature-01-clinic-portal.md`,
  `docs/product-expansion/module-01-implementation-inventory.md` (new), this tracker

## Feature 02 completion log (2026-12-18)

Baseline: Module 01 complete at `dd6ccd39`. Module 02 discovery reused
`MembershipContext`/portal scope, `Case`/`CaseAssetLink`, hardened
`DigitalAssetService`/`IFileStore`, `NotificationService` + M139 portal
notification preferences, `CaseTrackingBroker` SSE, and `IAuditWriter` outbox.
No parallel file store, notification service, or realtime broker was created.

- **Domain / persistence (M140 `20261217195419_M140_CaseCollaborationCenter`):**
  schema `collab` with `Conversations`, `ConversationParticipants`, `Messages`,
  `MessageRevisions`, `MessageAttachments`, `MessageMentions`, and
  `MessageSequence`; fail-closed tenant filters on every new row; migration
  applied to dev `Morvariz_Platform_Dev` and via EF path in tests.
- **Backend:** `CollaborationService` enforces per-call actor/membership/
  token-version/org/account/portal-scope/case/clinic/participant gates;
  immutable `Internal` vs `ClinicVisible` audience; internal blind 404 to
  clinic; participant-gated internal threads; clinic-visible case-scoped;
  one-level root replies; authorized mentions with clinic staff identity
  redaction; per-membership read cursor + mute; edit within 15 min with
  append-only revisions; soft withdraw; `clientMessageId` idempotency;
  DB-sequence ordering + atomic conversation touch for concurrent sends;
  bounded pagination/search; attachment links to existing assets with
  revalidated downloads and unavailable-history metadata.
- **API:** staff and portal route surfaces under
  `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration` and
  `/api/v1/portal/cases/{caseId}/collaboration`; full contract documented in
  `docs/features/feature-02-case-collaboration-center.md`.
- **Notifications/realtime:** new `collab-message`, `collab-reply`,
  `collab-mention` events in `NotificationEvents.Collaboration`; post-commit
  best-effort delivery with dedupe keys; portal collaboration preference
  enforced; conversation mute suppressed except mentions; targeted opaque SSE
  hints via existing broker with connect/signal/heartbeat authorization recheck
  and `access-revoked`; `CaseTrackingService` verifies clinic-visible scope
  before surfacing portal updates.
- **Frontend:** shared `CaseCollaborationCenter` panel embedded in lab Case 360
  and portal case page; mobile-first list/thread flow; audience banners and
  composer reminders; mention picker (keyboard/touch); attachment upload via
  existing endpoints with honest busy state and preview/download; edit/revision
  history/withdraw dialogs; archive/restore; mute; search/filter; SSE hook with
  reconnect + offline polling; notification/audit labels localized in all five
  locales.
- **Tests executed:** backend unit **868/868**; targeted integration **59/59**
  (new `CaseCollaborationTests` 9/9, existing portal suites, notification
  center, EF migration test); `AuthorizationMatrixTests` **10/10**; frontend
  `npm run verify` **460/460** (35 files), encoding 1932 clean, i18n 5296 base
  + 126 collaboration satellite keys x5 clean, permissions 148 scopes x5; live
  Playwright + axe dev verification: desktop 1440x900 + mobile 390x844 across
  fa/ar/en/de/ru on both surfaces (22 audit states: 0 axe, 0 overflow, 0 sub-44px
  targets), functional create/upload/mention/send/edit/withdraw/search/internal
  isolation/attachment preview/portal reply/SSE realtime all passed, 0 page
  errors or unexpected HTTP responses.
- **Boundaries:** documented in feature doc section 8 (no outbound case-email/
  push provider; single-instance in-process SSE broker; clinic-visible
  participation automatic; clinic mention suggestions omit lab identities;
  plain-text composer; upload busy-state because fetch exposes no byte progress).

## Files added/changed in Module 02

- `src/DentalLab.Domain/Collaboration/CaseCollaboration.cs` (new)
- `src/DentalLab.Application/Collaboration/` (new: contracts, policy, service, ports)
- `src/DentalLab.Infrastructure/Collaboration/CollaborationStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/CollaborationConfigurations.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217195419_M140_CaseCollaborationCenter*.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, `OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Application/Notifications/NotificationService.cs`
- `src/DentalLab.Application/Portal/CaseTrackingService.cs`
- `src/DentalLab.Api/Endpoints/CollaborationEndpoints.cs` (new), `Program.cs`
- `frontend/src/pages/CaseCollaborationCenter.tsx` (new), `CaseDetail.tsx`, `Portal.tsx`, `PortalUpdates.tsx`
- `frontend/src/components/collaborationUi.ts` (new), `useCollaborationStream.ts` (new), `ui.tsx` (TextArea ref typing)
- `frontend/src/i18n/collaborationCenterStrings.ts` (new), `strings.ts`, `eventLabels.ts`
- `frontend/src/notifications.ts`
- `tests/DentalLab.IntegrationTests/CaseCollaborationTests.cs` (new), `TestInfrastructure.cs` (`collab` reset schema)
- `tests/DentalLab.UnitTests/CollaborationPolicyTests.cs` (new)
- `frontend/src/components/collaborationUi.test.ts` (new), `frontend/src/i18n/collaborationCenterStrings.test.ts` (new)
- `docs/features/feature-02-case-collaboration-center.md` (new), `docs/features/feature-01-clinic-portal.md`, this tracker

## Feature 03 completion log (2026-12-18)

Baseline: Module 01 complete at `dd6ccd39`; Module 02 complete at `88e90b66`.
Completion increment adds:

- **Domain / persistence (M141 `20261217213124_M141_SmartPrescriptionBuilder`):**
  new `prescription` schema with 8 tables (`Templates`, `TemplateVersions`,
  `LookupOptions`, `Drafts`, `Submissions`, `SubmissionValues`,
  `SubmissionAttachments`, `AmendmentRequests`), filtered unique indexes (one
  Published version per template, one Open amendment per submission,
  idempotency unique scopes, lookup kind/code) and fail-closed tenant query
  filters in `OperationsDbContext`. Applied to `Morvariz_Platform_Dev`; test
  database resets include the `prescription` schema.
- **Declarative engine:** data-only schema and closed condition AST with no JS/
  SQL/eval; 19 field types; visibility/requiredWhen/cross-field rules; strict
  publication checks (sections, required fields, 5-locale translations, options,
  bindings, shade-system references, attachment allowlists/limits, cycles);
  server value validation/normalization with hidden-field dropping, bound case
  extraction, canonical FDI teeth, foreign-option/catalog/material/shade checks;
  schema diff/compatibility; structured field/path issue outcomes mapped to 422.
- **Services/API:** template CRUD lifecycle, draft versions, preview, strict
  validation, publish, archive, duplicate, immutable version history/detail and
  compare; org shade lookup add/update; clinic discovery/drafts/validation/
  discard/idempotent submit; staged upload/download through hardened
  `DigitalAssetService`; immutable submission snapshots returned with exact
  historical schema; staff case panel + amendment request; clinic amendment
  submit through `CaseService.AmendPrescriptionIntakeAsync` (new revision,
  snapshot preservation, case line update, Accepted→Submitted, quality-release
  restriction, case event/audit/notifications). Delivered via
  `PrescriptionEndpoints.cs` on staff `/api/v1/orgs/{orgId}/prescriptions/*` and
  portal `/api/v1/portal/prescriptions/*`.
- **Frontend:** admin directory with search/filter/create/duplicate/archive and
  shade lookup manager; builder with metadata/sections/field library/quick-add,
  per-field inspector (types, localized labels/help/placeholders, bindings,
  options, validation limits, conditions, attachment config, shade link),
  cross-field rule editor, desktop/mobile live preview + server preview run,
  validation report, publish notes, version history/detail/compare; portal
  directory/drafts/submissions, guided mobile-first fill with dynamic renderer,
  FDI/Universal/Palmer tooth display over canonical FDI values, cascading shade,
  material/catalog lookups, uploads/downloads, draft save/resume, validate,
  structured 422 jump-to-field, review checklist, real-case submit success;
  submission detail/amendment screens; staff `CasePrescriptionsPanel` in
  `CaseDetail`; staff/portal navigation entries; notification/update labels.
- **Localization/accessibility:** `prescriptionBuilderStrings.ts` 287 keys ×5
  merged into `strings.ts`; notification/event labels; fa/ar RTL with logical
  layout; en/de/ru LTR; 44px interactive targets; semantic labels/fieldsets/
  alerts/status; tooth chart contained in an LTR horizontal-scroll wrapper.
- **Boundaries:** documented in feature doc section 7 (no outbound email/push;
  flat condition-group builder editor while nested AST stays readable;
  historical docs are never auto-migrated; existing catalog/inventory lookup
  page caps).

### Tests executed

- Backend unit **875/875** passed (`PrescriptionEngineTests` 7/7 new).
- Targeted integration **46/46** passed in the final combined run, including
  new `SmartPrescriptionTests` **5/5** and existing `CaseCollaborationTests`,
  `PortalAccountTests`, `PortalCollaborationTests` and
  `AuthorizationMatrixTests` **10/10**.
- Frontend `npm run verify` **472/472** tests (36 files), encoding clean,
  i18n base 5296 keys ×5 + 287 satellite keys ×5 clean, permissions 148 scopes
  labelled, TypeScript + production build pass.
- Live dev browser (real API + Vite, Playwright + axe, tag `6RQ86`):
  **32 functional checks** passed across clinic fill/upload/save/resume/422/
  validate/submit, staff revision request, clinic amendment revision 2 with new
  upload and snapshot preservation, lookup add, builder draft/validate/preview/
  publish/compare and historical snapshot rendering; **50 audits** (5 pages ×
  fa/ar/en/de/ru × desktop 1440x900 + mobile 390x844) with **0 axe violations,
  0 overflow, 0 sub-44px controls, correct RTL/LTR**; 0 page errors.

## Files added/changed in Module 03

- `src/DentalLab.Domain/Prescriptions/PrescriptionDomain.cs` (new)
- `src/DentalLab.Application/Prescriptions/` (new: `PrescriptionSchema.cs`,
  `PrescriptionConditionEvaluator.cs`, `PrescriptionSchemaValidator.cs`,
  `PrescriptionValueValidator.cs`, `PrescriptionSchemaDiff.cs`,
  `PrescriptionContracts.cs`, `PrescriptionLookupService.cs`,
  `PrescriptionTemplateService.cs`, `PrescriptionSubmissionService.cs`,
  `Ports/PrescriptionStores.cs`)
- `src/DentalLab.Infrastructure/Prescriptions/PrescriptionStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/PrescriptionConfigurations.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217213124_M141_SmartPrescriptionBuilder*.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, `OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Application/Cases/CaseService.cs` (`AmendPrescriptionIntakeAsync`)
- `src/DentalLab.Application/Files/DigitalAssetService.cs` (prescription staging upload)
- `src/DentalLab.Application/Notifications/NotificationService.cs`
- `src/DentalLab.Api/Endpoints/PrescriptionEndpoints.cs` (new), `Program.cs`
- `frontend/src/components/prescriptions/` (new: `model.ts`, `condition.ts`,
  `helpers.ts`, `PrescriptionFormRenderer.tsx`,
  `PrescriptionTemplateEditors.tsx`, `CasePrescriptionsPanel.tsx`,
  `prescriptions.test.ts`)
- `frontend/src/pages/PrescriptionTemplates.tsx`,
  `PrescriptionTemplateBuilder.tsx`, `PortalPrescriptions.tsx`,
  `PortalPrescriptionFill.tsx` (new)
- `frontend/src/components/studio/ToothSelection/` (`fdi.ts` notation helper,
  `ToothButton.tsx`, `ToothArchMap.tsx`)
- `frontend/src/i18n/prescriptionBuilderStrings.ts` (new), `strings.ts`
- `frontend/src/App.tsx`, `pages/Portal.tsx`, `pages/PortalUpdates.tsx`,
  `pages/CaseDetail.tsx`, `components/layout.tsx`, `components/navMeta.ts`,
  `components/navMeta.test.ts`, `notifications.ts`, `notifications.test.ts`
- `tests/DentalLab.UnitTests/PrescriptionEngineTests.cs` (new)
- `tests/DentalLab.IntegrationTests/SmartPrescriptionTests.cs` (new),
  `TestInfrastructure.cs` (`prescription` reset schema)
- `docs/features/feature-03-smart-prescription-builder.md` (new), this tracker

## Feature 04 completion log (2026-12-18)

Baseline: Module 03 complete at `38b3a27e`; Modules 01/02 complete at
`dd6ccd39` / `88e90b66`. Completion increment adds (no DB migration):

- **Backend composition:** new `CaseWorkspaceContracts`, `CaseWorkspaceService`,
  `CaseWorkspaceStore` port + read-only EF implementation, and
  `CaseWorkspaceEndpoints` mapped at `/api/v1/cases/{id}/workspace*` and
  `/api/v1/portal/cases/{caseId}/workspace*`. Section contract distinguishes
  `Available` (including empty data), `Forbidden`, and `Unavailable`; per-section
  runner isolates failures. Server-side attention policy produces explainable
  priority/code/reason/parameters/links from persisted facts only. Actions are
  allowed-only descriptors linking to existing owning workflows/anchors.
  Cursor timeline sources: case events, prescription submissions + amendment
  requests, collaboration conversations/messages, case notes, portal-visible
  files, approvals, shipment milestones, invoices/payments; portal filtering
  is applied before pagination and strips identities/details/counts/statuses
  not clinic-visible. Portal production/quality are `Forbidden`; portal finance
  requires `portal.invoices.read` and excludes drafts.
- **Frontend:** new `Case360WorkspacePage` + `PortalCaseWorkspacePage` route
  pages; staff route linked from CaseDetail header and Cases desktop/mobile
  rows; portal route linked from portal case page. Reuses `CasePrescriptionsPanel`
  (optional anchor/onChanged) and `CaseCollaborationCenter`, Module 03 portal
  snapshot detail + `PrescriptionSnapshotFields`, existing multipart file
  uploads/downloads and module timeline panels. New pure helpers/parts under
  `frontend/src/components/case360/`. New 5-locale satellite
  `case360Strings.ts` (299 keys x5) merged into `strings.ts`. PortalShell
  breadcrumb links raised to 44px minimum targets.
- **Tests executed:** backend unit **891/891** (new `CaseWorkspacePolicyTests`
  16/16); targeted integration **41/41** including new `CaseWorkspaceTests`
  **5/5** (Scenarios A–E: composition, portal safety/isolation, role/branch/
  tenant permissions, simulated section outage, prescription amendment +
  timeline pagination) with AuthorizationMatrix, SmartPrescription,
  CaseCollaboration, CaseTracking, DesignApproval and CaseFlow regressions;
  frontend `npm run verify` **492/492** (38 files; new 20 tests), encoding 1977
  files clean, i18n base 5296 + satellite 299 keys x5 clean, permissions 148
  scopes labelled, typecheck + build pass.
- **Live dev verification (Playwright + axe, tag `B9BRA`):** 52/52 functional
  checks passed on real API/Vite with staff entry from CaseDetail link and
  portal entry from portal case page link, all module sections populated,
  timeline load-more on both surfaces, portal clinic-safety token checks and
  0 page errors; 20/20 audits clean across 2 pages x 5 locales x desktop
  1440x900 + mobile 390x844 (0 axe violations, 0 overflow, 0 sub-44px,
  0 RTL/LTR/language mismatches).
- **Known pre-existing outside scope:** full ArchitectureTests still has 6
  failures (KnownBoundary allowlist items on existing partner/integration/saas
  endpoints and DI scopes, TokenStorageContract frontend scan, and
  ModuleBoundary pre-existing edges across Collaboration/Dispatch/Finance/
  Identity/Intake/Inventory/Licensing/Portal). Module 04 added only deliberate
  curated `Cases -> Collaboration` and `Cases -> Prescriptions` matrix edges.
- **Boundaries:** see `docs/features/feature-04-case-360-workspace.md`
  section 7 (no new schema/duplicate domains, no future modules, bounded file
  preview, unknown attention code fallback, portal omit internal sections).

## Files added/changed in Module 04

- `src/DentalLab.Application/Cases/CaseWorkspaceContracts.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspacePolicies.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspaceService.cs` (new)
- `src/DentalLab.Application/Cases/Ports/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Infrastructure/Cases/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Api/Endpoints/CaseWorkspaceEndpoints.cs` (new)
- `src/DentalLab.Api/Program.cs`, `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `frontend/src/components/case360/model.ts` (new),
  `Case360Parts.tsx` (new), `case360.test.tsx` (new)
- `frontend/src/pages/Case360Workspace.tsx` (new)
- `frontend/src/i18n/case360Strings.ts` (new), `case360Strings.test.ts` (new)
- `frontend/src/i18n/strings.ts`, `App.tsx`, `pages/CaseDetail.tsx`,
  `pages/Cases.tsx`, `pages/Portal.tsx`,
  `components/prescriptions/CasePrescriptionsPanel.tsx`
- `tests/DentalLab.UnitTests/CaseWorkspacePolicyTests.cs` (new)
- `tests/DentalLab.IntegrationTests/CaseWorkspaceTests.cs` (new)
- `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs` (curated edges)
- `docs/features/feature-04-case-360-workspace.md` (new), this tracker

## Feature 05 completion log (2026-12-18)

- **Scope delivered:** reusable versioned production routing templates with
  immutable per-case snapshots (apply materializes real tasks through
  `ProductionService`), timezone-aware operating calendars with breaks/
  exceptions and an explicit fallback warning, workcell parallel-slot
  capacity profiles and manual resource unavailability, deterministic
  calendar/resource-capacity/technician-skill-availability-equipment-material-
  aware optimization engine with explanations and explicit non-optimality
  notice, durable background runs with idempotency/cancellation and legacy
  plan/version/allocation mirroring, what-if simulations computed on in-memory
  copies (downtime/absence/shortage/additional demand/custom), proposal
  lifecycle (Proposed/UnderReview/Approved/Rejected/Published/Superseded/
  Cancelled/Failed) with human approval, stale-input hash check, cross-plan
  and dependency/resource/material/capacity validation, rowversion +
  activation-based single active schedule per org/branch and atomic supersede,
  validated/audited manual move/reassign with prior/new/user/timestamp/reason,
  delegated planning hold through `ProductionService.BlockTaskAsync`, planning
  overview/backlog/resources/capacity/insights read models, best-effort
  in-app notifications, and a full responsive 5-locale planning workspace.
- **Reused ownership boundaries:** all execution state remains in Cases/
  ProductionService, inventory ledger/reservations in InventoryService (new
  read-only planning availability seam without reservation), equipment
  availability in Equipment Center calculator, technician facts from existing
  memberships/skills/evidence/leave records, notifications/audit via existing
  infrastructure; no parallel domain tables for tasks, stock or equipment.
- **Verification executed:** Unit 911/911 (20 new engine/calendar/manual
  validation/recalculation tests); targeted integration 44/44 = 7 new
  Scenario A–F tests + 2 new API security/contract tests + 35 existing
  Scheduling/Production/ProductionControl/MaterialReadiness regression tests;
  frontend `npm run verify` exit 0 = encoding 2010 files clean, i18n base 5296
  + satellites 0 problems, typecheck clean, Vitest 498/498 (39 files, 6 new),
  Vite build clean; live Playwright + axe on real dev API (5199) + Vite (5173)
  against a seeded rich dev fixture = 18/18 functional steps (create/poll run,
  move/lock, rejected unqualified reassign with explained conflict, valid
  reassign, submit/approve/publish, second run supersede, 3 simulations,
  backlog search/hold, capacity/calendar/routing admin, overview) and 50/50
  locale/responsive tab checks across fa/en/ar/de/ru × desktop 1280×800 +
  mobile 390×844 × 5 tabs with 0 axe violations of any severity, 0 overflow,
  0 sub-44px controls, 0 raw i18n keys and correct RTL/LTR headings.
  Performance benchmark on the 12-scheduled/4-unscheduled-task fixture:
  planning endpoints avg 27–31 ms (p95 34–35 ms), run-create 36/29 ms,
  engine compute 2/3 ms, queue end-to-end 853/2213 ms including dev job poll.
- **Migration & DB:** `20261218023359_M142_AdvancedProductionOptimization`
  applied to `Morvariz_Platform_Dev` and auto-applied in tests; 12 tables +
  indexes + filtered unique idempotency index + fail-closed org query filters.
- **Known boundaries:** heuristic is feasible w.r.t. enforced constraints but
  not proven mathematically optimal; locked allocations from active legacy
  schedules are not auto-preserved in new optimizer runs; UI routing admin
  supports create/publish/archive/apply (draft edit and routing material rows
  via API); calendar dialog edits one weekly window per selected day while API
  supports per-day windows and exceptions; 6 pre-existing ArchitectureTests
  failures remain baseline debt outside Module 05; Module 06 was not started.

## Files added/changed in Module 05

- `src/DentalLab.Domain/Scheduling/ProductionOptimization.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionOptimizationContracts.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionCalendarMath.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionOptimizationEngine.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionOptimizationService.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionOptimizationExecutor.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionSimulationService.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionPlanningQueryService.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionPlanningSetupService.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionRoutingService.cs` (new)
- `src/DentalLab.Application/Scheduling/ProductionPlanningSnapshotBuilder.cs` (new)
- `src/DentalLab.Application/Scheduling/Ports/IProductionOptimizationStore.cs` (new)
- `src/DentalLab.Application/Inventory/InventoryService.cs`,
  `InventoryDetails.cs`, `Notifications/NotificationService.cs` (additive seams/events)
- `src/DentalLab.Infrastructure/Scheduling/EfProductionOptimizationStore.cs` (new),
  `ProductionOptimizationJobHandler.cs` (new),
  `Persistence/Configurations/ProductionOptimizationConfigurations.cs` (new),
  `Persistence/OperationsDbContext.cs`, `DependencyInjection.cs`,
  `Persistence/Migrations/20261218023359_M142_AdvancedProductionOptimization*.cs`,
  `OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Api/Endpoints/ProductionOptimizationEndpoints.cs` (new),
  `Program.cs`, `Errors/ProblemFactory.cs`, `Localization/ErrorTitles.cs`
- `frontend/src/components/optimization/{optimizationTypes.ts,optimizationUi.ts,optimizationBits.tsx,OverviewTab.tsx,BacklogTab.tsx,OptimizeTab.tsx,SimulationsTab.tsx,ResourcesTab.tsx,optimization.test.ts}` (new)
- `frontend/src/pages/ProductionOptimization.tsx` (new),
  `frontend/src/i18n/productionOptimizationStrings.ts` (new),
  `frontend/src/i18n/strings.ts`, `App.tsx`, `components/layout.tsx`,
  `components/navMeta.ts`, `pages/Scheduling.tsx`, `pages/ProductionControl.tsx`
- `tests/DentalLab.UnitTests/AdvancedProductionOptimizationUnitTests.cs` (new)
- `tests/DentalLab.IntegrationTests/ProductionOptimizationTests.cs` (new),
  `ProductionOptimizationApiTests.cs` (new)
- `docs/features/feature-05-advanced-production-optimization.md` (new), this tracker

## Feature 06 completion log (2026-12-18)

- **Scope delivered:** authoritative technician profiles/org/work-center
  assignments/status history; skill taxonomy/categories/relations/applicability/
  versioning reusing existing `identity.Skills`/`MemberSkills` as canonical
  catalog; configurable proficiency frameworks/levels; evidence-based
  declaration → assessment → verification/rejection/reassessment/suspension
  with SoD and configurable self-approval exception; certification types and
  lifecycle with time-aware expiry against org timezone date; availability
  preserving calendar/shift facts plus approved leave and availability requests;
  capacity/workload distinguishing planned from actual recorded minutes; skill
  matrix, coverage and gap analysis with documented rules; development plans/
  milestones that never auto-verify; private document store with authorized
  download; deterministic explainable eligibility engine; schedule revalidation
  markers and idempotent maintenance scan/job; Module 05 qualification/
  availability providers + assignment gate; Module 04 safe staff workforce
  context; responsive 5-locale workspace.
- **Reused ownership boundaries:** `identity.Skills`/`MemberSkills` extended in
  place; `ProductionCalendar`/`ProductionCalendarMath` reused for shifts;
  `ProductionService`/task facts reused by assignment gate; Module 05 planning
  snapshot/optimizer/publish validation consume workforce providers; Module 04
  CaseWorkspace consumes a safe port and portal contexts omit workforce context;
  `IFileStore`, `NotificationService`, audit outbox and `IJobQueue`/`JobRunner`
  reused; no duplicate task/inventory/equipment/file domains.
- **Verification executed:** Backend unit **925/925** (14 new eligibility unit
  tests incl. operation key+name matching); new integration + API **9/9**
  (Scenarios A-G + API auth/validation/isolation/document tests); targeted legacy
  regressions **23/23** (`SkillTests`, `TaskSkillGuardTests`,
  `WorkforceAcademyTests`, `ProductionOptimizationTests`, `CaseWorkspaceTests`);
  frontend `npm run verify` exit 0 = encoding **2062 files clean**, i18n 5305
  base keys + satellites 0 problems, permissions 157 scopes labelled, TypeScript
  typecheck clean, Vitest **508/508 (41 files)**, Vite build succeeded; live
  Playwright + axe on real dev API (`Morvariz_Platform_Dev`) + Vite = **10/10
  functional steps** and **90/90 locale/responsive checks** (5 locales × 9 tabs ×
  desktop 1440×900 + mobile 390×844): 0 axe violations any severity, 0 overflow,
  0 sub-44px targets, 0 raw keys, 0 page/console/server errors. Two live
  review findings fixed in code: operation requirement key+name matching and
  RTL overflow in long definitions/warnings lists.
- **Migration & DB:** `20261218045702_M143_WorkforceSkillsManagement` applied
  to `Morvariz_Platform_Dev` (24 tables in new `workforce` schema + fail-closed
  tenant filters + `identity.MemberSkills` extension/backfill); test DB
  auto-migrates with Respawn reset including `workforce`.
- **Known boundaries:** payroll/HR/LMS and external certification-registry
  verification out of scope; `workforce.export` present as labeled permission
  only; notifications best-effort/idempotent; UI bounded (skills relations/
  applicabilities preserved on edit, per-skill requirement levels and assessment/
  availability edits are API-only, assignment history/revalidation backend views
  partially surfaced); Case 360 workforce assignment rendering compile/backend
  verified but not populated in live browser fixture; 6 pre-existing
  ArchitectureTests failures remain baseline debt outside Module 06.

## Files added/changed in Module 06

- `src/DentalLab.Domain/Workforce/WorkforceManagement.cs` (new),
  `src/DentalLab.Domain/Identity/Membership.cs` (MemberSkill extension)
- `src/DentalLab.Application/Workforce/*` (new contracts, engine, services,
  ports, roster loader/providers, case context provider); `Cases/Ports/CaseWorkforceContext.cs`,
  `Cases/Ports/WorkforceAssignmentGate.cs` (new); `Cases/CaseWorkspaceContracts.cs`,
  `Cases/CaseWorkspaceService.cs`, `Cases/ProductionService.cs`,
  `Identity/PermissionCatalog.cs`, `Identity/SkillService.cs`,
  `Identity/AssessmentAuthService.cs`, `Notifications/NotificationService.cs`,
  `Scheduling/ProductionOptimizationContracts.cs`,
  `Scheduling/ProductionOptimizationEngine.cs`,
  `Scheduling/ProductionPlanningQueryService.cs`,
  `Scheduling/ProductionPlanningSnapshotBuilder.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/WorkforceManagementConfigurations.cs` (new),
  `Persistence/Migrations/20261218045702_M143_WorkforceSkillsManagement*.cs` (new),
  `Workforce/Stores/EfWorkforceManagementStore.cs` + `EfWorkforceSchedulePort.cs` (new),
  `Workforce/WorkforceMaintenanceJobHandler.cs` (new),
  `Persistence/OperationsDbContext.cs`, `IdentityConfigurations.cs`,
  `OperationsDbContextModelSnapshot.cs`, `DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/WorkforceManagementEndpoints.cs` (new), `Program.cs`
- `frontend/src/components/workforce/*` (new types/UI helpers+tests/bits/9 tabs/detail dialog),
  `frontend/src/pages/WorkforceManagement.tsx` (new),
  `frontend/src/i18n/workforceStrings.ts` + `workforceFeatureStrings.ts` + tests (new),
  `frontend/src/i18n/strings.ts`, `frontend/src/lib/permissionLabels.ts`,
  `frontend/src/notifications.ts`, `frontend/src/App.tsx`,
  `frontend/src/components/layout.tsx`, `frontend/src/components/navMeta.ts`,
  `frontend/src/components/case360/model.ts` + `Case360Parts.tsx`
- `tests/DentalLab.UnitTests/WorkforceEligibilityUnitTests.cs` (new),
  `tests/DentalLab.IntegrationTests/WorkforceManagementTests.cs` +
  `WorkforceManagementApiTests.cs` (new), `TestInfrastructure.cs`,
  `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`
- `docs/features/feature-06-workforce-skills-management.md` (new), this tracker


## Feature 07 completion log (2026-12-18)

- **Scope delivered:** versioned quality plans and typed inspection templates; stages/dependencies and qualification requirements; deterministic applicability and conflict detection; exact measurement units/precision/bounds; safe declarative conditions; evidence rules and private file storage; Module 06 inspector qualification; server decision engine; independent review and conditional acceptance; auto NCR/hold creation, ProductionService rework tasks and reinspection; NCR closure and hold release; release readiness/dispatch enforcement; staff Case 360 advanced quality composition; analytics and command center; responsive five-locale UI.
- **Reused ownership boundaries:** existing cases, production tasks/rework, workforce qualification provider, file store, notifications/audit, quality holds/releases and shipment dispatch gate; no duplicate domain tables or legacy endpoint removals; Module 08 not started.
- **Verification executed:** Backend unit **938/938** (13 new engine tests); new integration **4/4** (`AdvancedQualityPlanTests`) + API **2/2** (`AdvancedQualityApiTests`) + legacy QualityRelease/Shipment **22/22**; frontend `npm run verify` exit 0 = encoding **2102 files clean**, i18n **5310 base keys + satellites 0 problems**, permissions **161 scopes labelled**, TypeScript clean, Vitest includes new `qualityPlanStrings` tests, Vite build succeeded; live Playwright + axe on real dev API (5199) + Vite (5173) = **6/6 functional steps** and **90/90 locale/responsive checks** clean (0 axe any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors).
- **Migration & DB:** M144 `20261218090528_M144_AdvancedQualityPlans` applied to `DentalLabOs_Test` and `Morvariz_Platform_Dev`; 14 tables in existing `quality` schema with fail-closed organization query filters and rowversion columns.
- **Known boundaries:** CAPA/root-cause Module 08 intentionally not started; UI template builder exposes a single safe `Equals` condition while nested condition groups and inspector skill/certification requirements remain API-authorable and preserved where not edited; release request submission remains on the existing Quality Center release tab while the new queue handles decisions/restrictions; finalized inspections require a new reinspection/evidence request path; notifications are best-effort in-app; 4 pre-existing ArchitectureTests failures remain baseline debt outside Module 07.

## Files added/changed in Module 07

- Domain: `src/DentalLab.Domain/Quality/AdvancedQuality.cs` (new).
- Application: `src/DentalLab.Application/Quality/{QualityPlanContracts.cs,QualityPlanSupport.cs,QualityPlanCatalogService.cs,QualityPlanTemplateService.cs,QualityPlanService.cs,QualityPlanApplicabilityEngine.cs,QualityTemplateSchema.cs,QualityMeasurementUnits.cs,QualityDecisionEngine.cs,QualityPlanGateService.cs,QualityPlanInspectionService.cs,QualityPlanNonconformanceService.cs,QualityPlanHoldService.cs,QualityPlanAnalyticsService.cs}` (new); `Quality/Ports/AdvancedQualityStore.cs`, `Quality/Ports/QualityReleaseStores.cs`, `QualityReleaseService.cs`, `Cases/ProductionService.cs`, `Dispatch/ShipmentService.cs`, `Cases/CaseWorkspaceContracts.cs`, `Cases/Ports/CaseWorkspaceStore.cs`, `Cases/CaseWorkspaceService.cs`, `Identity/PermissionCatalog.cs`, `Notifications/NotificationService.cs`.
- Infrastructure: `Persistence/Configurations/AdvancedQualityConfigurations.cs` (new), `Quality/Stores/EfAdvancedQualityStore.cs` (new), `Workforce/Stores/WorkforceQualityInspectorQualificationProvider.cs` (new), `Persistence/Migrations/20261218090528_M144_AdvancedQualityPlans*.cs` (new), `Persistence/OperationsDbContext.cs`, `Persistence/Migrations/OperationsDbContextModelSnapshot.cs`, `Quality/Stores/QualityStores.cs`, `Cases/CaseWorkspaceStore.cs`, `DependencyInjection.cs`.
- API: `src/DentalLab.Api/Endpoints/AdvancedQualityEndpoints.cs` (new), `Program.cs`.
- Frontend: `src/components/qualityPlans/{types.ts,shared.tsx,QualityPlanDialogs.tsx,InspectionWorkspace.tsx}` (new), `src/pages/QualityPlans.tsx` (new), `src/i18n/qualityPlanStrings.ts` + test (new), `src/i18n/strings.ts`, `src/lib/permissionLabels.ts`, `src/notifications.ts`, `src/App.tsx`, `src/components/Layout.tsx`, `src/components/navMeta.ts`.
- Tests: `tests/DentalLab.UnitTests/AdvancedQualityEngineTests.cs` (new), `tests/DentalLab.IntegrationTests/AdvancedQualityPlanTests.cs` + `AdvancedQualityApiTests.cs` (new), `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`.
- Docs: `docs/features/feature-07-advanced-quality-plans.md` (new), this tracker.

## Feature 08 completion log (2026-12-18)

- **Scope delivered:** CAPA initiation from real owning-module records (Module 07 failed inspection/NCR, legacy NCR, equipment incident, production task, case feedback, internal review) or documented management source with source ownership and duplicate prevention; versioned problem/scope/impact; configurable versioned risk models (explicit scales/thresholds/limitations, server scoring); containment lifecycle with independent approval and Module 07 `QualityPlanHoldService` integration; investigation plan/participants/activities/independent conclusion review; private PDF/PNG/JPEG evidence through `IFileStore` with magic-byte/SHA-256 validation and audited download; findings with review; structured RCA (branching Five Whys, Fishbone validation states/sub-causes, DAG-validated Fault Tree, Cause-Effect mapping); verified root causes/supersession/contributing factors; corrective/preventive actions with approval, dependency DAG/gating, evidence-gated completion, owning-module change-control verification, preventive coverage targets, deadline extensions and history; effectiveness plans + server evaluation + independent review (override never to `Effective`; failed results reopen actions); recurrence monitors; server-recomputed closure readiness and strictly independent closure approval; controlled reopening; analytics with explicit definitions/drill-downs; idempotent maintenance scan/job; responsive five-locale UI.
- **Reused ownership boundaries:** no direct writes to owning-module tables. Quality-hold containment delegates to Module 07 `QualityPlanHoldService` (requires `quality.inspect`); change verification reads Quality plan/template, Production routing, Module 06 qualification/certification, Equipment, Knowledge document and Workflow records; source discovery reads owning modules with permission + branch checks; internal collaboration reuses Module 02 `CollaborationService` with Internal visibility and case-backed CAPA; evidence uses existing `IFileStore`; notifications/audit/outbox/job runner reused; new `Capa` application boundaries compile and pass architecture matrix (`Capa -> Collaboration/Files/Notifications/Quality`).
- **Invariants enforced:** observed problem, proposed cause, verified root cause, implemented action and effective action remain distinct persisted facts; corrective actions require a verified cause; preventive actions require approved risk; completion never equals effectiveness; manual override cannot force `Effective`; closure and effectiveness prerequisites are recomputed server-side; closure approval strictly rejects requester self-approval even for owners; branch-scoped members only see their branch plus branchless organization CAPAs.
- **Verification executed:** Backend unit **948/948** (new `CapaEngineTests` 10/10); new integration **5/5** (`AdvancedCapaTests` scenarios A, B, C, D, F) including full real Module 07 NCR → CAPA → hold → investigation/RCA/cause → actions/change verification → effectiveness → residual risk → hold release → closure → recurrence; new API **2/2** (`AdvancedCapaApiTests`, incl. no-slash directory route + auth/403/blind isolation); Architecture **27/31** with the same 4 pre-existing baseline failures outside Module 08; frontend `npm run verify` exit 0 = encoding **2149 files clean**, i18n **5321 base keys + satellites × 5 locales 0 problems**, permissions **172 scopes labelled**, TypeScript clean, Vitest **514/514 (43 files)** including new `capaStrings.test.ts`, Vite build succeeded.
- **Live Playwright + axe on real dev API (`Morvariz_Platform_Dev`) + Vite:** **180/180 locale/responsive audit checks clean** = 5 locales × 18 tabs (4 command-center + 14 workspace) × desktop 1440×900 + mobile 390×844: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors. **Functional 10/10** steps passed: overview/nav; setup risk-model approval + classification; rich workspace all fact domains + private PDF download; create from real NCR source; Module 02 internal conversation/message; lifecycle submit/start review + problem/scope/impact; investigation + private evidence upload; finding + Five Whys + root cause verify + investigation review; action create/approve/start; controlled reopening. Live review fixed: analytics table regions made focusable/labeled; Arabic duplicate summary label/key collision removed; optional root-cause fields persisted safely (backend 500 on null optional fields fixed; Scenario C regression now omits optional fields; functional rerun 10/10 and integration 5/5 after fix).
- **Performance (bounded dev fixture):** 35 CAPAs (25 lightweight fixture + rich CAPA), list page size 25: average **14.4–17.8 ms**, p95 **17.3–25.7 ms** across list/filter/overview/detail/actions/evidence and six analytics endpoints (see feature doc for full table); measured on bounded dev data only, not a production scalability claim.
- **Migration & DB:** `20261218114701_M145_CapaRootCauseAnalysis` applied to `DentalLabOs_Test` and `Morvariz_Platform_Dev`: 31 tables in new `capa` schema with indexes, fail-closed organization query filters and rowversion columns; Respawn test reset includes `capa`.
- **Known boundaries:** Module 09 (Job Costing & Profitability) intentionally not started; `Other` change type remains unverifiable until a configured owning verifier exists; legacy CAPA/nonconformance tables preserved untouched; notifications best-effort in-app (no email/push provider); 4 pre-existing ArchitectureTests failures remain baseline debt outside Module 08.

## Files added/changed in Module 08

- Domain: `src/DentalLab.Domain/Capa/CapaModel.cs` (new).
- Application: `src/DentalLab.Application/Capa/{CapaContracts.cs,CapaSupport.cs,CapaEngines.cs,CapaRcaValidation.cs,CapaCatalogService.cs,CapaManagementService.cs,CapaRiskService.cs,CapaContainmentService.cs,CapaInvestigationService.cs,CapaActionService.cs,CapaEffectivenessService.cs,CapaClosureService.cs,CapaCollaborationService.cs,CapaAnalyticsService.cs,CapaMaintenanceService.cs,Ports/CapaPorts.cs}` (new); `Identity/PermissionCatalog.cs`, `Notifications/NotificationService.cs`.
- Infrastructure: `src/DentalLab.Infrastructure/Capa/{Stores/EfCapaStore.cs,Stores/EfCapaIntegrationAdapters.cs,CapaMaintenanceJobHandler.cs}` (new), `Persistence/Configurations/CapaConfigurations.cs` (new), `Persistence/Migrations/20261218114701_M145_CapaRootCauseAnalysis*.cs` (new), `Persistence/OperationsDbContext.cs`, `Persistence/Migrations/OperationsDbContextModelSnapshot.cs`, `DependencyInjection.cs`.
- API: `src/DentalLab.Api/Endpoints/AdvancedCapaEndpoints.cs` (new), `Program.cs`.
- Frontend: `src/components/capa/{types.ts,shared.tsx,CapaOverview.tsx,CapaDirectory.tsx,CapaWorkspace.tsx,CapaScopeSections.tsx,CapaSourcesSection.tsx,CapaRiskContainment.tsx,CapaInvestigationPanel.tsx,CapaEvidencePanel.tsx,CapaRcaPanel.tsx,CapaRootCausePanel.tsx,CapaActionPanel.tsx,CapaEffectivenessClosure.tsx,CapaAnalyticsPanel.tsx,CapaSetupPanel.tsx}` (new), `src/pages/Capa.tsx` (new), `src/i18n/capaStrings.ts` + `capaStrings.test.ts` (new), `src/i18n/strings.ts`, `src/lib/permissionLabels.ts`, `src/notifications.ts`, `src/App.tsx`, `src/components/layout.tsx`, `src/components/navMeta.ts`.
- Tests: `tests/DentalLab.UnitTests/CapaEngineTests.cs` (new), `tests/DentalLab.IntegrationTests/{AdvancedCapaTests.cs,AdvancedCapaApiTests.cs,TestInfrastructure.cs}`, `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`.
- Docs: `docs/features/feature-08-capa-root-cause-analysis.md` (new), this tracker.

## Feature 09 completion log (2026-12-18)

- **Scope delivered:** Configurable costing settings/categories; versioned policies and effective-dated labor/equipment rates with source-document requirement and independent approval/publication; recorded exchange-rate snapshots; versioned estimates with per-line rate source/assumption, completeness, missing inputs, calculate/submit/independent approve-reject/revise/version history; actual cost ledger with manual entries (External/Packaging/Dispatch/Quality/CAPA/Manual), Inventory material consumption/waste sync valued from recorded stock-movement receipt/lot costs, FX conversion, independent verification, immutable reversal, append-only history; minimum production capture for labor time, equipment usage and shared equipment batches with approval, adjustment and missing-rate issues; overhead policies (`LaborHours`, `MachineHours`, `DirectCost`, `FixedPerJob`, `ProductionVolume`, `ProductionOperations`, validated `DeclarativeFormula`) with approval/publication, allocation runs, exact pro-rata remainder reconciliation and reversal; job directory/detail variance and profitability with separate estimated/actual/finalized/invoiced/paid/outstanding facts; by-clinic/product/work-center profitability, cost trends, rework/scrap analytics, estimation accuracy, pricing intelligence with explicit alerts; server-recomputed finalization readiness, optional independent finalization approval, immutable finalized snapshots, reconciliation, controlled reopening and post-finalization adjustment versioning; idempotent maintenance scan/job; CSV export; 24 permissions; 22 notification event types; five-locale responsive command center + 12-tab workspace.
- **Reused ownership boundaries:** reads owning records through `ICostingSourceReader` (Cases/task counts, Inventory material issues and stock-movement unit costs, Equipment, Finance invoices/payments, member names); never writes owning-module tables; equipment usage references existing Equipment identity; clinic portal principals are rejected from costing services; audit/outbox/notification/job runner infrastructure reused; `Costing` application boundary added to architecture matrix (`Costing -> Notifications`).
- **Invariants enforced:** no fabricated rates/FX/material valuations/revenue/profit; missing rate, missing FX, missing material valuation, pending approvals and unconverted entries surface as explicit issues/unavailable states and block finalization; finalized entries immutable; post-finalization approved adjustments create a new finalization version and supersede the prior snapshot without mutating it; WIP excludes finalized jobs and shows explicit exclusion; paid cash never substituted for revenue.
- **Verification executed:** Backend unit **958/958** (new `CostingEngineTests` 10/10); targeted costing integration **11/11** (`AdvancedCostingTests` 9/9 + `AdvancedCostingApiTests` 2/2); full integration **1244/1250** with 6 failures outside Module 09 (2 AI provider reliability, WorkflowChecklistGate, QueryAudit InventoryBalances count, Copilot reliability, CaseCollaboration idempotency/concurrency; no costing failures); Architecture **27/31** (same 4 pre-existing baseline failures outside module); frontend `npm run verify` exit 0 = encoding **2190 files clean**, i18n **5345 base keys + satellites × 5 locales 0 problems**, permissions **196 scopes labelled**, TypeScript clean, Vitest **517/517 (44 files)** including new `costingStrings.test.ts`, Vite build succeeded.
- **Live Playwright + axe on real dev API (`Morvariz_Platform_Dev`) + Vite:** **160/160 locale/responsive audit checks clean** = 5 locales × 16 tabs (4 command-center + 12 workspace) × desktop 1440×900 + mobile 390×844: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, 0 page/console/server errors. **Functional 12/12** steps passed: overview; directory filter + CSV export; open rich finalized job; all 12 workspace tabs; materials source sync; entry history dialog; reconciliation passed; settings save 30→31→30; category creation; estimate builder create/calculate/submit; adjustment request via owner UI + independent reviewer UI approval generating a new finalization version. Live review fixes: finalized-job WIP tab no longer calls excluded WIP endpoint (explicit exclusion panel; full audits rerun clean with 0 console errors); `CostingPage` no longer hides page from non-roster costing reviewers lacking `users.read` (mirrors layout shell, server remains authority).
- **Performance (bounded dev fixture):** 21 jobs in directory (1 rich finalized job + 20 accepted fixture jobs), 15 live HTTP iterations per endpoint: averages **15.8–89.1 ms** / p95 **18.8–125.8 ms** across 24 endpoints (list 31.2, filtered 25.5, overview 27.8, job detail 89.1, analytics 26.0–30.4, export 29.8 ms average; see feature doc table). Bounded fixture measurement only; not a scalability guarantee.
- **Migration & DB:** `20261218160034_M146_JobCostingProfitability` applied to `DentalLabOs_Test` and `Morvariz_Platform_Dev`: 21 tables in new `costing` schema with indexes, fail-closed organization query filters and rowversion columns; Respawn test reset includes `costing`. Additive M137–M146 had earlier been applied to `DentalLabOs_Design` by the design-time default connection before explicit dev/test targeting; no rollback performed and design DB is not the runtime database.
- **Known boundaries:** Module 10 (Advanced Inventory & Traceability) intentionally not started; backend supports PUT edits of existing drafts/policies/rates/overhead policies and maintenance scan triggers while UI focuses on creation/lifecycle/workspace controls; UI surfaces open issues but has no manual maintenance-scan button; full integration retains 6 out-of-module failures; 4 pre-existing ArchitectureTests baseline failures remain outside Module 09; a few compact display fragments (`min`, `Target`, `scrap`, raw behavior enum values) and server-generated audit/requirement strings appear in English; notifications best-effort in-app.

## Files added/changed in Module 09

- Domain: `src/DentalLab.Domain/Costing/CostingModel.cs` (new).
- Application: `src/DentalLab.Application/Costing/{CostingContracts.cs,CostingSupport.cs,CostingEngines.cs,CostEntryWriter.cs,CostEntryViewService.cs,CostingCatalogService.cs,CostEstimateService.cs,CostLedgerService.cs,CostLaborEquipmentService.cs,CostOverheadService.cs,CostProfitabilityService.cs,CostProfitabilityReports.cs,CostFinalizationService.cs,CostingMaintenanceService.cs,Ports/CostingPorts.cs}` (new); `Identity/PermissionCatalog.cs`, `Notifications/NotificationService.cs`.
- Infrastructure: `src/DentalLab.Infrastructure/Costing/{Stores/EfCostingStore.cs,Stores/EfCostingSourceReader.cs,CostingMaintenanceJobHandler.cs}` (new), `Persistence/Configurations/CostingConfigurations.cs` (new), `Persistence/Migrations/20261218160034_M146_JobCostingProfitability*.cs` (new), `Persistence/OperationsDbContext.cs`, `Persistence/Migrations/OperationsDbContextModelSnapshot.cs`, `DependencyInjection.cs`.
- API: `src/DentalLab.Api/Endpoints/AdvancedCostingEndpoints.cs` (new), `Program.cs`.
- Frontend: `src/components/costing/{types.ts,shared.tsx,CostingOverview.tsx,CostingDirectory.tsx,CostingWorkspace.tsx,CostingEstimatePanel.tsx,CostingLedgerPanels.tsx,CostingLaborEquipmentPanels.tsx,CostingOverheadPanel.tsx,CostingAnalysisPanels.tsx,CostingAnalyticsPanel.tsx,CostingSetupPanel.tsx}` (new), `src/pages/Costing.tsx` (new), `src/i18n/costingStrings.ts` + `costingStrings.test.ts` (new), `src/i18n/strings.ts`, `src/lib/permissionLabels.ts`, `src/notifications.ts`, `src/App.tsx`, `src/components/layout.tsx`, `src/components/navMeta.ts`.
- Tests: `tests/DentalLab.UnitTests/CostingEngineTests.cs` (new), `tests/DentalLab.IntegrationTests/{AdvancedCostingTests.cs,AdvancedCostingApiTests.cs,TestInfrastructure.cs}`, `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`.
- Docs: `docs/features/feature-09-job-costing-profitability.md` (new), this tracker.

## Feature 10 completion log (2026-12-18)

- **Scope delivered:** Extended existing inventory ledger and `inventory` schema with organization settings; warehouses/explicit memberships; location storage profiles; material inventory profiles; variants and units; goods receipts with partial receive and incoming-inspection decisions; effective expiry/opened-package control; batch split/repackage/merge with genealogy; quantity/whole-lot quarantine and decisions; FEFO/FIFO/specific-batch availability evaluation and reservations reusing `Reservations` + `Reserve` movements; SoD transfer and adjustment workflows; storage readings/deviations with auto-quarantine; bidirectional batch/case/manufacturer-lot/receipt traceability with CSV export; recall impact (confirmed vs potential cases), containment, review and closure; replenishment; valuation with unvalued/partial/unavailable disclosure; overview/analytics; reconciliation checks; maintenance scan + queued job; 13 permission scopes (209 total) and 29 notification events; responsive 5-locale command center extension.
- **Reused ownership boundaries:** `StockMovements` remains sole quantity authority and `Reservations` allocation authority; historical movements are never rewritten; no direct writes to Cases/Production/Quality/CAPA/Equipment tables; quality holds read via existing `IQualityHoldStore`; audit/outbox/notifications/job queue reuse existing platform services; `Inventory -> Notifications` architecture matrix edge deliberately added; `Inventory` boundary compiles and passes architecture checks.
- **Invariants enforced:** effective expiry = `UsableUntilDate ?? ExpiryDate`; opening never extends beyond original expiry; active quarantines/holds exclude available stock; negative stock prevented; issue/consumption records exact lot/case/task provenance; missing costs/legacy lot-less issues produce explicit limitations/warnings; recall contain marks lot `Recalled`, quarantines remaining stock and releases active reservations before review/closure; adjustment/transfer approvals reject self-approval; rowversion/idempotency guards return 409 conflicts.
- **Verification executed (backend):** Unit **965/965** (new `InventoryAdvancedRulesTests` 7/7); new targeted integration **11/11** after final ordering fix = `AdvancedInventoryTests` 9/9 + `AdvancedInventoryApiTests` 2/2; legacy inventory/count/genealogy **53/54** with only pre-existing `QueryAuditTests.InventoryBalances_CommandCount_IsBounded` failing before rebase; pre-rebase second full integration run **1253/1261** = 7 failures outside Module 10 + 1 Module 10 reservation allocation ordering failure fixed in `MaterialReservationService`; **post-rebase** (merged remote `30c8de50`/`24bf4eb9` with conflict resolution): solution build 0 errors, Architecture **31/31** (previous four baseline failures fixed upstream), targeted Module 10 + QueryAudit **12/12** (QueryAudit bounded now passes via remote batching extended with Module 10 semantics), and targeted previously failing out-of-module classes **33/34** (unrelated `LoadConcurrencyTests.Concurrent_Distinct_Case_Creates_All_Persist_No_Duplicates` remains).
- **Verification executed (frontend):** encoding **2240 files clean**; i18n base keys + satellite × 5 locales **0 problems**; permissions **209 scopes labelled**; TypeScript clean; Vitest **520/520 (45 files)** including `advancedInventoryStrings.test.ts`; Vite production build succeeded (InventoryCenter lazy chunk includes new panels); `npm ci` after rebase reported 0 vulnerabilities.
- **Live Playwright + axe on real dev API (`Morvariz_Platform_Dev`) + Vite:** **140/140 locale/responsive audits clean** = 5 locales × 14 tabs × desktop 1440x900 + mobile 390x844: 0 axe wcag2a/aa violations any severity, 0 overflow, 0 sub-44px targets, 0 raw keys, correct lang/dir, 0 page/console/server errors. **Functional 17/17** steps passed with real seeded inventory fixtures and an invited reviewer for independent approval: 14 tabs; warehouse members/create; material profile load; receipt draft-submit-receive-accept; batch open + quarantine create/release; availability evaluate; reservation create/confirm; adjustment create + reviewer approve + owner post; transfer reviewer approve + owner dispatch/receive; batch/case/manufacturer-lot/receipt trace + CSV download; recall contain/review/close; storage reading + seeded deviation resolve; insights reconciliation/maintenance/settings save 31→30.
- **Performance (bounded dev fixture):** 16 lots, 6 active materials, 11 warehouses, 11 locations, valuation Complete (19 lines, 2170 USD total); 15 live HTTP iterations per endpoint across 25 endpoints: averages **12.2–81.6 ms**, p95 **18.2–121.3 ms** (overview 81.6, batches 49.9, quarantines 66.9, availability 26.1, trace batch 17.4, recall impact 19.1, replenishment 69.7, valuation 32.0, reconciliation 28.9); bounded fixture only, not a scalability guarantee.
- **Migration & DB:** `20261218183858_M147_AdvancedInventoryTraceability` applied to `DentalLabOs_Test` and `Morvariz_Platform_Dev`: 19 new tables in existing `inventory` schema plus additive columns/indexes and fail-closed organization filters/rowversions; test reset covers `inventory`.
- **Known boundaries:** Module 11 (Procurement & Supplier Management) intentionally not started; UI covers primary workflows while some API-authorable details (variants, allowed categories list, recall CAPA/NCR links, per-line receipt destination override, unit editing, queued scan job UI) are not inline-editable; server-generated notes/gaps/evidence strings and some compact technical fragments remain English server data; notifications best-effort in-app; post-rebase unrelated `LoadConcurrencyTests.Concurrent_Distinct_Case_Creates_All_Persist_No_Duplicates` stress test still fails outside module; adjustment cancel endpoint not implemented. Rebase conflict fixes: extended remote batched `IneligibleOnHandByCellAsync` with Module 10 effective-expiry/quarantine rules and kept `QuarantinedQuantityAsync`; aligned `CapaInvestigationService`/`QualityPlanInspectionService` to use both `Files` (`FileNameSanitizer`) and `Files.Ports` (`IFileStore`) after remote namespace move.

## Files added/changed in Module 10

- Domain: `src/DentalLab.Domain/Inventory/InventoryAdvanced.cs` (new); `Inventory.cs`, `InventoryIntelligence.cs` (modified).
- Application: `src/DentalLab.Application/Inventory/{AdvancedInventoryContracts.cs,AdvancedInventorySupport.cs,AdvancedInventoryCatalogService.cs,GoodsReceiptService.cs,BatchQuarantineService.cs,MaterialReservationService.cs,StockOperationsService.cs,TraceabilityRecallService.cs,InventoryInsightsService.cs,InventoryAdvancedRules.cs,Ports/AdvancedInventoryPorts.cs}` (new); `InventoryService.cs`, `InventoryIntelligenceService.cs`, `Ports/InventoryStores.cs` (modified); `Identity/PermissionCatalog.cs`, `Notifications/NotificationService.cs`.
- Infrastructure: `src/DentalLab.Infrastructure/Inventory/Stores/EfAdvancedInventoryStore.cs`, `InventoryMaintenanceJobHandler.cs` (new); `Inventory/Stores/InventoryStores.cs`, `Persistence/Configurations/InventoryAdvancedConfigurations.cs` (new), `InventoryConfigurations.cs`, `OperationsDbContext.cs`, `Migrations/20261218183858_M147_AdvancedInventoryTraceability*.cs` (new), `OperationsDbContextModelSnapshot.cs`, `DependencyInjection.cs`.
- API: `src/DentalLab.Api/Endpoints/AdvancedInventoryEndpoints.cs` (new), `Program.cs`.
- Frontend: `src/components/inventoryAdvanced/{types.ts,shared.tsx,WarehousesPanel.tsx,ReceiptsPanel.tsx,BatchesPanel.tsx,ReservationsPanel.tsx,OperationsPanel.tsx,TraceRecallPanel.tsx,StoragePanel.tsx,InsightsPanel.tsx}` (new); `src/pages/InventoryCenter.tsx`; `src/i18n/advancedInventoryStrings.ts` + `advancedInventoryStrings.test.ts` (new); `src/i18n/strings.ts`; `src/lib/permissionLabels.ts`; `src/notifications.ts`.
- Tests: `tests/DentalLab.UnitTests/InventoryAdvancedRulesTests.cs` (new); `tests/DentalLab.IntegrationTests/{AdvancedInventoryTests.cs,AdvancedInventoryApiTests.cs}` (new); `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`.
- Docs: `docs/features/feature-10-advanced-inventory-traceability.md` (new), this tracker.

## Continuation checklist (next session)

1. Module 10 is `COMPLETE`; Feature 11 (Procurement & Supplier Management) is `NOT STARTED` and was not started by this increment. Begin it only when its directive is supplied.
2. Keep all commits local only (no push); re-run evidence-backed verification before updating tracker status for any future module.
3. Preserve Modules 01-10 surfaces and real API/i18n/a11y guarantees; reuse existing authorization, cases, inventory, equipment, production, quality, workforce, files, finance, collaboration, notifications, audit and job infrastructure without duplicating domains.
4. ArchitectureTests is 31/31 after merging remote `30c8de50`; QueryAudit InventoryBalances command count is fixed via remote batching extended with Module 10 rules. Treat the unrelated `LoadConcurrencyTests.Concurrent_Distinct_Case_Creates_All_Persist_No_Duplicates` stress failure and any remaining out-of-module full-integration triage items as known debt; add only deliberate curated matrix edges when a future module needs them.
5. Module 09 contracts to preserve: costing reads owning modules only via `ICostingSourceReader`/narrow stores and never writes owning tables; no invented rates, FX, material valuations, revenue or profit; missing data blocks finalization with explicit issues; finalized entries/snapshots immutable; post-finalization adjustments create new finalization versions; reporting currency lock and historical conversion snapshots preserved; finalized jobs excluded from active WIP; clinic portal never sees internal costs; cost exports stay permission-protected.
6. Module 10 contracts to preserve: `StockMovements` remains sole quantity authority and `Reservations` allocation authority; historical movements are never rewritten; effective expiry (`UsableUntilDate ?? ExpiryDate`) and open-package caps; quarantine/hold exclusions and negative-stock prevention; exact lot/case/operation issue-consumption provenance; missing costs/legacy lot-less provenance remain explicit; recall containment quarantine/reservation release/closure sequence; warehouse explicit membership/branch isolation, SoD approvals, rowversion/idempotency and blind 404s; clinic portal never sees inventory-ops or internal valuation/traceability.
