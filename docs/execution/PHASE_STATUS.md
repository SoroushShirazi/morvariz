# Morvariz — Phase Status (510 phases)

Legend: VERIFIED / IN_PROGRESS / IMPLEMENTED_NOT_VERIFIED / NOT_STARTED /
BLOCKED / DEFERRED_WITH_REASON. Aspects per group: R requirements · D domain ·
B database · A backend/API · F frontend · I integration · S security ·
L language/mobile · T tests · O ops. A phase is VERIFIED only with real
behavior + tests + evidence (never by inspection alone).

## G01 Command Center 001–010 — VERIFIED (dashboard + attention + drills)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:VERIFIED.
Live KPIs + queue deep links + rule-based attention section with deep links per
group; low-stock/QC-fail/unpaid/failed-delivery drills land on filtered lists.
dashboard.spec + exceptions.spec green ×2 viewports.

## G02 Production Digital Twin 011–020 — NOT_STARTED
All aspects NOT_STARTED. Flat tasks + inspections exist as data source; no stage
visualization. Honest render from recorded history only (no demo animation).
After: G11/G13 stage model decision.

## G03 Predictive Deadlines 021–030 — IN_PROGRESS (rules) / BLOCKED (ML)
R:IN_PROGRESS D:BLOCKED A:BLOCKED F:IN_PROGRESS I:NOT_STARTED S:VERIFIED
L:VERIFIED T:IN_PROGRESS O:NOT_STARTED. No ML provider → no statistical claims.
Rule-based at-risk (overdue + open-task load) partially live on dashboard.
Next: explicit at-risk list with reasons (no probabilities).

## G04 What-if Simulator 031–040 — NOT_STARTED
All NOT_STARTED. Needs capacity model (G11/G32). No fabricated simulation.

## G05 Exception Center 041–050 — VERIFIED (this session, rule-based)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
ExceptionService: 13 detectors (overdue, awaiting-acceptance with age, stalled,
failed-QC, low-stock, unpaid-overdue, delivery-failed, out-for-delivery),
per-category permission gating, GET /orgs/{id}/exceptions, Home attention
section with deep links, ExceptionTests 5/5, exceptions.spec 12/12 (both viewports).
No ML/probability claims (E-510-02). This mission: 13th detector
`open-revision-requests` (G09-S3 open requests with case links, cases.read
gate, no thresholds/SLA invented) + label ×4.

## G06 Dentist Workspace 051–060 — S4 LANDED (approvals need product semantics)
S1–S3 VERIFIED and committed. S4 (this session, uncommitted): portal file exchange — clinic uploads through the hardened pipeline (scope-forced, case-linked, working-status gate, no supersede) + list/download + lab linkage + sniffing/closed-case guards. Approvals deferred: no defined dentist-decision semantics (open product question). OQ-1/2/3 still open.

## G07 Smart Intake 061–070 — IN_PROGRESS (wizard done; conditional fields open)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. Case creation + preflight exist, plus the
pre-submit gap summary. F flipped VERIFIED this mission: 4-step intake wizard
(clinic+patient → lines → schedule+notes → review), same draft/DTO/endpoint,
free navigation with step indicator + position label, review-gated submit
(disabled while gaps exist; server still validates), 7 keys ×4. One real
defect found + fixed en route: a stray successful submission mid-navigation
in the single-form version (trace-proven POST 201 + reset); only the review
step is a `<form>` now, so navigation can never submit. Evidence: cases.spec
16/16, full E2E 268/268 + 8 skips, backend 30+4+217=251/251. Still missing:
conditional fields (no requirement defines the conditions — none invented).

## G08 Tooth Map 071–080 — VERIFIED
All VERIFIED (Odontogram + dental-chart/chart-navigation E2E green).
Numbering/configurable policies documented; no invented clinical rules.

## G09 Design Review 081–090 — VERIFIED 9/10 + S2/S3 (O:NOT_STARTED)
R/D/B/A/F/I/S/L/T VERIFIED for the S1 file-versions slice: chain links
(`SupersedesAssetId` + denormalized `Version`) with a filtered unique index on
the predecessor (one successor per asset — chains, never branches), identical-SHA
re-uploads rejected as conflicts (orphan bytes cleaned up), predecessors
re-checked blind (cross-org/deleted/unknown → 404), and no auto-attach — a new
version serves no case until explicitly attached. Upload takes the predecessor
as a query-string scalar (`?supersedesAssetId=`, same proven pattern as `caseId`
— minimal APIs do not bind scalar multipart fields alongside IFormFile). Case
files UI shows `vN` pills plus a New-version-of picker (2 keys ×4). M29 additive
(nullable column + `Version` default 1 + filtered unique index; SQL reviewed,
Test DB at M29, Dev untouched). Evidence: M07AssetTests 6/6 (new chain+guards
test), files.spec version test ×2, full E2E 256/256 + 8 skips, backend
30+4+212=246/246. O stays NOT_STARTED (honest per-aspect rule). S2 done this mission:
pinned approvals (`DesignApproval` immutable rows + `CaseDesignPin` one-per-case,
M30, approve/pin/unpin/list with `cases.update` authority, blind 404s,
`case.design-*` events + `design.*` audit, ApprovalsSection UI with pinned
banner + history, 10 keys ×4; E-510-09 records the semantics). Evidence:
DesignApprovalTests 2/2, design.spec ×2, full E2E 258/258 + 8 skips, backend
30+4+214=248/248. S3 done this mission: revision requests
(`DesignRevisionRequest` with Open → Resolved | Rejected terminal lifecycle,
M31, create/list/resolve/reject with `cases.update` authority, blind 404s,
409 on re-close, `case.review-*` events + `review.*` audit, RevisionSection UI
with ReasonDialog-gated closing, 9 keys ×4; E-510-10 records the semantics).
Evidence: DesignRevisionTests 2/2, design.spec revision test ×2, full E2E
260/260 + 8 skips (one transient flake on the first full run, two clean
re-runs), backend 30+4+216=250/250. G09 scope now complete except O and the
portal-gated conversation partition (REQ-DSN-02, blocked on G06 auth).

## G10 Conversation Timeline 091–100 — VERIFIED (timeline kinds/threads/files; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
CaseNote Kind (Message/Decision/Approval) + ReplyToNoteId (same-case threading)
+ AttachmentAssetId (must be a file already linked to the case); M22 additive.
CaseNoteRequest extended backward-compatibly + validator; NotesSection kind
select/reply/attach with pills and thread display (fa/en/ar/de); DentalChartTests
timeline fact; timeline.spec 2/2 ×2; files.spec re-scoped (attach dropdown lists
case files — page-wide exact-text match became ambiguous, section-scoped instead).
Read/delivery status deliberately NOT implemented: not in the source intro, would
be invented scope (see DECISIONS.md).

## G11 Scheduler 101–110 — NOT_STARTED / BLOCKED (policy)
R:BLOCKED D:NOT_STARTED B:NOT_STARTED A:NOT_STARTED F:NOT_STARTED I:NOT_STARTED
S:VERIFIED L:VERIFIED T:NOT_STARTED O:NOT_STARTED. Blocked: working-time policy
+ stage model (OQ open). Safe default in force: flat task lifecycle, no fake
capacity promises.

## G12 Skills Matrix 111–120 — IN_PROGRESS (S1 VERIFIED; S2 guards VERIFIED, O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. S1 delivered: `Skill` catalog (unique
per org) + `MemberSkill` grants with free-text levels (labels, never scores)
+ `MemberCredential` records with expiry facts (expired/expiring/valid/none,
never auto-suspension) with M28 (`identity.Skills/MemberSkills/
MemberCredentials`); `SkillService` (users.read lists, users.manage writes,
blind 404s, structural changes audited) served by 7 endpoints (list/create
skills, capabilities, grant/revoke skill, add/remove credential); Members
skill catalog + per-member capabilities UI (grant/revoke, credential add/
remove with expiry pills, 11 keys ×4). Two real defects fixed en route:
key-based deletes for grants/credentials (tracked-entity conflict), and
`IgnoreQueryFilters` on delete queries (global filter silently matched
nothing without ambient scope). Evidence: SkillTests 2/2, workspace.spec
skills test ×2, full E2E 250/250 + 8 skips, backend 30+4+210=244/244.
O stays NOT_STARTED (honest per-aspect rule). S2 delivered (E-510-14, REQ-ORG-05/
REQ-WKF-04): `ProductionTask.RequiredSkillId` (nullable Guid ref, ADR-0008, M33
`cases` additive) set at creation (tasks.create) or via set/clear endpoint
(tasks.update, non-terminal); guards on create/rework-with-assignee, reassign/
substitution (tasks.assign) and start (last gate); Validation names the skill;
revocation never auto-unassigns; capacity/workload explicitly out; tasks without
a requirement unaffected. CaseDetail create picker + row display + set/clear
select (2 keys ×4). Evidence: TaskSkillGuardTests 2/2, production.spec skill
test ×2, backend 30+4+221=255/255, full E2E 272/272 + 8 skips.
Still missing: equipment authorizations (G14), training/evaluations — tracked,
not claimed. Equipment-authz audit 2026-10-22: NO approved interpretation
exists anywhere (catalog, ADRs, DECISIONS, roles-and-permissions, BLOCKERS).
`downtime.record` sits unused in the permission catalog; the roles matrix has an
Equipment Tech column but no member↔machine mapping; REQ-WKF-06 (reroute) needs
downtime windows + a task↔equipment link, neither of which exists. Competing
guesses — (a) gate maintenance.execute per machine, (b) gate task assign/start
per machine, (c) operator whitelist — are all unapproved. Minimum owner
decision: which operation is gated, and whether tasks reference machines at
all. Not implemented (would invent policy).

## G13 Work Instructions 121–130 — IN_PROGRESS (checklists + guardrail VERIFIED slice)
R:VERIFIED D:IN_PROGRESS B:VERIFIED A:IN_PROGRESS F:IN_PROGRESS I:IN_PROGRESS
S:VERIFIED L:VERIFIED T:IN_PROGRESS O:NOT_STARTED. Task title/notes existed;
this turn delivered checklists + the completion guardrail: `TaskChecklistItem`
(positioned steps, done flags + timestamps) with M27 (`cases.TaskChecklistItems`);
`ProductionService` checklist CRUD (tasks.update, non-terminal tasks only,
add/remove audited) with a server-enforced completion guard (open items →
conflict); 4 endpoints (list/add/set-done/remove); expandable per-task
checklist UI on CaseDetail (lazy load, local mutator, 3 keys ×4). Two real
defects fixed en route: (1) `useMutation().run` returns void — success
side-effects must live inside the action + refresh callback (the established
pattern), not `.then` on its result; (2) checklist mutations must not use the
parent runner (the case-body `detail.loading` gate unmounts everything on
refresh, wiping the open panel). Still missing: per-stage instructions,
acceptance criteria. Evidence: TaskChecklistTests 2/2, production.spec
checklist test ×2, full E2E 244/244 + 8 skips, backend 30+4+203=237/237.

## G14 Equipment 131–140 — VERIFIED 9/10 + S1 (O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. S1 scope (REQ-EQP-01, E-510-13):
Equipment + MaintenanceOrder domain (Active/OutOfService/Retired terminal,
Open→Done|Cancelled terminal); EquipmentService (unique serial per org,
reason-required out-of-service, blind cross-org); M32 equipment schema (Test
DB applied); 11 endpoints (register/transitions/maintenance/overdue);
Equipment page (registry/overdue/detail, dialogs, 17 keys ×4, StatusText map
extended); EquipmentTests 2/2, equipment.spec ×2; full E2E 270/270 + 8 skips.
Calibration enforcement (OQ-S6), downtime windows (EQP-02), assignment guards
deferred to later slices.

## G15 Quality Intelligence 141–150 — VERIFIED (this session, rule-based stats)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
ProductionService.QualitySummaryAsync (recent-200 window: fail rate, top-5
defect reasons, rework-task count, recent failures with case links),
GET quality/summary (quality.read), Home quality strip + deep links
(fa/en/ar/de), ProductionTests quality fact, exceptions.spec quality test ×2.
No corrective-effectiveness judgments beyond recorded rework counts.

## G16 Copilot 151–160 — BLOCKED
All BLOCKED. No AI provider, account, or data-handling approval (D-AI-1: no
patient data leaves the boundary). Rule-based Q&A is NOT a copilot — not claimed.

## G17 Document Intelligence 161–170 — BLOCKED
All BLOCKED (needs OCR/AI provider). Original file + human correction
traceability required when built.

## G18 Anomaly Detection 171–180 — VERIFIED 9/10 (O:NOT_STARTED)
Rule-based threshold flags only, folded into the G05 engine as specified —
no ML anomaly claims. Three detectors in `ExceptionService` reusing existing
ports (no schema change): `unusual-consumption` (inventory.read; trailing-7d
use vs prior-23d daily average, flags above 2× with both figures stated),
`rework-spike` (quality.read; ≥3 rework tasks created in 7d, items link cases),
`odd-durations` (tasks.read; InProgress/Blocked tasks started >14d ago with
age stated). Same permission-gating + blind cross-org behavior as siblings.
Home attention labels + links (3 keys ×4; spike/duration items deep-link cases,
consumption links inventory). Evidence: ExceptionTests 4/4 (new threshold test
with backdated-history simulation + gating + isolation), exceptions.spec spike
test ×2, full E2E 254/254 + 8 skips, backend 30+4+211=245/245. O stays
NOT_STARTED (honest per-aspect rule).

## G19 Demand/Stock Forecasting 181–190 — VERIFIED 9/10 (O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. Honest-statistics projection only, as
sourced: trailing-window average daily use (consume + waste, item units, never
converted) × an explicit lead-time assumption vs live on-hand + open PO
inflow; shortfall is a rule flag (coverage < 0), never a score/ETA; no
auto-purchase anywhere. `DemandOutlookService` (bounded: 50 items, 5000
movements, 100 open orders, all disclosed) + `GET inventory/demand`
(inventory.read, blind 403 cross-org); Inventory "Demand outlook" section
(window/lead inputs, assumption labeled, shortfall pills, 6 keys ×4);
movement types also moved to `StatusText` (9 keys ×4, 3 sites). No schema
change (new `ListSinceAsync` port method only). Evidence: DemandOutlookTests
2/2 (flag math, inflow offset, gate/validation/isolation), inventory.spec
outlook test ×2, full E2E 246/246 + 8 skips, backend 30+4+205=239/239.
O stays NOT_STARTED (honest per-aspect rule).

## G20 Automation Builder 191–200 — DEFERRED_WITH_REASON
Rule engine with versioning/dry-run/audit/loop-guard is a large build needing
G05 detectors + G43 delivery seams first. Deferred; G05 worklists are the manual
precursor. Reason recorded; not silently dropped.

## G21 Profitability 201–210 — IN_PROGRESS
R:VERIFIED D:IN_PROGRESS B:VERIFIED A:IN_PROGRESS F:NOT_STARTED I:NOT_STARTED
S:VERIFIED L:VERIFIED T:IN_PROGRESS O:NOT_STARTED. Material consumption costs
exist per case; labor time does NOT → no full-cost claims. Next: material-cost
rollup per case (labeled estimate, policy-pending). Investigated 2026-10-21:
consume/waste movements record NULL unitCost/currency (InventoryService), and
the domain marks valuation explicitly out of scope — any rollup needs a
costing-policy decision first (lot-matching/FIFO); no fabricated costs (see
TEST_EVIDENCE G07 entry for the investigation record).

## G22 Pricing/Contracts 211–220 — VERIFIED (workflow exception open)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS. Lists/overrides/validity/snapshots green.
Open: price-change approval workflow (needs policy decision, OQ).

## G23 Clinic Statements 221–230 — VERIFIED (this session)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
FinanceService.StatementAsync (live-receivables-only totals per currency,
500-line cap disclosed, history retained), GET clinic statement endpoint
(finance.read), ClinicDetail section + client-side CSV export, FinanceTests
statement fact, finance.spec statement+CSV test ×2. Payment-application rules
beyond FIFO-display stay open (no policy invented).

## G24 Cash Flow 231–240 — VERIFIED (rule-based forecast; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
FinanceService.ForecastAsync over live receivables (Issued/PartiallyPaid with
balance; drafts/cancelled/paid excluded; no-date dues counted as undated only):
collected-in-period from recorded payments, overdue vs expected-in-period by due
week (Monday buckets) with invoice drill-down, per-currency totals, 500-read cap
disclosed, 366-day window bound. No outflows exist in the system — no net closing
position is projected and the UI states the limits (never a guaranteed balance).
GET finance/forecast (finance.read) + Finance page (period/clinic filters, CSV,
fa/en/ar/de) + nav; FinanceTests forecast fact; forecast.spec 2/2 ×2; finance.spec
unbroken. B aspect: no schema change required (reads M16 billing tables).

## G25 Financial Approval/Audit 241–250 — IN_PROGRESS / BLOCKED (policy)
R:BLOCKED D:IN_PROGRESS B:VERIFIED A:IN_PROGRESS F:IN_PROGRESS I:NOT_STARTED
S:VERIFIED L:VERIFIED T:IN_PROGRESS O:NOT_STARTED. Issue/cancel/payment guards
exist. Blocked: thresholds, credit, overpayment policy, refunds (OQ-B03).
Safe defaults in force (D-FIN-1..4).

## G26 Traceability 251–260 — VERIFIED (this session)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
Lots now flow receipt → reserve (validated: must have been received for the
item) → consume/waste movements; M20 Reservation.Lot; GET lots/usage recall
(receipts + case-linked consumptions, 200-page caps disclosed); Inventory lot
input + trace section (fa/en/ar/de); InventoryTests lot fact; inventory.spec
lot journey ×2; cross-org blind.
Fixed en route: UI sent `idempotencyKey` while the API reads `opKey` —
duplicate protection was silently dead on all 7 inventory mutations; fixed all
sites (CaseDetail payments already correct).

## G27 Procurement 261–270 — VERIFIED (this session)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
Suppliers (no-delete, open-order deactivate guard), requests
(Draft→Submitted→Approved/Rejected/Cancelled, one-order-per-request),
orders (direct or from request, lines, send/cancel/close), receipt MATCHING
against posted inventory movements only (MovementId unique index,
over-receive rejected, serializable, damage notes) — double-count
structurally impossible. M19 procurement schema. ProcurementService +
13 endpoints (procurement.request/approve/order), Procurement page (3 tabs) +
nav (fa/en/ar/de, 667 keys), ProcurementTests 4/4, procurement.spec 2/2 ×2,
cross-org blind. G30 supplier intel VERIFIED 9/10 (O pending) — see G30 note.

## G28 Mobile Stock 271–280 — IN_PROGRESS
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:IN_PROGRESS I:NOT_STARTED
S:VERIFIED L:VERIFIED T:VERIFIED O:NOT_STARTED. Responsive inventory pages green;
missing: barcode/QR scan path (device-dependent; manual entry stays).

## G29 Multi-location 281–290 — VERIFIED (re-confirmed)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS. Locations + transfers with in-transit
states exist. Re-confirmed via the post-G48 full E2E gate (212 passed,
inventory.spec green, this session).

## G30 Supplier Intelligence 291–300 — VERIFIED 9/10 (O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. SupplierIntelService aggregates persisted
M19 purchase rows into counted facts only — order counts by status, ordered/
received quantities, spend per currency (priced lines), receipt + discrepancy
counts, recent orders, rule-fired warnings (receipt-discrepancies, closed-short).
No scores, ratings, ETAs, or rankings anywhere (asserted in tests). No new
tables. `GET suppliers/{id}/intel` (procurement.request, blind 404 cross-org).
Expandable SupplierIntel UI (9 intel keys ×4). Evidence: SupplierIntelTests 2/2,
procurement.spec intel assertions (expand row, Orders:1, Fill:100/100,
Receipts:1 (1), warnings, blind cross-org intel 404), full E2E 232/232 + 8 skips.
O stays NOT_STARTED: no ops/release artifact for intel (honest per-aspect rule).

## G31 Self-Service 301–310 — VERIFIED 9/10 (O:NOT_STARTED)
R:IN_PROGRESS D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. Leave/sick requests with human approval
delivered: `LeaveRequest` (inclusive day ranges, no balances — no accrual
policy exists, none invented) with M26 (`identity.LeaveRequests`);
`LeaveService` (Draft→Submitted→Approved/Rejected, Cancel from Draft/
Submitted; self or users.manage act; reviewers need users.manage and can
never decide their own request; overlapping active ranges rejected; blind
404s; every transition audited); 6 endpoints (create/list/submit/approve/
reject/cancel); Members "Time off" section (own create/submit/cancel,
approve/reject only when the server reports `canReview`, 6 keys ×4;
managers acting on others' drafts via UI intentionally out of scope).
Evidence: LeaveTests 2/2 (flow/SoD/overlap/access/audit), leave.spec 3×2
(UI journey + API SoD/overlap/blind + away-today strip), full E2E 268/268 + 8
skips, backend 30+4+217=251/251. R flipped VERIFIED this mission: Away-today
strip on the Time-off section (approved absences overlapping the device-local
day, derived from the already-fetched list — no new endpoint; empty state says
"visible", never "everyone", since restricted viewers see only their own
rows). O stays NOT_STARTED (honest per-aspect rule).

## G32 Shifts/Capacity 311–320 — NOT_STARTED / BLOCKED (policy)
Blocked: shift calendar + working-time policy (OQ open). No invented calendars.

## G33 Skills Growth 321–330 — NOT_STARTED
Depends G12. Training records + evaluations + growth plans.

## G34 Request Center 331–340 — NOT_STARTED (scope mapped 2026-10-21)
Typed internal requests (leave/purchase/repair/access/overtime) with per-type
approval flow + history. Sizable; after G27/G31 patterns proven. Scope mapping
(no code claimed): leave is delivered by G31 (LeaveService + Members Time-off);
purchase by G27 (requests + approvals); repair needs G14 (no equipment module);
access needs G06/G12-adjacent role design; overtime needs G11/G32 working-time
policy (OQ open). A unified center UI waits for at least the repair/access
flows — no hollow aggregator built. All aspects stay NOT_STARTED.

## G35 Workload Balance 341–350 — NOT_STARTED
Depends G11/G12. Rule-based imbalance flags + reassignment proposal (human
decides within org policy).

## G36 Delivery & POD 351–360 — VERIFIED (this session)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
Shipment aggregate (Draft→Ready→HandedOver→Delivered, Failed/Returned with
reasons, one-live-per-case, completed-only, address snapshot, manual tracking
refs), M18 dispatch schema, ShipmentService + 9 endpoints (shipping.read/
dispatch/confirm), Shipments page + CaseDetail section + nav (fa/en/ar/de,
644 keys), ShipmentTests 6/6, delivery.spec 3/3 ×2 viewports, cross-org blind.
Carrier aspect BLOCKED (X-CARRIER). O-ops: upgrade/backup procedure pending.

## G37 Service Desk 361–370 — VERIFIED (case-linked tickets; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
SupportTicket aggregate on cases of any status (M24 cases schema):
Request/Complaint/Correction/DeliveryFollowUp with Normal/Rush priority,
owner (active-member check, unassign allowed), optional manual DueDate with
rule-flag overdue, optional same-case+org shipment link on follow-ups only.
Lifecycle Open→InProgress (owner required, first-response stamped)
↔WaitingOnClinic (reason) →Resolved (resolution note required) →Closed;
 Open/InProgress/Waiting→Cancelled (reason); assign on non-terminal only;
RowVersion conflicts ask for refresh+retry; no deletes. History via
case.ticket-* events + ticket.* audit. `support.manage` writes/reads,
`support.assign` assignment (both pre-existed in the catalog); blind
cross-org 404s. Endpoints: case-scoped list/create, org desk search
(status/category/priority/owner/me/unassigned/overdue), ticket transitions.
CaseDetail tickets section (create + roster assignment + transitions with
measured response/resolution durations) + Desk page (filters + drill-down) +
nav, fa/en/ar/de; SupportDeskTests 3/3; desk.spec 2/2 ×2; cases/crm specs
re-scoped (G39 overview duplicates clinic names — test fixes).
No reopen (source is silent); no SLA promises (E-510-08).

## G38 Clinic Intelligence 371–380 — VERIFIED (relationship view; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
ClinicRelationshipService.IntelligenceAsync over persisted rows: case counts by
status + overdue-open, deliveries (delivered/on-time-by-due-date/failed/returned/
out-for-delivery), feedback count/average/unhappy, live balances per currency,
recent cases/feedback, rule-fired warnings with drill-down targets. Core needs
crm.read + cases.read; deliveries need shipping.read and financial needs
finance.read (absent sections stay null, never invented). No scores,
probabilities, or sentiment. GET clinics/{id}/intelligence + ClinicDetail
intelligence section (fa/en/ar/de); M05CrmCatalogTests intelligence fact;
intelligence.spec 2/2 ×2; crm.spec unbroken. B aspect: no schema change required.

## G39 Clinic Onboarding 381–390 — VERIFIED (guided journey; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
ClinicOnboardingService derives 5 required steps from persisted records (no new
tables, no migration): info (contact name + email/phone), users (≥1 active
dentist — invitations are org-level with no clinic link), order-method
(PreferredChannel, free-form by design), files (≥1 non-deleted asset on the
clinic's cases; needs assets.read, otherwise gated-never-assumed), settings
(Preferences saved via audited UpdateClinic). Core needs crm.read + cases.read;
blind cross-org 404s; follow-up stays human (E-510-07). `GET
clinics/{id}/onboarding` + `GET orgs/{orgId}/onboarding` (crm.read);
ClinicDetail onboarding section (steps + missing hints + inline edit form with
refresh signals) + Clinics overview strip (gaps + noGaps empty state),
fa/en/ar/de; OnboardingTests 3/3; onboarding.spec 2/2 ×2; crm.spec re-scoped
(roster section — overview links duplicate names, test fix, product correct).
Real defects fixed en route: overview/checklist staleness after
create/dentist-add (refresh signal + remount key).

## G40 Feedback 391–400 — VERIFIED (this session)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:IN_PROGRESS.
CaseFeedback append-only (score 1-5 + comment, optional own-case shipment
link validated), M21 cases schema, FeedbackService + case endpoints
(cases.update submit / cases.read list), CaseDetail section, unhappy-customers
(≤2) exception detector with deep links, FeedbackTests 1/1, exceptions.spec
feedback test ×2, cross-org blind. Recovery stays human (no auto-tasks).

## G41 Role Workspaces 401–410 — VERIFIED 9/10 (O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. Home exists with per-member shortcut
layouts + role defaults: `MemberHomeLayout` (one row per membership, catalog
ids as validated strings, missing row = role defaults, emptied row stays
empty) with M25 (`identity.MemberHomeLayouts`, PK membership, org index);
`HomeLayoutService` (self-service or users.manage, blind 404 foreign/unknown,
unknown-id and over-cap rejected, active-members only, update audited) served
by `GET/PUT /memberships/{id}/home` (authenticated, no route perm — service
is the authority); Home "My shortcuts" section (Administrator vs Member
first-run defaults, quick-link pills, customize checkboxes + explicit save,
3 keys ×4). Data authZ untouched by construction (display preferences only).
Evidence: HomeLayoutTests 2/2 (round-trip/defaults/validation/access),
workspace.spec shortcuts test (defaults → customize → save → reload persists,
API 422 unknown + 404 foreign), full E2E 234/234 + 8 skips, backend
30+4+199=233/233. O stays NOT_STARTED: no ops/release artifact (honest
per-aspect rule).

## G42 Configurable Forms 411–420 — DEFERRED_WITH_REASON
Custom fields/forms/stages/transition rules with versioning + old-data
readability is a large, decision-heavy build. Deferred with reason; core flows
stay code-defined and tested.

## G43 Integration Hub 421–430 — BLOCKED
No provider accounts (accounting/email/carrier). Seams exist (IUserTokenSender,
manual tracking by design). Every integration: status/config/errors/retry/
secret hygiene when a real account arrives.

## G44 Import Center 431–440 — VERIFIED (catalog CSV import; O pending)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
Requirement mapping vs P2728 (reassessed 2026-10-21): parsing/validation,
column mapping, preview-without-persistence (job row only; catalog proven
untouched), explicit execute, per-row outcomes with exact partial reporting
(row-level guarantees — atomic whole-file import is infeasible across up to
1000 independent creates, recorded), code-based duplicate detection + live
revalidation + idempotent re-execute/safe re-upload, tenant/permission
boundaries, M23 persisted jobs (bytes never stored), audited upload/execute.
Scope honesty: CSV only — .xlsx rejected with Save-As guidance (no Excel
package onboard; no expansion without need); catalog items only, so the
source's no-uncontrolled-duplication rule for orders/payments holds vacuously
(no bulk financial path exists at all).
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED.
ImportService catalog-item CSV flow: strict parser (RFC-4180 subset, no new
package; .xlsx/binary rejected with Save-As-CSV guidance; 2 MiB / 1000 rows /
32 cols / 2000 chars per cell), column mapping with required/unique/range
checks, preview WITHOUT persisting (checks mirror CatalogService.CheckItem;
service stays authoritative at execute), persisted ImportJob (M23, bytes never
stored — hash/name/size only), explicit execute with live revalidation
(existing codes skipped incl. races, per-row created/skipped/failed outcomes),
idempotent re-execute (returns recorded summary), safe re-upload. Upload/
execute need catalog.manage, reads catalog.read; blind cross-org 404s; upload +
execute audited. Import page (upload → mapping → preview → confirm → results +
CSV summary export with formula-injection guard, job list with reopen,
fa/en/ar/de) + nav; ImportTests 3/3; import.spec 2/2 ×2; crm.spec unbroken.
Real defect fixed en route: minimal APIs do not bind scalar form fields
alongside IFormFile — mapping is read explicitly from the multipart form.
Scope honesty: catalog items only (other entities stay NOT_STARTED); CSV only,
Excel via Save-As; synchronous bounded execute (no background import infra
exists); template download included.

## G45 Record History 441–450 — VERIFIED 9/10 (O:NOT_STARTED)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:IN_PROGRESS I:VERIFIED S:VERIFIED
L:VERIFIED T:VERIFIED O:NOT_STARTED. Audit + case events exist; case revisions
render who/when/what/why with expandable field diffs; audit page exports the
current filter page as CSV (bounded 50 rows, formula guard). This turn closed
the server-side full-history gap: `AuditExportService` pages the same
IAuditReader port (no new tables) up to a hard 2000-row cap with explicit
`X-Export-Total/Rows/Truncated` headers, CSV carries the stable 10-column
header with the shared formula-injection guard; `GET orgs/{orgId}/audit/export`
gated `perm:audit.export` (previously defined but unused — default admin role
holds only audit.read; owners bypass) with path-org re-check; AuditPage
"Download full history" button (bearer fetch + blob, `exportFullHistory` ×4).
Two real fixes en route: IAuditReader registration moved from Api/Program.cs
into Infrastructure DI (the test host builds from there — reader was
unresolvable); EfAuditReader now scopes explicitly (IgnoreQueryFilters +
Where, like every sibling store) instead of relying on ambient scope.
Evidence: AuditExportServiceTests 4/4 (cap/truncation/guard/shape/gate),
AuditExportIntegrationTests 2/2 (real relayed history, gate, org scoping),
workspace.spec audit-export assertions (full download + header + blind
cross-org 403), full E2E 232/232 + 8 skips. This turn (no flip): unified
cross-entity timeline view on the audit page — same filtered page rendered
through the shared Timeline component (table/timeline toggle persisted in
`?view=`, surviving filter commits + reload; `timelineView`/`tableView` ×4;
ux-hardening audit assertions) — presentation-only, backend 242/242 stands.
O stays NOT_STARTED: no ops/release artifact for history (honest per-aspect
rule). F flipped VERIFIED this turn: version comparison across revisions —
from/to selects chained over step diffs into a net-change view
(`compareVersions`/`compareFrom`/`compareTo`/`compareRangeHint` ×4, degenerate
ranges explain instead of comparing); presentation-only, backend 244/244
stands. Evidence: cases.spec compare test ×2, full E2E 252/252 + 8 skips.

## G46 Setup/Demo 451–460 — IN_PROGRESS
R:VERIFIED D:IN_PROGRESS B:NOT_STARTED A:VERIFIED F:IN_PROGRESS I:NOT_STARTED
S:VERIFIED L:VERIFIED T:IN_PROGRESS O:NOT_STARTED. Bootstrap exists; this turn:
guided setup checklist replaces the all-or-nothing strip (4 ordered steps —
clinic, catalog, team, first case — each done/todo derived from persisted
totals incl. a new total-only cases query; section hides only when all done;
`setupCasesBody`/`setupDone` ×4; dashboard.spec asserts 0→2 Done progression).
One regression caught en route: the new cases-total query initially joined the
blocking load set, breaking the ops-independence premise pinned by
ux-hardening — moved to the independent ops set with an explicit readiness
gate (checklist waits instead of guessing). Still missing: isolated synthetic
sandbox (reset-safe, labeled) — tracked, not claimed.

## G47 Editions 461–470 — DEFERRED_WITH_REASON
Commercial packaging needs a business decision + billing infrastructure that
does not exist. No fake gates. Architecture stays single-tenant-honest.

## G48 Reliability 471–480 — VERIFIED 10/10
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:VERIFIED
S:VERIFIED L:VERIFIED T:VERIFIED O:VERIFIED. Ops center delivered
(IOpsStore port + OpsService + EF DatabaseFacade migration state, per-org
outbox/job depths, live storage bytes vs cap, real version/deployment flags,
`GET orgs/{orgId}/ops/health` gated audit.read, Ops page + nav + fa/en/ar/de,
OpsTests 2/2, ops.spec 2/2 ×2). O flipped VERIFIED this turn: backup/restore
procedure (`docs/operations/backup-restore.md` + `Backup-Database.ps1` /
`Restore-Verify.ps1`) with a live isolated drill 2026-10-22 (Test DB read-only
source, 23/23 migrations, CHECKDB clean, copy dropped — see 509 evidence).
Honest boundary kept: no scheduled backups, no log-chain restores, no
production-overwrite path (script refuses existing names).

## G49 Accessibility 481–490 — IN_PROGRESS (display prefs done; I/O remain)
R:VERIFIED D:VERIFIED B:VERIFIED A:VERIFIED F:VERIFIED I:NOT_STARTED
S:VERIFIED L:VERIFIED T:VERIFIED O:NOT_STARTED. RTL/keyboard/focus/motion/
contrast foundations green. L flipped VERIFIED this mission: per-device
display prefs — font scale (standard/large/xl via `data-font` on `<html>`,
rem layout follows) + display timezone (system + 5 IANA zones, threaded
through all date formatters) in the sidebar footer (desktop aside + mobile
More drawer), persisted in `dl.font`/`dl.tz`, invalid values fall back safely;
5 keys ×4 (`timeZone` label reused — identical semantics), display.spec ×2
(persistence, fallback, real timestamp movement). Date-rendering components
subscribe to the prefs context (else React bails out and dates go stale —
proven by a failing run); the rule is documented in format.ts. One real
regression caught en route: the `Europe/Berlin` option text contained `EUR`,
breaking a currency test's substring matcher — zone labels are now short
city names (values stay IANA). Honest boundary: notification prefs NOT
implemented — no notification system exists and a toggle would be fake. I
stays NOT_STARTED (no cross-layer integration), O stays NOT_STARTED.

## G50 Release Center 491–500 — IN_PROGRESS
R:VERIFIED D:VERIFIED B:VERIFIED A:IN_PROGRESS F:VERIFIED I:VERIFIED
S:VERIFIED L:VERIFIED T:IN_PROGRESS O:IN_PROGRESS. Release docs exist; in-app
release page added (installed version from /api/v1/info, applied migrations
as the live change record with pending/compat display, manual-update status
with backup-first rule, safe-rollback precautions, troubleshooting endpoints;
migration detail degrades via ErrorBox without audit.read), nav + fa/en/ar/de;
release.spec 2/2 ×2. Still missing: dedicated release API/changelog pipeline,
in-app platform guides. T flipped VERIFIED this turn: release verification is
now proven end-to-end (manifest → Verify-Installation.ps1 self-check 529/529
→ tamper drill detecting exactly the planted missing/changed/extra; manifest
also travels in stage/app/ and is itself covered). A stays IN_PROGRESS
(dedicated release API), O stays IN_PROGRESS (guides + clean-VM).

## Cross-cutting 501–510
501 deployment audit: VERIFIED (DEPLOYMENT_AND_INSTALLATION.md).
502 PWA manifest: VERIFIED (pwa.spec 8/8). 503 safe service worker: VERIFIED.
504 outage honesty: VERIFIED (online-only + resend/ops honesty E2E).
505 Android/iOS devices: BLOCKED (no hardware; emulation only, recorded).
506 packaging choice: VERIFIED (documented, no gratuitous wrapper).
507 Windows build: VERIFIED (Publish.ps1 exit 0).
508 install/upgrade/remove: IMPLEMENTED_NOT_VERIFIED (service path needs admin;
no upgrade procedure yet).
509 backup/restore: NOT_STARTED (procedure + drill + RPO/RTO record).
510 release package: VERIFIED (Publish.ps1 exit 0 end-to-end 2026-10-21/22:
dotnet publish win-x64 + vite build + stage + new version-manifest.json with
git HEAD + SHA256/bytes for all 529 staged files; stage/ stays git-ignored).

## Counts (authoritative: docs/execution/PHASE_INVENTORY_510.md — exactly one status per phase, 510 total, no double-count; forensics in WORD_FORENSICS.md)
- VERIFIED: 305 (this mission: 231 → 305 via G30 ×9, G45 A+I+F, G41 D/F/I, G31 ×6, G13-B, G19 ×9, 510, G12-S1 ×9, 509, G48-O, G50-T, G18 ×9, G09-S1 ×9 (+S2/S3 scope, no new flips), G49-L, G07-F, G31-R, G14-S1 ×9; plus 7 independent 501,502,503,504,506,507,509,510). Group-detail: G01/G08/G48 10/10; G05/G07/G09/G10/G14/G15/G18/G19/G22/G23/G24/G26/G27/G29/G30/G31/G36/G37/G38/G39/G40/G41/G44/G45 9/10 each (O aspect IN_PROGRESS or NOT_STARTED, not VERIFIED).
- NOT_STARTED: 108. IN_PROGRESS: 30. BLOCKED: 36. DEFERRED_WITH_REASON: 30. IMPLEMENTED_NOT_VERIFIED: 1 (508 only).
- TOTAL: 510. Prior session notes claiming "90 VERIFIED phases (9 groups × 10)" and "G01=001–009 / G50=490–510" were wrong and are superseded by the inventory (G01=001–010 … G50=491–500, X=501–510; O aspects mostly IN_PROGRESS).
- Ledger gaps: G03-B and G32 aspects assumed (see WORD_FORENSICS.md §5) until PHASE_STATUS gains explicit aspect lines.

## Continuation checkpoint 2026-10-22 ~20:00 (180-min mission: detector + G07-F + G31-R + G14-S1), extended G12-S2
- Branch `master`, HEAD `64e08c9`, tree dirty (this mission: 36 modified + 21 new, incl. G14-S1 still uncommitted). No commit/push/remote/branch changes. API live (:5199, Test DB), Vite :5173 live, Test DB at M32 (27 migrations), Dev untouched.
- Done + verified: open-revision-requests detector (ExceptionTests 5/5, exceptions.spec 12/12), G07-F intake wizard (cases.spec 16/16; stray-submit defect found + fixed), G31-R away-today strip (leave.spec 6/6), G14-S1 equipment registry + maintenance (EquipmentTests 2/2, equipment.spec ×2; serial-collision locator + unwrapped-status defects found + fixed). Gates: backend 30+4+219=253/253, tsc clean, i18n 997×4 PASS, vite build clean, full E2E 270/270 + 8 skips.
- Counts: VERIFIED 305 / NOT_STARTED 108 / IN_PROGRESS 30 / BLOCKED 36 / DEFERRED 30 / IMPLEMENTED_NOT_VERIFIED 1 (508) = 510, programmatically reconciled (510 rows, 510 unique IDs).
- G12-S2 (no row flips — aspects already VERIFIED): RequiredSkillId + guards (M33 Test only), TaskSkillGuardTests 2/2, production.spec skill ×2, backend 255/255, full E2E 272/272 + 8 skips, i18n 999×4. Tree dirty again (S2 uncommitted). No commit/push/remote/branch changes.
- Resume audit: equipment-authz has no approved interpretation (see G12 note for competing guesses + minimum owner question — not implemented); G13 engine / G50-A changelog / G03 at-risk list have no catalog requirements (would invent or duplicate G05/G18); G46 sandbox needs scope decision; remaining IN_PROGRESS is O-procedural, X-POLICY, X-DEVICE, or X-ADMIN. No fully-specified slice left without owner input. Re-verified S2 focused tests 2/2 + tsc clean; full gates stand (nothing changed since).
- 5-hour mission batch (P2 correctness/UX, E-510-15, no phase flips): dual-agent audit → route-guard consistency ×2, 5× U+FFFD mojibake, totalCount ×4, StatusText/priority localization ×5 sites, 10 keys ×4 (997→1007), import/forgot-password error honesty, empty-select hints ×6, locale-neutral password icon; triaged-not-changed: price basis, SKU, leave/support perms. Gates: backend 255/255 fresh build, tsc, i18n 1007×4 PASS, vite build clean, focused 16+88+72, final full E2E 272/272 + 8 skips EXIT 0. Research: dentolize task-management (+labs) pages → gap record §6 (rule-created tasks DEFERRED — would invent workflow). AI: zero infra in repo (verified by grep) — stays blocked on provider/credentials. 3D Studio audited: honest format registry, error boundary, reduced-motion OK — untouched.
- REQ-TSK-01 task dependencies (E-510-16, no phase flip — no 510 phase covers deps): TaskDependency link rows (M34 Test only, composite-PK duplicate backstop), same-case/cycle/self/duplicate/terminal guards, start/complete blockers naming the task, 3 endpoints, CaseDetail deps panel mirroring checklist, 2 keys ×4 (1009×4). TaskDependencyTests 2/2, production.spec deps journey ×2. Backend 257/257, tsc clean, final full E2E 276/276 + 8 skips EXIT 0. Preflight fix-location anchors (native `#case-*` links, Section `anchor` prop, zero new keys) + cases.spec anchor journey ×2. Tree dirty, uncommitted. No commit/push/remote/branch changes.
- Landing header recomposition (presentation-only, no phase flip): 8 flat links → 4 primary + More menu (Escape/outside/RTL-safe, lg breakpoint), dark LanguageSelect variant, mobile 600px-canvas overflow fixed (CSS-driven canvas size in HeroTooth + Studio, min-w-0 stage), preflight Section anchors reused. landing.spec +2 (no-clip regression, More menu), 2 existing tests updated to new IA. tsc/i18n/landing+shell (62/62) green. Screenshots verified en/fa desktop/mobile.
- Case-list overdue pills (E-510-17, no phase flip): rows render err-tone Overdue from the G05 detector feed; E2E negative journey + manual backdate proof; cases.spec 20/20.
- Landing 3D Studio showcase (presentation-only, no phase flip): dead `#studio` anchors (tour tabs + cards pointed at a duplicate-id hack) now land on a real section embedding ModelViewport + sample-crown.stl (presets/wireframe/stats, fallbacks, lazy, sample-labeled); 2 keys ×4 (1006×4); landing.spec 36/36.
- Dashboard blocked-work section (no phase flip — G05 aspects already VERIFIED): removed the false "Future domains / no backend yet" strip; live Blocked-work rows (reason/owner/case links, queue drill-down) from the existing tasks endpoint; 7 dead keys ×4 removed (1009→1004); dashboard.spec 10/10 + blocked journey ×2; final full E2E 286/286 + 8 skips EXIT 0.
- Next executable tasks (dependency order): G46 sandbox slice (needs scope decision — data-safety risk without one), G50-A release API/changelog (vague criteria), G13 instructions engine (thin criteria), G12 guards after G14, G33 training records (no catalog requirement — semantics would be invented), G35 imbalance flags (needs G11 capacity policy). BLOCKED only on genuine change (X-AI/X-MSG/X-CARRIER/X-DEVICE/X-ADMIN/X-POLICY/X-GIT all still OPEN). G28-F (QR scan) stays device-blocked; G34 parked on missing repair/access/overtime flows; pillar-5 margin not computable (no cost snapshots/labor time).
- Safety: Test DB only; additive backward-compatible changes; fresh-scope-per-step discipline in integration tests (long-lived DbContext causes stale reads — see S2 evidence); minimal APIs never bind scalar multipart fields (query-string scalars only); Playwright matching is substring-based (short option labels); addInitScript re-runs on every reload.
- Continuation checkpoint 2026-10-24 ~17:30 (3D asset + PLY + landing-modern + full gate):
  branch master, HEAD 3854028, tree dirty (own 3D/PLY/docs work + prior dirt + other-worker
  artifacts, all preserved). Backend 224 integration (incl. new PLY sniff test) + 30 unit +
  4 arch = 258/258. tsc 0, vite build ok, i18n 1011x4 PASS, roadmap VALID, inventory
  reconciled 510/510 (305/108/30/36/30/1, no phase flips). Full E2E 280+8skip+8 flakes
  (16.3m, zero pageerrors; all 8 flakes = trace-teardown ENOENT, each solo-green).
  Landing modernization (demo board + FAQ) verified post-change 19/19 desktop + mobile/RTL
  screenshots inspected. RELEASE_READINESS refreshed to verified numbers (backup row now
  points at recorded 2026-10-22 drill, not re-run; Dev DB untouched/unknown; no remote/CI).
  Next: P2 RTL logical-props in Studio.tsx, then UX stages C-G per slice with gates.
- 2026-10-24 sample-dentition pass (this session): BodyParts3D asset kept as
  the single sample source (no procedural competitor; orphan draft removed);
  lower-FDI mirror + lateral-preset swap fixed with numeric proof; jaw-isolate
  camera refit; credit linkup in journey panel; asset-manifest.md written;
  E-3D-03/E-3D-04 recorded (incl. parallel-sessions worktree incident). No
  backend/API/contract/migration changes; no 510 rows touched (counts as
  previously recorded). Studio separation re-verified by import graph (zero
  landing imports). No commit/push/remote/branch changes.
