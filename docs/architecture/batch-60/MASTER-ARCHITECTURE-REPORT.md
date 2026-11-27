# MASTER ARCHITECTURE REPORT — Dental Lab OS (Batch 60)

A new developer's map to the entire system. Every claim verified in-batch; details in sibling docs.

## 1. What the product is
Multi-tenant dental laboratory OS: organizations own clinics; clinics submit cases; labs run production tasks, QC inspections, design approvals, shipments, inventory, procurement, finance — all tenant-isolated, audited, and permission-gated. A read-only dentist portal and a local-only AI assistant (no external provider, no UI surface) ride on the same core.

## 2–3. Solution structure & projects
`DentalLab.slnx`: Domain (entities, Result/Error, zero refs) ← Application (38 services + AI advisor, refs Domain only + `Microsoft.Extensions.Options`) ← Infrastructure (EF Core stores, `OperationsDbContext` + 53 query filters, 38 migrations + snapshot compat 150, workers, files, JWT, health) ← Api (composition root, 18 endpoint files, middleware, no EF types). Tests: Unit 77, Integration 366 (real SQL Test DB), Architecture 8; DrillTests outside sln (scratch only). Frontend: React 19 + Vite + three.js, 35 pages, 12+3+27 routes, 4-lang compile-gated i18n, 3 themes + 3 accents. See `solution-architecture.md` (Mermaid) and `service-inventory.md` (all 38 services with ctor deps).

## 4–6. Startup, requests, services
Host builds config → DI (`dependency-injection-analysis.md`: 93 scoped, 18 singleton, 2 transient, 2 hosted) → JWT auth → membership middleware (fresh-row validation, trusted context + tenant scope) → authorization (dynamic `perm:*` + service `ctx.Has`) → endpoint → Application service → store port → EF → SQL. No layer skipped, none bypassed. Ownership map: `business-rule-ownership-map.md` (each transition has exactly one service owner; Api/Domain enforce nothing). Call chains: `critical-method-and-call-chain-audit.md` (265 methods indexed in `method-coverage-index.md`; Tier-1 deep dives + Tier-2 read contract in `method-level-analysis*.md`). End-to-end: `end-to-end-workflows.md` (8 Mermaid sequences).

## 7–8. Database & tenant isolation
Entities in `domain-model-integrity-review.md` + `database-schema-and-integrity-audit.md`; migrations in `migration-chain-audit.md`; deadlines/history trust in `historical-data-trustworthiness.md`. Isolation: filters + explicit OrgId + endpoints anchors + blind 404s + no shared caches; suspension blocks writes org-wide (incl. Batch 57 note fix) while HR admin stays available by design. Full detail: `security-and-tenant-architecture.md`, `cross-entity-data-integrity.md`, `transaction-concurrency-and-idempotency-audit.md`.

## 9–10. Product completeness & gaps
Shippable core verified end-to-end (cases→tasks→QC→rework→design→procurement→finance→shipment), honest read models, no fake features. Genuinely missing (scope decisions, not defects): notifications, SaaS billing, automation engine, external integrations/devices, AI UI + provider, cross-org analytics. See `service-inventory.md`, `end-to-end-workflows.md`, Batch 50/53 evidence (referenced, not duplicated).

## 11. Reliability, performance, testing
At-least-once outbox/jobs with idempotent handlers; dead-letters visible; no silent failures; RowVersion races → 409. Measured: full suite ~75s; no production claims. Tests: `test-coverage-analysis.md` + `quality-gate-definition.md` (Batch 57). No perf benchmarks beyond suite timings; no live multi-instance test (protocol code-reviewed).

## 12. Maintainability for newcomers
Start at `service-inventory.md` (what owns what) → `critical-method-and-call-chain-audit.md` (how it works) → `end-to-end-workflows.md` (how it flows) → `domain-model-integrity-review.md` (what it persists). Debt: `technical-debt-register.md` (all P3/INFO; no P0/P1). Dependencies: `service-dependency-map.md` (no cycles; ProductionService breadth is the one watch item).

## 13. Strategy & glossary
Roadmap: `architecture-improvement-roadmap.md` (empty P0/P1 is a finding). Glossary: OrgId = tenant key; Draft→Submitted→Accepted→… case lifecycle; `EnsureWritableAsync` = suspension gate; blind-404 = cross-tenant NotFound; `UX_*` = unique constraints; `perm:*` = dynamic permission policies; Respawn = per-test DB reset; `dl.refresh` = HttpOnly refresh cookie; memberless = pre-membership JWT (org creation only); ceiling = portal permission cap (`portal.read`, `portal.orders.create`).

## Overall assessment
HEALTHY WITH DOCUMENTED LIMITATIONS: coherent layering, single-owner rules, enforced isolation, tested contracts, honest boundaries. Blocked items are all external to code (witness sign-off, staging host, commercial/legal decisions, AV provider, SSO, backup scheduler). No spec-violating refactor was performed; the one defect found was fixed with a test.
