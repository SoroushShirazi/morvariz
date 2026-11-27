# AI Audit and Observability

Classification: IMPLEMENTED | VERIFIED

## Records (via existing Audit pipeline — no duplicate subsystem)

Per AI request (`IAuditWriter` + `IUnitOfWork`, relay → `AuditEvents`, read via `IAuditReader`):

- `ai.workload-summarized` / `ai.case-explained` / `ai.failures-explained` / `ai.discussion-summarized` / `ai.qc-explained` / `ai.automation-advised`
- Fields: `TenantId=OrgId`, `ActorKind=membership`, `ActorId=MembershipId`, `Action`, `ResourceKind=ai-assistance`, `ResourceId` (org or case), `Outcome`, `Detail` (truncated counts/description ≤500, never prompts/responses/PII), `CorrelationId`, `OccurredAtUtc` (+ `EventId` for idempotency).
- Redaction: `OutboxAuditWriter` maps `password/token/secret/key=` → `[redacted]`, truncates 2000.

## Observability

- Reuses `OpsService`/`OpsStore` depths + `OutboxLagHealthCheck` (no new health subsystem).
- Provider/model/template recorded in the ANSWER (`Provider=local-deterministic`, `Model=rule-template-v1`), not in logs; full prompts/responses never logged.
- Failure classifications (`AiRedaction.ClassifyFailure`) are operational metadata, safe to aggregate; raw payloads stay out.

## Evidence

`AiCopilotTests.Failure_Explanation_Never_Exposes_Raw_Secrets_And_Is_Audited`: explains → `OutboxRelay.DispatchDueBatchAsync` → `IAuditReader.QueryAsync(org, "ai.failures-explained")` contains the success row.
