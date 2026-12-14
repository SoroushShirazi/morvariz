# API Requirements (conceptual) — Morvariz

Contract rules (normative, ADR-0012): `/api/v1` URL versioning · problem+json + `code` +
`correlationId` · allowlisted filter/sort · mandatory page caps · keyset-default for lists ·
long ops → 202 + jobId. Auth column cites the M01 catalog; every endpoint enforces tenant scope
+ resource ownership server-side (portal = forced clinic filter). List = keyset(**K**) or
offset-small(**O**) with documented reason per A8.

| Area | Operations (conceptual) | Key auth | Notes |
|---|---|---|---|
| Intake | POST cases (draft) · POST cases:submit · GET missing-items · POST info/attachments · POST accept/reject/cancel | cases.create/update + orders.approve | validation per work-type version; idempotent accept |
| Orders | GET order(+lines/snapshots) · POST change-request · GET revisions/diff | cases.read; change→re-approval | snapshots read-only, never live joins |
| Catalog | CRUD product/service (retire, not delete) · price-list versions + activate · clinic overrides | catalog/pricing.manage + approve | overlap → 422; history immune |
| Planning | GET board (dept/tech/due/clinic/priority, K) · POST assign/reassign · POST hold/resume · GET blockers | production.assign (+dept scope) | cross-scope needs grant+audit |
| Execution | POST stage-transition · POST time-entry · POST handover-note | transition perm + assignment | DnD = same call; 409 on race |
| Design | POST design-version · POST review-request · POST decision (approve/reject/changes+reason) | design.review / portal.approve | version binding mandatory |
| Files | POST upload (chunked where measured) · GET grant (short) · GET download?grant= · POST retention-review | assets.* separated | no grants pre-scan; access logged |
| QC | POST inspection (criterion results+evidence) · POST override(+reason) · NCR/CAPA CRUD · POST remake-request | quality.inspect / override / capa.manage | decided rows immutable |
| Inventory | GET stock/ledger (K) · POST receive/issue/transfer/adjust(+reason) · reserve/consume/release · lots CRUD | inventory.read/adjust + procurement.* | reasonless adjust → 422 |
| Procurement | POST request/approve/order/receive · POST discrepancy/return | procurement.* separated | over-receipt → variance flow |
| Equipment | registry CRUD · schedules · work orders · downtime post | equipment.manage/execute | downtime lists impacted instances |
| Finance | quotes/invoices/credit-notes/payments/allocations/refunds CRUD-ish (issued immutable) · balance/aging reads | finance.* separated | idempotency keys on money writes |
| Shipping | POST pack/dispatch/confirm · POD post · claim/return post · tracking GET | shipping.* | webhook path separate, signed |
| CRM/support | clinic/dentist CRUD · contracts · tickets/complaints + SLA transitions | crm.*/support.* | deactivation guard enforced |
| Notify | templates CRUD · preferences · broadcast (gated) · delivery-attempt reads | notifications.* | broadcast needs approval role |
| Automation/AI | rules CRUD + enable/disable + dry-run + executions read · AI execute/propose/approve | automation.*/ai.* | finance/external actions gated |
| Reports | KPI queries (budgeted) · export jobs (async) · scheduled reports | reports.view/export/schedule | over-budget → 202+job |
| Platform | plans/subscriptions · API clients/scopes/rotation · webhooks/endpoints/deliveries · imports(dry-run first) | billing/integrations.* | rotation kills old keys |
| Ops | health live/ready · info · audit reads (scoped) · retention dry-run/purge (gated) | audit.read / retention.manage | purge needs dry-run first |

Error codes used: `validation` 422 · `not-found` 404 (tenant-blind) · `conflict` 409 ·
`dependency-unavailable` 503 · `unexpected` 500 · authZ 403 · quota/rate 429. **[R]**.
