# Dependency Injection Register (Batch101)

All ~110 services Scoped; singletons: tenant scope, clock, senders, registry, relay/runner (scope-per-batch verified). No missing/duplicate registrations (suite boots green); no service-locator; no concrete leakage across boundaries (ports); no circular deps; no scoped-in-singleton (IServiceScopeFactory); disposables (DbContext/streams/scopes) owned per-batch. Composition root documented in Batch100 (unchanged).
