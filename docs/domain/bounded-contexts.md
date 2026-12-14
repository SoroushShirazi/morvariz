# Bounded Contexts — Morvariz

**Authority:** this file owns *who owns what*. Every concept has exactly one owning context;
others hold only opaque IDs. Cross-context table access is forbidden (see INV-002).
Term meanings: `glossary.md`. Lifecycles: `state-machines.md`. Rules: `invariants.md`.
Events: `domain-events.md`. All cross-context links below are **[P]** proposals until M02 ADRs lock them;
ownership assignments are **[C]** (derived from Master Prompt §2.3).

**Reading a context block:** Responsibility → Owns (aggregates/data) → References (ID-only, read via
owner API/query) → Publishes / Subscribes → Depends on → Key permissions → Failure modes.

## 0. Ownership matrix (normative summary)

| Concept | Owner | May reference (ID-only) |
|---|---|---|
| User, Role, Permission, Membership, Invitation | 1 Identity & Access | all (authZ checks only) |
| Organization, Branch, Dept. membership scope | 2 Tenant & Organization | all (scope resolution) |
| Clinic, Dentist, commercial relationship | 3 CRM & Clinics | 4, 10, 13, 15 |
| Case, Order, OrderLine, ToothSelection, PatientRef | 4 Case Intake & Orders | 3, 5, 6, 7, 9, 10, 12, 13, 14, 17 |
| Product/Service catalog, PriceList, options | 5 Catalog & Pricing | 4 (snapshot copies), 10, 13 |
| Asset metadata/versions, scan status | 6 Digital Assets | 4, 9, 10 |
| Workflow def/version/instance, stages, batches | 7 Workflow & Production | 4, 8, 10, 11, 12 |
| Task, TimeEntry, Meeting, ActionItem | 8 Tasks & Meetings | 4, 7 |
| Approval, Conversation (visibility-partitioned) | 9 Design Collaboration | 4, 6 |
| Checklist version, Inspection, NCR, CAPA, Rework/Remake link | 10 Quality & CAPA | 4, 5, 7, 11 |
| Stock ledger, reservations, lots, PO/receipt, Supplier | 11 Inventory & Procurement | 4, 7, 10, 13 |
| Equipment, maintenance WO, downtime | 12 Equipment & Maintenance | 7, 8 |
| Quote, Invoice, CreditNote, Payment, Allocation | 13 Finance Operations | 3, 4, 5 |
| Shipment, Package, POD, carrier events | 14 Shipping & Delivery | 4, 13 |
| Notification, template, delivery attempt, comm. log | 15 Notifications | all (as consumer) |
| Automation rule/version, execution history | 16 Automation | all (event-driven; least privilege) |
| AI execution, proposal, redaction log | 17 AI Assistance | 4 (scoped retrieval) |
| Report definition, KPI, export job | 18 Reporting & Analytics | all (read-only, permission-aware) |
| Plan, Subscription, entitlement, usage meter | 19 SaaS Subscriptions | 2, 13 (provider boundary) |
| API client, webhook endpoint/delivery, ext-ID map, import/export job | 20 Integrations | all (via contracts only) |
| Audit event | 21 Audit & Compliance | all (append from everywhere) |
| Platform settings, retention policy, ops runbooks data | 22 Platform Administration | 2, 19, 21 |

## 1. Identity & Access
- **Responsibility:** authentication boundary, memberships, roles/permissions, invitations, ownership invariant (last active owner), suspension effect. **CONFIRMED [C]:** ASP.NET Core Identity (owner decision M00).
- **Owns:** User, Membership, Role, PermissionGrant, Invitation, login/security audit source rows (stored via 21).
- **References:** Organization/branch IDs (opaque, from 2) for scoping.
- **Publishes:** `membership.suspended`, `membership.removed`, `role.changed`.
- **Subscribes:** `ownership.transferred` (from 2; re-scopes/suspends affected memberships).
- **Depends on:** 2 (org/branch existence + suspension state), 21 (audit sink).
- **Key permissions:** `users.manage`, `roles.manage`, `users.invite`.
- **Failure modes:** last-owner deletion attempt → rejected concurrency-safe; suspended member's token → forced re-scope; privilege escalation via role edit → requires `roles.manage` + audit.

## 2. Tenant & Organization
- **Responsibility:** org/branch/department lifecycle, settings, suspension policy, ownership transfer. **CONFIRMED [C]:** single-DB + `tenantId` isolation (owner decision M00).
- **Owns:** Organization, Branch, DepartmentRef (master list; production details live in 7), OrgSettings, OwnershipRecord.
- **References:** User IDs (opaque, from 1).
- **Publishes:** `organization.suspended`, `organization.reactivated`, `branch.created`, `ownership.transferred`.
- **Depends on:** 1 (owner identity), 21.
- **Key permissions:** `organization.manage`, `branches.manage`, `ownership.transfer`.
- **Failure modes:** suspended org write → blocked per policy (reads of own data allowed); concurrent ownership transfers → one winner via concurrency token.

## 3. CRM & Clinics
- **Responsibility:** clinic/dentist master data, contracts, pricing preferences, consent/preferences, support tickets, complaint linkage.
- **Owns:** Clinic, Dentist, ClinicContract, ContactLog, SupportTicket, Complaint.
- **References:** Case/Order/Invoice/Shipment IDs for linkage (never their internals).
- **Publishes:** `clinic.created`, `clinic.suspended`, `contract.updated`, `ticket.resolved`.
- **Depends on:** 1, 2, 21.
- **Key permissions:** `crm.read/write`, `crm.export` (separate), `support.manage`.
- **Failure modes:** deleting a clinic with open orders → blocked (referenced); dentist moved between clinics → historical orders keep snapshot clinic.

## 4. Case Intake & Orders
- **Responsibility:** case file + revisions, order + lines with snapshots, FDI selections, intake completeness loop, assignments, search/pagination. **Case ≠ Order** unless a later ADR justifies merging (default: separate) [C].
- **Owns:** Case, CaseRevision, Order, OrderLine, ToothSelection (+snapshot copies), IntakeChecklist result, Assignment.
- **References:** Clinic/Dentist IDs (3), catalog IDs + snapshot copies (5), asset IDs (6), workflow instance ID (7), approval IDs (9).
- **Publishes:** `case.submitted/accepted/rejected`, `order.confirmed`, `orderline.changed-via-revision`, `intake.information-requested`.
- **Depends on:** 3, 5, 6, 7, 9, 21.
- **Key permissions:** `cases.read/create/update/assign`, `orders.approve`, `cases.export`.
- **Failure modes:** incomplete order accepted at wrong stage → rejected by guard; catalog change retro-altering history → prevented by snapshots (INV-005/006); concurrent accept → single winner (INV-011).

## 5. Catalog & Pricing
- **Responsibility:** prosthesis/service types, option schemas (+version), default workflow/QC pointers, standard durations, price lists with effective dates, clinic overrides, discount/approval thresholds, currency/tax/rounding policy config.
- **Owns:** ProductType, ServiceType, OptionSchema(+version), PriceList(+version/lines), ClinicPriceOverride, DiscountRule.
- **References:** nothing (leaf master data; points to 7/10 by ID for defaults).
- **Publishes:** `catalog.retired`, `pricelist.activated`, `option-schema.published`.
- **Depends on:** 21 (price-change audit).
- **Key permissions:** `catalog.manage`, `pricing.manage`, `pricing.approve` (threshold overrides).
- **Failure modes:** overlapping effective windows → rejected; deleting a referenced product → retired (logical) instead; historical order price drift → impossible by snapshot design.

## 6. Digital Assets
- **Responsibility:** asset metadata, versions, scan states, authorized short-lived download, hash dedup, retention/deletion with reference checks. Bytes in storage abstraction; metadata in SQL [C].
- **Owns:** Asset, AssetVersion, ScanResult, DownloadGrant, RetentionRecord.
- **References:** Case ID (4), uploader membership (1), message/approval refs (9, by ID).
- **Publishes:** `asset.uploaded`, `asset.scan-passed/scan-failed`, `asset.version-added`, `asset.deleted`.
- **Depends on:** storage abstraction (M02 ADR), 4, 21.
- **Key permissions:** `assets.upload/download/share/delete` (separate), `assets.retention-manage`.
- **Failure modes:** download before scan-pass → denied (INV-008); path traversal via filename → neutralized (filename never a path); version overwrite → new version row, never in-place.

## 7. Workflow & Production
- **Responsibility:** definitions → immutable versions → instances; stage transitions with server guards; SLA/business calendar; capacity, skills, queues, batches, estimation.
- **Owns:** WorkflowDefinition, WorkflowVersion (immutable), WorkflowInstance, StageHistory, ProductionBatch, Skill, CapacityPlan, ShiftCalendar.
- **References:** Case ID (4), technician memberships (1), equipment IDs (12), material availability view (11).
- **Publishes:** `workflow.published`, `instance.stage-entered/exited`, `instance.blocked/completed`, `sla.breached`.
- **Depends on:** 4, 1, 12, 11, 21.
- **Key permissions:** `workflow.manage/publish`, `production.assign` (reroute/unblock of non-QC blocks; QC unblocks use `quality.override`).
- **Failure modes:** published version silently edited → impossible (immutability + new version); duplicate event double-transition → idempotent (INV-012); DnD move without guard → rejected server-side.

## 8. Tasks & Meetings
- **Responsibility:** tasks (deps, checklists, attachments refs, comments), time entries, meetings (agenda/minutes/decisions/attendance), action items linked to tasks, reminders.
- **Owns:** Task, TaskDependency, ChecklistItem, Comment, TimeEntry, Meeting, AgendaItem, Minutes, ActionItem, Reminder.
- **References:** Case/Equipment/Meeting IDs (opaque).
- **Publishes:** `task.completed`, `task.reassigned`, `meeting.held`, `actionitem.overdue`.
- **Depends on:** 1, 4, 15 (reminders), 21.
- **Key permissions:** `tasks.create/assign/manage`, `meetings.organize`, `minutes.approve`.
- **Failure modes:** dependency cycle → rejected at write; assign to inactive/out-of-tenant user → rejected; private minutes exposed → separate permission check.

## 9. Design Collaboration & Approvals
- **Responsibility:** version-bound approvals (approve/reject/request-changes with actor/time/reason), rejection→rework-task creation, internal vs customer-visible conversation partition, dentist portal API surface behavior.
- **Owns:** Approval, ApprovalDecision, Conversation, Message (with visibility flag), Mention.
- **References:** exact AssetVersion/design revision (6/4) — approval without a bound version is invalid (INV-009).
- **Publishes:** `design.approved/rejected/changes-requested`, `message.posted`.
- **Depends on:** 4, 6, 15, 21.
- **Key permissions:** `design.review` (internal), `portal.approve` (dentist, own clinic only), `messages.internal` vs `messages.customer`.
- **Failure modes:** vague approval (no version) → rejected; dentist reading internal notes → denied by visibility partition; untrusted file/HTML in message → sanitized/scanned path.

## 10. Quality & CAPA
- **Responsibility:** versioned checklists, inspections with evidence, critical-fail block + permitted override, NCR severity/root-cause, containment/CAPA/verification, rework/remake linkage + cost/liability per policy.
- **Owns:** QCChecklist(+version), Inspection, InspectionResult, NCR, CAPAAction, ReworkRecord, RemakeLink.
- **References:** Case/unit IDs (4), lot IDs (11), equipment IDs (12), stage (7).
- **Publishes:** `inspection.passed/failed`, `ncr.opened/closed`, `rework.created`, `remake.created`, `qc.overridden`.
- **Depends on:** 4, 5, 7, 11, 21.
- **Key permissions:** `quality.inspect`, `quality.override` (separate, audited), `capa.manage`.
- **Failure modes:** critical fail advancing stage → blocked without override (INV-007); auto fault assignment → forbidden; defect-rate claims without sample-size guard → reporting must qualify.

## 11. Inventory & Procurement
- **Responsibility:** ledger-based stock (receipt/issue/reservation/transfer/adjust/return/scrap), warehouses/locations, UoM conversion, lots/expiry/serials, PO flow with approvals, partial receipts, discrepancy/returns, supplier invoice matching boundary.
- **Owns:** StockTransaction (ledger), Reservation, Warehouse/Location, UoMConversion, Lot, Supplier, SupplierContract, PurchaseRequest/Approval, PurchaseOrder, GoodsReceipt, Discrepancy.
- **References:** Case IDs (consume linkage), Finance boundary docs (13, by ID).
- **Publishes:** `stock.reserved/consumed/released/adjusted`, `po.issued`, `goods.received`, `stock.below-minimum`.
- **Depends on:** 4, 7, 13, 21.
- **Key permissions:** `inventory.read/adjust` (adjust audited, separate), `procurement.request/approve/order/receive`.
- **Failure modes:** negative stock against policy → rejected; concurrent consume race → one winner + ledger truth (INV-013); manual adjustment without reason → rejected.

## 12. Equipment & Maintenance
- **Responsibility:** registry, schedules, work orders, downtime with production impact, parts/service history, calibration tracking, reminders/costs. Telemetry only with real, permitted integration.
- **Owns:** Equipment, MaintenanceSchedule, MaintenanceWorkOrder, DowntimeRecord, PartUsage, CalibrationRecord.
- **References:** WorkCenter (2/7), technician (1), affected instances (7, by ID).
- **Publishes:** `equipment.down/up`, `maintenance.due/overdue`, `workorder.completed`.
- **Depends on:** 7, 8, 15, 21.
- **Key permissions:** `equipment.manage`, `maintenance.execute`, `downtime.record`.
- **Failure modes:** breakdown with queued instances → alternate routing proposed, never silent; fake telemetry → forbidden without integration.

## 13. Finance Operations
- **Responsibility:** quotes, invoices/lines, credit notes, payments/allocations/refunds, partial/overpayment policy, balance semantics, configurable currency/tax/rounding. Issued docs immutable [C]. NOT a full GL [C].
- **Owns:** Quote, Invoice, InvoiceLine, CreditNote, Payment, PaymentAllocation, Refund, CustomerBalance(view/derived).
- **References:** Clinic/CustomerAccount (3), Order snapshot data (4, copied), PriceList version (5, copied values).
- **Publishes:** `invoice.issued`, `payment.received/confirmed`, `payment.allocated`, `creditnote.issued`.
- **Depends on:** 3, 4, 5, 21; payment provider boundary (M02 ADR).
- **Key permissions:** `finance.quote`, `finance.invoice.issue`, `finance.payment.record`, `finance.credit.issue`, `finance.refund` (all separate).
- **Failure modes:** duplicate payment webhook → idempotent, single allocation (INV-014); editing issued invoice → rejected, credit-note path only; float math → banned, `decimal` only (INV-015).

## 14. Shipping & Delivery
- **Responsibility:** shipments/packages/items, dispatch, carrier tracking via adapter, POD, damage/claim/return. Signed, idempotent, replay-protected webhooks.
- **Owns:** Shipment, Package, PackageItem, DispatchRecord, DeliveryConfirmation, DamageClaim, ReturnRecord.
- **References:** Order/Case IDs (4), Invoice ID where relevant (13).
- **Publishes:** `shipment.dispatched/delivered`, `pod.recorded`, `damage.claimed`.
- **Depends on:** 4, 20 (carrier adapters/webhooks), 15, 21.
- **Key permissions:** `shipping.dispatch/confirm`, `shipping.claim-manage`.
- **Failure modes:** duplicate carrier webhook → idempotent; label with sensitive data → minimized; partial shipment where domain forbids → rejected.

## 15. Notifications & Communication
- **Responsibility:** multi-channel adapters, templates + localization, preferences/opt-out, retry/backoff, attempts + dead-letter, idempotency, rate limits, redaction.
- **Owns:** NotificationTemplate, Notification, DeliveryAttempt, Preference, OutboundLog.
- **References:** triggering entities by ID only (payloads minimized/redacted).
- **Publishes:** `notification.sent/delivered/failed` (distinct states [C]).
- **Depends on:** provider adapters (M02), 1, 21.
- **Key permissions:** `notifications.manage-templates`, `notifications.broadcast` (gated).
- **Failure modes:** provider outage → `failed`, never fake `delivered` (INV-020); duplicate trigger → single user-visible message (idempotency key).

## 16. Automation
- **Responsibility:** trigger/condition/action rules + versioning, dry-run, execution history, timeout/retry/cancel/dead-letter, loop/recursion protection, least-privilege run context, approval gates for sensitive/external effects, pause/disable + audit.
- **Owns:** AutomationRule(+version), RuleExecution, ApprovalGateDecision.
- **References:** everything via events; acts only with explicit permission context.
- **Publishes:** `automation.executed/failed/blocked-awaiting-approval`.
- **Depends on:** event bus/outbox (M02), 15, 21.
- **Key permissions:** `automation.manage/enable-disable`, `automation.approve-gate`.
- **Failure modes:** rule loop → circuit-breaker + auto-pause; secret in rule config → rejected (secure config only); finance/external action without gate → blocked.

## 17. AI Assistance
- **Responsibility:** governed assistant: provider abstraction, prompt/model version + cost/latency metadata, permission-scoped retrieval, tool registry with authZ, output validation, proposal-only writes, injection screening, PII minimization, quota/budget, fallback, safety tests. No clinical auto-advice [C].
- **Owns:** AIExecution, AIProposal, ToolDefinition, RedactionLog, BudgetCounter.
- **References:** permitted case/order data via scoped retrieval (never cross-tenant).
- **Publishes:** `ai.executed`, `ai.proposal-created/approved/rejected`.
- **Depends on:** provider abstraction (M02), 4 (scoped), 21.
- **Key permissions:** `ai.execute`, `ai.approve-actions` (separate).
- **Failure modes:** prompt injection in file/message → screened, least-privilege preserved (INV-025); provider outage → fallback/degraded, never fabricated facts; budget exceeded → blocked with clear error.

## 18. Reporting & Analytics
- **Responsibility:** KPI dictionary + formulas, permission-aware queries, filters/grouping, CSV/XLSX export (formula-injection-safe), async large exports, scheduled reports, timezone semantics. Read-only; never bypasses scope.
- **Owns:** ReportDefinition, KPIEntry, ExportJob, ScheduledReport.
- **References:** read models of all contexts through permission-aware queries.
- **Publishes:** `export.completed/failed`, `report.scheduled-run`.
- **Depends on:** all (read), 20 (file delivery of exports via 6), 21.
- **Key permissions:** `reports.view`, `reports.export` (separate, audited), `reports.schedule`.
- **Failure modes:** export by unauthorized scope → denied + audited (INV-022); N+1/query explosion → budgets + async path; timezone-naive daily KPI → rejected design (org timezone required).

## 19. SaaS Subscriptions
- **Responsibility:** plans/entitlements, trial/renew/grace/suspend/cancel, usage meters, server-side quotas, historical plan/price snapshots, provider boundary + webhook verification. Subscription status ≠ organization status [C].
- **Owns:** Plan(+version), Subscription, Entitlement, UsageMeter, QuotaCounter.
- **References:** Organization (2), payment provider events (via 20).
- **Publishes:** `subscription.activated/suspended/cancelled`, `quota.exceeded`, `trial.expiring`.
- **Depends on:** 2, 20, 13 (boundary only), 21.
- **Key permissions:** `billing.manage` (platform), `subscription.view` (org owner).
- **Failure modes:** duplicate provider webhook → idempotent; operator peeking at case content → denied by default (INV-023); quota bypass in jobs → enforcement at service layer, not UI.

## 20. Integrations & Developer Platform
- **Responsibility:** OpenAPI/versioning/error contract, scoped API credentials + rotation/revocation, rate limits, webhook signing/retries/replay protection, external-ID mapping, import/export with dry-run + error reports, integration health, outbox-backed delivery. CAD/CAM/accounting/carrier links are `complete` only with real API + credential + live test [C].
- **Owns:** ApiClient, ApiScope, WebhookEndpoint, WebhookDelivery, ExternalIdMap, ImportJob, ExportJobRef.
- **References:** all (through versioned contracts only).
- **Publishes:** `webhook.delivered/failed`, `import.completed-with-report`, `apiclient.revoked`.
- **Depends on:** outbox (M02), 21.
- **Key permissions:** `integrations.manage`, `webhooks.manage`, `imports.execute`.
- **Failure modes:** unsigned webhook → rejected; replayed delivery → deduped; import without dry-run on destructive mode → blocked.

## 21. Audit & Compliance
- **Responsibility:** append-only audit sink (actor, org scope, action, resource, time, correlation, outcome; before/after only when needed + redacted). Not mutable via normal API [C].
- **Owns:** AuditEvent (partitioned by tenant + time **[P]** physical design → M02).
- **References:** everything (as sink).
- **Publishes:** none (sink; read via `audit.read`).
- **Depends on:** clock + correlation propagation (M03).
- **Key permissions:** `audit.read` (auditor role, scoped).
- **Failure modes:** audit write failure → fail-safe path per M02 ADR (never silent loss); PII/secret in audit payload → redaction rules.

## 22. Platform Administration
- **Responsibility:** platform settings, retention policies, feature flags, ops visibility (health/metrics), incident inputs, backup/restore coordination records. No case-content access by default [C].
- **Owns:** PlatformSetting, RetentionPolicy, FeatureFlag, BackupRecord.
- **References:** Organization/Subscription IDs (opaque).
- **Publishes:** `retention.executed`, `featureflag.changed`.
- **Depends on:** 2, 19, 21.
- **Key permissions:** `platform.admin` (platform owner only), `retention.manage`.
- **Failure modes:** retention deleting referenced files → reference-check gate; flag flip affecting finance paths → approval + audit.

## Context relations (upstream → downstream)
`1,2` → all (scope/identity) · `3` → `4,13` · `5` → `4,13` (snapshots) · `4` → `7,9,10,13,14`
· `6` ↔ `4,9` · `7` → `8,10,11,12` · `10` → `4,7` (blocks) · `11` → `7,4` (availability)
· `13` → `14,19` (boundary reads) · `20` ↔ all (contracts) · `*` → `21` (audit) · `16,17` observe all, act least-privilege.

## Examples
- **Success:** Finance reads `OrderLine.priceSnapshot` — no call into Catalog tables; history stable after `pricelist.activated` v3.
- **Failure:** Report query joins `Inventory` tables directly in code → architecture review rejects; must use 11's query API (INV-002).
- **Edge:** Equipment breakdown (12) with instances queued (7) → 7 proposes alternate work center; 12 does not move instances itself.
- **Concurrency:** two branches consume last lot simultaneously → ledger (11) serializes; one gets `stock.insufficient`, case routed to backorder path.
