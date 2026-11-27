# Architecture & Dependency Map (Verified by Grep + Build + Arch Tests)

Classification: VERIFIED | IMPLEMENTED | HISTORICAL EVIDENCE (workstream inventory)

- Direction: `Application → Domain` only (csproj + zero `using DentalLab.Infrastructure`); `Infrastructure → Application`; `Api → Application + Infrastructure` (composition root). Arch tests 8/8 green.
- Api→EF: zero `DbContext/DbSet/SaveChanges/EF Core` types in Api (single `using Persistence` for `DatabaseFailureClassifier` only — classification, not data access).
- DI: 93 Scoped / 18 Singleton / 2 Transient, no textual duplicates; branch-exclusive sender registrations (not double); all 38 services + advisor registered; workers singleton+hosted with per-batch scopes (never capture scoped DbContext); singleton deps singleton-safe (scope service, clock, options, loggers, stateless provider, registry).
- No circular references (project DAG is linear; service-to-service concrete deps are Scoped→Scoped downward: Portal→Case/Catalog/Asset files; Import→Catalog; Exception→Feedback; Auth→Otp — no cycles; arch gate + build order confirm).
- No domain/infrastructure leakage (15 `Infrastructure` mentions in Application are comments). No duplicate abstractions (one port per store; one service per workflow). No hidden global state (ambient scope is the explicit `ITenantScope` service; no statics holding request state — verified by grep scope of workstream; correlation via `AsyncLocal` LogContext only).
- Dead/abandoned projects: none (4 src + 3 test projects, all built and tested). `DentistPortalScope` unfiltered by mechanical necessity (§2 evidence). `UX_Organization_Name` global uniqueness noted (display-label constraint, not a bug).
