# ADR-0008 — FK Policy, Inter-Context Relations & Coupling Guards

- **Status:** Accepted · **Date:** 2026-10-19 · **Approved:** owner A2 (M03 gate). Revisit only via new ADR.
- **Context/Problem:** INV-002 (no cross-context table access) must be physically true, not just documented,
  while keeping referential sanity and delete protection (INV-019) across 22 contexts in one database.

## Options
1. One schema per bounded context + real FKs inside a schema + NO cross-schema FKs; cross-refs = Guid + app-level
   reference checks + events (proposal). 2. Single `dbo` schema + convention/tests only. 3. Cross-schema FKs everywhere.

## Pros/Cons
- Opt1: + ownership visible in DB, + accidental cross-joins stand out, + per-module migration folders; − 22 schemas
  to manage (trivial DDL), − cross-context deletes need service checks.
- Opt2: + simplest DDL; − boundaries invisible, easier to cheat.
- Opt3: + declarative integrity; − hard module coupling, blocks future extraction, delete cascades risk history (INV-014/019).

## Decision (proposal)
Opt1. Schema names: `identity, org, crm, cases, catalog, assets, prod, tasks, design, quality, inv, equip,
fin, ship, notify, auto, ai, reports, saas, integ, audit, platform`. Inside a schema: FKs with
`DeleteBehavior.Restrict` (never cascade history/finance). Across schemas: no FK;Application reference-check
service (per deleter: "who references me?") + domain events for downstream reaction. Shared primitives
(tenantId, audit columns) via model conventions, not a shared entity project.

## Rationale
Makes M01 relations policy (`domain-model.md`) mechanically checkable: a cross-schema FK in a migration =
failed review/CI grep.

## Consequences
+ Cheap extraction later; + safe deletes. − Extra service call on deletes (cached ref-counts where measured);
− reporting must use owner query contracts (ADR-0019).

## Impact on contexts & M01
Physicalizes ownership matrix; no M01 semantic change.

## Risks & mitigations
Orphaned refs → ref-check + nightly orphan report (M23). Dev friction → slice templates include check stubs (M03).

## Validation
M03: migration-grep test (no `REFERENCES` across schemas) + NetArchTest module rules + delete-blocked tests (M04+).

## M04 amendment — single persistence context (2026-10-19, implemented & tested)
One `OperationsDbContext` spans identity/org/audit/platform schemas so membership+outbox+audit commit
atomically with zero DTC. Module ownership stays enforced by namespaces, per-module configurations,
no-cross-schema-FK (migration-verified) and architecture tests. Consequences accepted: (1) stores use
`IgnoreQueryFilters()` + explicit org predicates (services validate scope; filters remain as fail-closed
backstop for ad-hoc queries); (2) Guid PKs use EF client-side sequential generation instead of
`NEWSEQUENTIALID()` (migration M04b — DB defaults broke multi-entity units of work with Empty keys);
(3) extraction of a module later splits its configurations first (documented exit path).
