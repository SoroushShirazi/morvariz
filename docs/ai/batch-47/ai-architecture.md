# AI Architecture

Classification: VERIFIED | IMPLEMENTED | PROPOSED | ASSUMPTION

## Layering (arch-gate compliant)

- IMPLEMENTED — `DentalLab.Application/AI/`: `AiUseCases`, `AiGroundedAnswer`, `IAiProvider`, `AiRedaction`, `AiOutputValidator`, `LaboratoryCopilotService`, `AiAutomationAdvisor`. No EF, no AspNetCore, no HttpClient, no Serilog. `ArchitectureTests` 8/8 pass.
- IMPLEMENTED — `DentalLab.Infrastructure/AI/`: `AiOptions`, `LocalDeterministicAiProvider`. Provider SDKs (none yet) MUST stay here; future external SDKs are banned from Application/Domain/Api by the arch gate.
- IMPLEMENTED — `DentalLab.Api/Endpoints/AiEndpoints.cs`: thin mapping only (`/api/v1/orgs/{orgId}/ai/...`), org-anchor + `perm:ai.read` / `perm:ai.execute` enforcement, DTO shaping. Never calls providers directly; delegates to Application services.
- VERIFIED — DI: `AddOptions<AiOptions>`, `AddSingleton<IAiProvider, LocalDeterministicAiProvider>`, `AddScoped<LaboratoryCopilotService>`, `AddScoped<AiAutomationAdvisor>` (`DependencyInjection.cs`); `app.MapAi()` (`Program.cs`).

## Request flow

1. AuthN/Z: `MembershipScopeMiddleware` builds `MembershipContext`; endpoint checks `ctx.OrgId == orgId`; service checks `ctx.Has("ai.read"|"ai.execute")` + feature perm (`cases.read`, `quality.read`).
2. Context assembly: permission-aware store reads only (`ICaseStore`, `ICaseHistoryStore`, `IProductionTaskStore`, `IQualityInspectionStore`, `IDesignApprovalStore`, `IDesignRevisionRequestStore`, `ICaseAssetLinkStore`, `IOpsStore`). Cross-org → blind 404. Minimized + truncated via `AiRedaction`.
3. Generation: local deterministic templates over verified records (`Provider=local-deterministic`, `Model=rule-template-v1`). `IAiProvider.CompleteAsync` exists for future providers; the 5 implemented use cases do not require it.
4. Validation: `AiOutputValidator.Validate` (schema, lengths, IDs, script/JS-URI guards) before return.
5. Audit: `IAuditWriter` (`ai.workload-summarized`, `ai.case-explained`, `ai.failures-explained`, `ai.discussion-summarized`, `ai.qc-explained`, `ai.automation-advised`) + `IUnitOfWork.SaveChangesAsync`; relay → `AuditEvents`; readable via `IAuditReader`.
6. No background work needed: all 5 use cases are synchronous reads. `JobQueue` reuse is PROPOSED only if a future use case genuinely needs background processing (none does today). No duplicate queue/event/notification systems created.

## Why this is the smallest sufficient layer

- No generic agent framework, no tool-calling runtime, no vector store, no conversation-memory service (explicitly out of scope until retention/authorization rules are approved).
- Prompt templates are versioned strings inside the service (`rule-template-v1`); no external prompt registry.
- Timeout/retry/usage measurement for external providers is bounded by `AiOptions` but unexercised (no external calls). Cost/latency evidence in `ai-performance-and-cost.md`.
