# Laboratory Copilot Design

Classification: IMPLEMENTED (backend) | PROPOSED (frontend placement)

## Scope

Narrowly scoped to 5 read-only use cases (§2–§6 of prioritization). No conversational memory in Batch 47 (per-request scopes only; no cross-user/org carryover by construction).

## Methods

- `SummarizeWorkloadAsync(ctx)` — `ai.read`. Counts via `SearchAsync` totals, `ListOpenAsync`, `ListRecentFailsAsync`, `IOpsStore` depths/failures.
- `ExplainCaseAsync(ctx, caseId)` — `ai.read` + `cases.read`. Case + events + notes + linked assets + approvals/pin + revisions + inspections.
- `ExplainFailuresAsync(ctx, take)` — `ai.read`. `GetRecentFailuresAsync` (clamped 1–10) + depths; `AiRedaction.ClassifyFailure` buckets.
- `SummarizeDiscussionAsync(ctx, caseId)` — `ai.read` + `cases.read`. Notes + revision threads; exact `AssetId+vVersion`; injection treated as data.
- `ExplainQcWorkflowAsync(ctx, caseId)` — `ai.read` + `quality.read`. Documented rules + recorded inspections + missing-field list.
- All: minimize → template → `AiOutputValidator` → `AuditAsync` (+ `SaveChangesAsync`).

## Boundaries

Tenant isolation (blind 404), clinic ceiling (no `ai.*` for portal), no asset bytes, no contacts, no PatientRef echo, no mutations, no tool calls, no background jobs, no shared memory. Conversation boundaries: none retained; each call is stateless (explicit non-goal until scope/retention/deletion/authZ rules are approved).

## API (IMPLEMENTED)

- `GET /api/v1/orgs/{orgId}/ai/workload-summary` (`ai.read`)
- `GET /api/v1/orgs/{orgId}/ai/cases/{caseId}/explanation` (`ai.read`)
- `GET /api/v1/orgs/{orgId}/ai/failures?take=` (`ai.read`)
- `GET /api/v1/orgs/{orgId}/ai/cases/{caseId}/discussion-summary` (`ai.read`)
- `GET /api/v1/orgs/{orgId}/ai/cases/{caseId}/qc-explanation` (`ai.read`)
- `POST /api/v1/orgs/{orgId}/ai/automation-advice` (`ai.execute`)

## Placement (PROPOSED)

Operations dashboard, case detail, design collaboration thread, QC workspace, queue/ops failures view, (later) rule editor. Each placement renders answer + sources + limitations + warning + feedback; no standalone chatbot.
