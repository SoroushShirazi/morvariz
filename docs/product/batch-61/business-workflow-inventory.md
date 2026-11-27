# Business Workflow Inventory (Verified Against Source + Tests)

Classification: VERIFIED (entry/actors/rules/transitions checked against code + 366-test suite incl. 24-test Batch 61 re-run)

## W1 Authentication & session
Entry: `POST /auth/login|otp/*` (AuthEndpoints). Actors: anonymous → member. Preconditions: confirmed email / verified OTP. Steps: credentials → tokens or membership list → org selection → gate routing. Rules: generic failures (no oracle), lockout 5/10, TokenVersion session binding, single-use refresh + reuse→family-revoke. Persistence: users, refresh-token rows, audit. Failures: 401/429/validation; resume via `?next=`. Completion: in-memory access token + HttpOnly cookie. UI: Login/Register/Password/ConfirmEmail/AcceptInvite + gate (verified UX audit). Tests: M04/M36 suites + security-auth (24-test re-run green).

## W2 Organization onboarding & configuration
Entry: `POST /orgs` (memberless). Steps: create → owner becomes admin → configure (time zone, branches) → audit. Rules: legal-name required, UQ name, only memberless token. Completion: org ready for invites. Tests: M04/org suites.

## W3 Membership & permissions
Entry: invite/accept; `PATCH suspend|remove|reactivate`; roles CRUD + grants. Actors: `users.manage`/`roles.manage`. Rules: hash-token invites + TTL, roster/ceiling checks for clinic scope, non-escalation, no self-suspend, removed never reactivates, TokenVersion++ on change. Failure: 409 conflicts, blind 404s. Tests: M04 + Ent isolation tests.

## W4 Clinic/dentist management (+ portal scope)
Entry: `POST /clinics`, dentist roster, portal association. Rules: clinic-bound invites require roster match; dentist portal ceiling; portal calls force server-side clinic. Tests: Portal/DentistPortal suites.

## W5/W6 Case intake, management & lifecycle
Entry: `POST /orgs/{id}/cases` (portal or staff). States: Draft→Submitted→Accepted→Rejected/Cancelled→Completed (enum `CaseStatus`, Case.cs:11). Transitions: submit (draft only), accept/reject (Submitted only, `orders.approve`), revise (Accepted/Submitted + reason), complete (Accepted only), cancel (non-terminal only), line-cancel. Rules: workflow-version snapshots at accept; post-accept edits via immutable revisions; duplicate-suspicion warnings (non-blocking). Completion: terminal state + audit trail. Tests: M06 + flow tests.

## W7/W8 Production orders & technician workflow
Entry: `POST /cases/{id}/tasks`. States: Open→InProgress→Blocked→Completed/Cancelled (`ProductionTaskStatus`, Production.cs:9). Rules: Accepted-case only; assignee required to start; subtasks one level; dependencies; bulk ops per-record perms with partial-failure-as-data; saved views per member. Assignment: direct or self (`assignedTo=me`). Tests: Production/Task suites incl. concurrent-start conflict.

## W9 QC, rework, inspections
Entry: `POST /cases/{id}/inspections`. Verdicts: Pass/Fail only (`InspectionVerdict`). Rules: Accepted-only; fail requires reason; append-only (never update); rework iff Fail + idempotent per `SourceInspectionId`; quality summary read-only. Tests: QC paths + rework idempotency + StabilizationRegression guard tests.

## W10 Design approval & revision
Entry: approve/pin + revision requests/resolve/reject. Rules: binds exact `AssetId+Version`; approval never changes case state; pin at most one per case; revision threads terminal (Resolved/Rejected, no reopen). Tests: DesignApproval/Revision suites.

## W11 Procurement & inventory
Entry: suppliers → requests (Draft→Submitted→Approved/Rejected→Cancelled) → orders (Draft→Sent→PartiallyReceived→Received→Closed/Cancelled) → match-receipt. Inventory: items/locations, receipts/opening/adjust/transfer, reservations Active→Consumed/Released, direct/waste consume. Rules: stock never goes negative via service checks; match-receipt never posts stock (receipt must pre-exist as movement); per-org SKUs/names unique; serializable match path. Tests: Procurement/Inventory suites.

## W12 Portal order submission & tracking
Entry: `/portal/order` wizard → `POST /portal/orders` → submit. Actors: clinic-scoped members only. Rules: server-side clinic; draft autosave (frontend save-on-navigate, Batch UX); review step; submit transitions case to Submitted. Tests: Portal/DentistPortal suites.

## W13 Files & assets
Entry: staff upload (`/orgs/{id}/files`) / portal upload (own case). Rules: allowlist + 200MB streaming cap + SHA-256 + magic sniff before atomic commit; spoof/traversal/cross-org rejected; versions chain via `supersedesAssetId`; delete = soft. Measurement: points only, no server mesh. Tests: M07/Asset suites + sniff/traversal/cross-org tests.

## W14 Support desk
Entry: ticket create/assign/start/wait/resume/resolve/close/cancel. States: Open→InProgress↔WaitingOnClinic→Resolved→Closed/Cancelled (`SupportTicketStatus`). Rules: any-case-status (incl. delivered/closed cases); category required; delivery-followup may link same-case shipment. Tests: SupportDesk suites.

## W15 AI advisory
Entry: `GET /orgs/{id}/ai/*` (read-only) + `POST /.../automation-advice`. Rules: `ai.read`/`ai.execute` + feature perms; permission-aware minimized context; validated grounded output; advisory-only (`CanActivate=false`), no mutations. Tests: AiCopilot 6/6.

## W16 Background jobs & Outbox
Entry: internal (enqueue via services). Rules: UQ idempotency keys, single-claim execution, exp backoff, dead-letter terminal, relay unknown→dead-letter, audit `AuditRecorded` same-UoW. Verified by Outbox/Job suites + relay-drain tests.

## W17 Financial/billing (lab A/R only)
Entry: invoices/quotes/payments/credits/refunds/statements/forecast/PDF. Rules: per-case invoicing, idempotency-keyed payments, no double-charge (race-tested), formula-injection CSV guard. NOT SaaS billing (no plans/trials/subs — correctly absent). Tests: Finance suites.
