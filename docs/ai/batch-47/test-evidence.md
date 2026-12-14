# Test Evidence

Classification: VERIFIED | IMPLEMENTED

## Scope

- Developer DB (`DentalLabOs_Dev`) remained untouched: no migrations, no seeds, no test runs target it. Only read-only `SELECT COUNT(*)` probes performed (87898 rows in `platform.OutboxMessages` at evidence time — count only, no writes).
- All DB-backed tests ran against isolated `DentalLabOs_Test` (via `DentalLab_TestConnection` default `Server=localhost;Database=DentalLabOs_Test;...`), with `Respawn` reset per test and `MigrateAsync` on Test DB only.

## Exact executions (Batch 47)

- VERIFIED — `dotnet build DentalLab.slnx`: 0 errors (pre-existing xUnit analyzer warnings only).
- VERIFIED — `dotnet test tests/DentalLab.UnitTests`: **77/77 passed** (includes 9 new `AiOutputValidatorTests`: valid pass, unknown use-case, script, JS-URI, oversize, bad ID, PatientRef withholding, angle-bracket stripping, failure classification).
- VERIFIED — `dotnet test tests/DentalLab.ArchitectureTests`: **8/8 passed** (Domain/Application/Api layering intact after AI additions).
- VERIFIED — `dotnet test --filter AiCopilotTests`: **6/6 passed** (~1–3s, real SQL on Test DB):
  1. `Workload_Summary_Requires_AiRead_And_Is_Grounded`
  2. `Case_Explanation_Is_Tenant_Isolated_And_Withholds_PatientRef`
  3. `Failure_Explanation_Never_Exposes_Raw_Secrets_And_Is_Audited` (relay drained, `IAuditReader` row asserted)
  4. `Discussion_Summary_Treats_Injection_As_Data_And_Preserves_Versions`
  5. `Automation_Advise_Never_Activates_And_Requires_AiExecute`
  6. `Local_Provider_Performs_No_Network_And_Respects_Bounds`
- VERIFIED — `dotnet test --filter OutboxTests|JobTests|OpsTests`: **10/10 passed** (no regression in Outbox/JobQueue/Ops foundations).

## DB / migration state

- VERIFIED — `DentalLabOs_Test.dbo.__EFMigrationsHistory`: 54 applied rows at evidence time; Test `platform.OutboxMessages` empty after suite (Respawn-clean).
- VERIFIED — No new EF migrations added in Batch 47 (no schema change; AI layer uses existing tables only).
- VERIFIED — `git status`: 2 modified (`Program.cs`, `DependencyInjection.cs`), 6 new paths (`docs/ai/`, `AiEndpoints.cs`, `Application/AI/`, `Infrastructure/AI/`, 2 test files); 0 deleted.
