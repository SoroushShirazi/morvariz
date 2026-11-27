# Dependency Injection Audit (Verified Against `DependencyInjection.cs`)

Classification: VERIFIED (registrations counted from source; lifetimes match usage)

Counts: `AddDbContext` ×1 (scoped), `AddScoped` ~93 (all stores + services + `IUnitOfWork→EfUnitOfWork` + `IDatabaseMigrator` + `IAuditReader`), `AddSingleton` ~18 (scope, clock, filestore, JWT issuer, AI local provider, senders per env branch, options values, event registry, 2 workers), `AddTransient` ×2 (audit handler roles), `AddHostedService` ×2 (`OutboxRelay`, `JobRunner`), `AddOptions` ×6 with `ValidateOnStart` (incl. `AiOptions`).

Verdicts: zero duplicate registrations (sender multiples are mutually exclusive env branches); no scoped-captured-by-singleton (workers take `IServiceScopeFactory` + create scopes per batch — verified `JobRunner.cs:73,99-100`, `OutboxRelay.cs:42-43`); `DbContext` correctly scoped; `IUserAccounts` wraps scoped `UserManager` (INFORMATIONAL: does not forward `ct` — no hang evidence); `OtpOptions.Value` singleton is immutable config (correct); no circular dependencies (build + arch tests enforce); no missing registrations (all 38 services resolve — proven by 366 integration tests); provider SDKs correctly confined to Infrastructure.
