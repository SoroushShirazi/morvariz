# Dependency Injection Audit

Classification: VERIFIED (counts + lifetime review; arch tests green)

Registrations (`DependencyInjection.cs`): 1 `AddDbContext` (scoped), 93 `AddScoped` (stores, services, `IAuditReader`, `IUnitOfWork→EfUnitOfWork`, `IDatabaseMigrator`), 18 `AddSingleton` (scope service, clock, filestore, JWT issuer, AI provider, senders per env branch, options values, registry, 2 workers), 2 `AddTransient` (audit handler ×2 roles), 2 `AddHostedService` (relay+runner), 6 `AddOptions` (incl. `AiOptions`, all `ValidateOnStart`), 1 `AddIdentityCore`. No duplicates (branch-exclusive sender registrations are if/else, not double). No registration drift between API and test hosts (test host calls the same `AddDentalLabInfrastructure`; reader resolvable per Batch 47 fix comment).

Liflifetime correctness: workers create scopes per batch (never capture scoped DbContext); singletons depend only on singletons/options/loggers/stateless; `OtpOptions.Value` singleton is options-snapshot (correct); `IUserAccounts` wraps `UserManager` (scoped) without forwarding `ct` — INFORMATIONAL appearance note, no hang evidence, unchanged. `DentalLab.Application` has no Infrastructure reference (build would fail otherwise + arch test enforces). Removing/changing registrations: covered by DI-composition tests implicitly (every service resolved in 366 integration tests).
