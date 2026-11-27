# ADR-0004 — Multi-Tenancy: Single Database + tenantId

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** owner decision C-3 (M00) + Master Prompt §3.
- **Context/Problem:** Every row, query, job, file, event, report, and export must be tenant-proof from the
  first slice (INV-001), on one SQL Server 2019 instance, without per-tenant operational sprawl.

## Options
1. Single database, non-nullable `tenantId` on every business row + enforced filters (accepted direction).
2. Database per tenant. 3. Schema per tenant. 4. tenantId column with only disciplined (unenforced) filtering.

## Pros/Cons
- Opt1: + one backup/migration line, + cross-tenant ops queries possible (platform-blind per INV-023),
  + cheap onboarding; − one noisy codebase must never forget the predicate (needs enforcement, not discipline).
- Opt2: + strongest isolation; −  N connection strings, migrations × N, reporting joins painful, overkill now.
- Opt3: − migration/DDL sprawl on SQL 2019, weak tooling story.
- Opt4: − one forgotten `Where` = breach; rejected outright.

## Decision
Option 1 with enforcement layers: (a) tenant resolved ONLY from authenticated membership at API boundary
(body-supplied tenantId never trusted); (b) EF global query filters per tenant (+ explicit, tested bypass for
platform/audit paths); (c) tenant in job payloads, cache keys, file keys, event envelope, export scope;
(d) cross-tenant IDOR test matrix from day one (20 acceptance scenarios).

## Rationale
Owner-approved; fits modular monolith + single host; keeps SaaS onboarding cheap while INV-001/003 make
forgetting structurally hard.

## Consequences
+ Simple ops; + cheap tests. − Filter-bypass code must be rare, reviewed, and covered (ADR-0017);
− per-tenant restore granularity limited (documented in ADR-0016: restore = whole DB + tenant-scoped export).

## Impact on contexts & M01
Touches all 22 contexts identically; M01 ownership/scoping text stands. Branch/department remain sub-scopes,
not boundaries (glossary affirmed).

## Risks & mitigations
Leak via missed predicate → global filters + arch tests + IDOR matrix. Bypass abuse → allowlisted call sites
only. Heavy-tenant noise → quotas (C19) + reporting budgets (ADR-0019).

## Validation
M04: IDOR tests across API/file/report/export/job; negative test: tenant-B id returns 404 (no existence leak).

## Needs owner approval
None for the direction (C-3 approved). Filter-bypass allowlist policy is detailed in ADR-0017 (Proposed).
