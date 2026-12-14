# Implementation Changelog

Classification: IMPLEMENTED | VERIFIED

## Added (Application)

- `src/DentalLab.Application/AI/AiUseCases.cs` — 6 stable use-case IDs + `IsKnown`.
- `src/DentalLab.Application/AI/AiGroundedAnswer.cs` — `AiGroundedAnswer`, `AiSourceReference`, `AiClaimKind`.
- `src/DentalLab.Application/AI/IAiProvider.cs` — `IAiProvider`, `AiCompletionRequest/Response`.
- `src/DentalLab.Application/AI/AiRedaction.cs` — `Truncate`, `DescribePatientRef`, `ToPlainText`, `ClassifyFailure`.
- `src/DentalLab.Application/AI/AiOutputValidator.cs` — strict schema/length/ID/script guards + `IsAllowedValue`.
- `src/DentalLab.Application/AI/LaboratoryCopilotService.cs` — 5 read-only grounded methods + audit (`Provider=local-deterministic`, `Model=rule-template-v1`).
- `src/DentalLab.Application/AI/AiAutomationAdvisor.cs` — advisory-only, `CanActivate=false`, empty actual catalogs.

## Added (Infrastructure)

- `src/DentalLab.Infrastructure/AI/AiOptions.cs` — limits (4000/20/10/15s), no secrets.
- `src/DentalLab.Infrastructure/AI/LocalDeterministicAiProvider.cs` — no-network `IAiProvider`.
- `DependencyInjection.cs` — `AddOptions<AiOptions>`, `AddSingleton<IAiProvider, LocalDeterministicAiProvider>`, `AddScoped<LaboratoryCopilotService>`, `AddScoped<AiAutomationAdvisor>`.

## Added (Api)

- `src/DentalLab.Api/Endpoints/AiEndpoints.cs` — 6 routes under `/api/v1/orgs/{orgId}/ai/...`, org-anchor + `perm:ai.read`/`ai.execute`.
- `Program.cs` — `app.MapAi()`.

## Added (tests)

- `tests/DentalLab.UnitTests/AiOutputValidatorTests.cs` — 9 tests.
- `tests/DentalLab.IntegrationTests/AiCopilotTests.cs` — 6 tests (permission, isolation, audit, injection, automation, provider bounds).

## Fixed during implementation

- FIXED — `RevisionRequestStatuses` string constants (no `RevisionStatus` enum); `MembershipContext` using; `IUnitOfWork` persistence for AI audits; `DbContext` scope lifetime in tests (service use inside `CreateScope`); discussion answer now contains the "never approves a design" boundary; audit test drains `OutboxRelay` before `IAuditReader` assertion.

## Not changed

- VERIFIED — No schema/migration changes. No frontend changes. No deletions. No commits/pushes. No destructive Git. Dev DB untouched.
