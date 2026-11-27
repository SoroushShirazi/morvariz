# Service Dependency Map (Batch101)

Heaviest fan-in (read guards): IOrganizationStore/IMembershipStore/IRoleStore/IInvitationStore/IAuditWriter/IUnitOfWork/IClock — all scoped, stateless, no ownership issues. Largest ctors are composition services (EnterpriseService 24, ProductGenealogyService 22, CaseService 16, NonconformanceService 15, TechDocService 15) — read-model fan-in, not hidden writes. No circular dependencies (arch tests). Workers resolve per-batch scopes (IServiceScopeFactory verified in OutboxRelay/JobRunner).
