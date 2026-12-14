# AI Use-Case Prioritization

Classification legend: VERIFIED | IMPLEMENTED | FIXED | PROPOSED | DECISION REQUIRED | EXTERNAL | UNSUPPORTED | ASSUMPTION

## Method

- VERIFIED — Evaluated against actual persisted stores (Cases, Production, Assets M29, DesignApproval M30, RevisionRequests M31, Equipment M32, Inventory M17/M20, Procurement M19, Ops/Outbox/JobQueue, DemandOutlook, SupplierIntel, CaseChart). No assumed tables.
- VERIFIED — No Notification entity, no SaaS subscription/entitlement tables, no G-code/machine-job tables, no Annotation overlay table (closest: CaseNote/TaskComment/RevisionRequest).

## Evaluated use cases

### UC-1 Laboratory operations assistant → SELECTED (workload-summary)

- Role: Lab manager / dispatcher. Problem: triage open work across cases/tasks/approvals/QC/queues.
- Data required: Case counts, task search totals, open revisions, recent fails, OpsStore depths + recent failures. All authorized, non-sensitive counts.
- Sensitivity: Low (counts + org-level depths; no PatientRef, no contacts, no payloads).
- Expected output: Grounded counts + suggested next admin actions (no auto-assignment).
- Risk: Low. Benefit: High (daily triage). Provider: none (local-deterministic). Complexity: Low. Human review: verify in lists before acting.
- Status: IMPLEMENTED (`LaboratoryCopilotService.SummarizeWorkloadAsync`, `perm:ai.read`).

### UC-2 Case information assistant → SELECTED (case-explanation)

- Role: Lab staff / clinic user (via existing portal scoping). Problem: understand one case without opening 5 screens.
- Data: Case row + history events + linked asset versions + approvals/pin + revisions + inspections. Minimized; PatientRef withheld.
- Sensitivity: Medium (PatientRef pseudonymous; notes may contain clinic text). Mitigation: blind 404 cross-org, `cases.read` + `ai.read` gate, redaction.
- Risk: Low-Medium. Benefit: High. Provider: none. Complexity: Low. Human review: confirm in case detail.
- Status: IMPLEMENTED (`ExplainCaseAsync`).

### UC-3 Design collaboration assistant → SELECTED (discussion-summary)

- Role: Designer / lab reviewer. Problem: long annotation/revision threads; missed open items.
- Data: CaseNotes (Message/Decision/Approval) + DesignRevisionRequests (AssetId+Version+Status). Exact version preserved.
- Sensitivity: Low-Medium (review text). Risk: Low (read-only; never approves). Benefit: Medium-High.
- Status: IMPLEMENTED (`SummarizeDiscussionAsync`).

### UC-4 QC documentation assistant → SELECTED (qc-workflow-explain)

- Role: QC personnel. Problem: understand what is recorded vs missing before inspection.
- Data: QualityInspection rows for the case (verdicts + reasons) + documented workflow rules.
- Sensitivity: Low. Risk: Medium if misread as a decision — mitigated by explicit "decides nothing" warning + `quality.read` gate.
- Prohibited (enforced): no pass/fail, no criteria invention, no override.
- Status: IMPLEMENTED (`ExplainQcWorkflowExplain` → `ExplainQcWorkflowAsync`).

### UC-5 Manufacturing operations assistant → SELECTED NARROW (job-failure-explain via ops failures)

- Role: Production operator / admin. Problem: understand why a job/outbox item failed without exposing secrets.
- Data: `IOpsStore.GetRecentFailuresAsync` (Kind/Ref/truncated Message/At) + queue depths. No G-code, no toolpaths, no machine params (none exist).
- Sensitivity: Low (truncated operational messages only). Risk: Low.
- Explicitly NOT implemented: G-code generation/execution, toolpaths, machine parameters, equipment commands (UNSUPPORTED — no such tables; prohibited §19).
- Status: IMPLEMENTED (`ExplainFailuresAsync`).

### UC-6 Inventory assistant → DEFERRED (PROPOSED, not implemented)

- Reason: stock/reservation/procurement reads are feasible (`InventoryService`, `DemandOutlookService`, `SupplierIntelService`), but summary value without cost/valuation policy + supplier-contact sensitivity needs Product sign-off. No consumption/reorder invention allowed. DECISION REQUIRED.

### UC-7 Analytics assistant → DEFERRED (PROPOSED, not implemented)

- Reason: existing read models are counted-facts (`OpsService`, `DemandOutlookService`, `SupplierIntelService`, `CaseChartService`). Natural-language explanations risk inventing metrics from missing history. Only server-calculated results may be surfaced; model arithmetic prohibited. Needs metric-by-metric approval. DECISION REQUIRED.

### UC-8 Support/troubleshooting assistant → PARTIALLY IMPLEMENTED (via UC-5)

- Implemented slice: persisted JobRunner/Outbox failure classification + documented recovery pointer. Not implemented: open-ended error library, email-content parsing, URL fetching (prohibited). PROPOSED for docs-only expansion.

### UC-9 AI-assisted rule configuration → ADVISORY ONLY (automation-draft-advise)

- Reason: no automation engine exists (baseline UNSUPPORTED). Advisor validates against the actual (empty) catalog and always returns `CanActivate=false`. Never creates/activates/executes rules. Status: IMPLEMENTED as safe advisory (`AiAutomationAdvisor`, `perm:ai.execute`).

## Non-goals (explicitly rejected)

- UNSUPPORTED — Clinical diagnosis/treatment, QC pass/fail, manufacturing control, inventory mutation, invoicing/payment changes, subscription/entitlement changes, role/permission changes, cross-tenant access, record deletion, arbitrary code/SQL, unrestricted API invocation. See `ai-threat-model.md` + §19.
