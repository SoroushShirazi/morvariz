# Assumptions & Open Questions — Morvariz Backend

Updated: 2026-10-19 (M02). Resolved items move to `docs/architecture/architecture-decisions/`; do not delete history, mark resolved.
M02 note: C-1…C-6 unchanged; OQ-01…08 defaults now have owning Proposed ADRs (see architecture-decisions/index.md); Q5–Q8 still open pending owner infra answers.

## Assumptions (M00 baseline)

- A1 — Greenfield: folder `Dental Lab Management` was empty (0 files, no git). No user work existed to preserve; docs-only M00 changes are the full delta.
- A2 — Backend-only: no frontend in this phase; APIs must stay frontend-ready (contracts, auth, pagination, error format).
- A3 — Default architecture: modular monolith + Clean Architecture + DDD (per Master Prompt §2) unless M02 evidence contradicts. No microservices/Kafka/K8s without justification.
- A4 — Local SQL Server 2019 Enterprise is the dev database engine. No project database exists yet; naming/provisioning is M03–M04 work.
- A5 — No Docker on this machine: integration tests will target local SQL Server/LocalDB; container strategy deferred.
- A6 — Secrets policy: no secrets, connection strings with passwords, tokens, or real patient data in git/logs. Windows Auth preferred locally.
- A7 — Money = `decimal` with explicit rounding policy; timestamps = UTC + org timezone separately; synthetic test data only.
- A8 — No commits without explicit user approval. No test deletion/weakening to green a build. No `TODO`/`NotImplementedException`/permanent mocks on production paths.

## Capability map (M00) — Existing / Missing / Partial / Risk

All 22 bounded contexts (§2.3): **Missing** (no code). Nothing is `Partial` (no code = no partial credit).

| # | Bounded context | State | Note |
|---|-----------------|-------|------|
| 1 | Identity & Access | Missing | Strategy undecided → Q2 |
| 2 | Tenant & Organization | Missing | Strategy undecided → Q3 |
| 3 | CRM & Clinics | Missing | M05 |
| 4 | Case Intake & Orders | Missing | M06; lifecycle design in M01 |
| 5 | Catalog & Pricing | Missing | M05; snapshot invariant reserved |
| 6 | Digital Assets | Missing | M07 |
| 7 | Workflow & Production | Missing | M08; versioning invariant reserved |
| 8 | Tasks & Meetings | Missing | M09 |
| 9 | Design Collaboration & Approvals | Missing | M10 |
| 10 | Quality & CAPA | Missing | M12 |
| 11 | Inventory & Procurement | Missing | M13; ledger approach reserved |
| 12 | Equipment & Maintenance | Missing | M14 |
| 13 | Finance Operations | Missing | M15; decimal/rounding reserved |
| 14 | Shipping & Delivery | Missing | M16 |
| 15 | Notifications & Communication | Missing | M17; no provider wired |
| 16 | Automation | Missing | M18 |
| 17 | AI Assistance | Missing | M20; governed-assistant only |
| 18 | Reporting & Analytics | Missing | M19 |
| 19 | SaaS Subscriptions | Missing | M21 |
| 20 | Integrations & Developer Platform | Missing | M22; no external API touched |
| 21 | Audit & Compliance | Missing | Cross-cutting from M04 on |
| 22 | Platform Administration | Missing | — |
| — | Cross-cutting: error contract, versioning, observability, backup/restore, deployment | Missing | M03/M23–M25 |

Foundation (M03) also Missing: solution, projects, analyzers, OpenAPI, health checks, logging, test harness.

## Open questions

> Resolved 2026-10-19 (owner answers during M00 review) — locked for M02 ADRs:
> - Q1 → **TFM `net10.0`** (current LTS, newest EF Core). M02 ADR will record rationale + SQL 2019 compat check.
> - Q2 → **ASP.NET Core Identity** (self-contained first; OIDC deferred, must stay possible via auth-boundary design).
> - Q3 → **Single database + `tenantId` + enforced query filters** (modular-monolith default).
> - Q4 → **Git init approved and executed** (repo initialized, `.gitignore` added, **no commit yet** — commit needs separate explicit approval).

Remaining, non-blocking for M01 (needed later):

- Q5 — Database provisioning: create `DentalLabOs_Dev` on local SQL 2019 now (M03), or wait until M04 entities? Preferred: create at M03 with health-check only.
  → RESOLVED M03: `DentalLabOs_Dev` created + `M03_Operations` applied + compat 150 verified.
- Q6 — Integration-test database: dedicated local DB on SQL 2019 vs LocalDB? (No Docker, so Testcontainers is out.)
  → RESOLVED M03: dedicated `DentalLabOs_Test` primary (created, migrated, harness-proven); LocalDB remains documented fallback.
- Q7 — Localization/business defaults: default language(s), currency, timezone, tax posture for seed/reference data? (Nothing hardcoded per §1.2, but dev defaults needed.)
- Q8 — Remote/CI: is there (or will there be) a git remote + CI pipeline, or is this machine the only environment? Affects backup, review, and M25 readiness.
