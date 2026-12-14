# Architecture Overview — Morvariz

Modular monolith (ADR-0001) on `net10.0` (ADR-0006): one ASP.NET Core deployment, 22 bounded-context
modules (`bounded-contexts.md` ownership), one SQL Server 2019 database with one schema per context
(ADR-0008), files in a pluggable store with metadata in SQL (ADR-0009). Cross-module talk = in-process
service contracts + durable outbox events (ADR-0010); long work = DB-backed jobs (ADR-0011).

## Layering (ADR-0002)
`DentalLab.Domain` (entities/VOs, INV enforcement, zero framework deps) → `DentalLab.Application`
(use cases, ports, permission checks) → `DentalLab.Infrastructure` (EF, stores, adapters, relay, jobs) →
`DentalLab.Api` (auth boundary, binding, problem+json contract per ADR-0012, versioned `/api/v1`).
Full rule table: `dependency-rules.md`.

## Data & tenancy
Single DB + `tenantId` + enforced filters (ADR-0004); EF Core provider + migrations discipline + 2019-only
feature set (ADR-0007, `persistence-strategy.md`); no cross-schema FKs (ADR-0008); audit append-only +
Serilog/OTel/health (ADR-0013); secrets per env via vault-or-env (ADR-0014). Security posture
(`security-architecture.md`): policy-based permission claims + resource handlers + portal partition.

## Operations & quality
File pipeline (`file-storage-architecture.md`), job processing (`background-processing.md`), tests on local
2019 without Docker (`testing-strategy.md`), single-host deploy + backup/restore drills
(`deployment-and-operations.md`). Reporting reads via owner contracts + budgets (ADR-0019); AI governed
assistant only (ADR-0020). Authority map: M01 docs own domain truth; ADRs own technical choices; this file
summarizes and MUST NOT introduce new rules (conflicts → ADR wins until revised).
Status discipline: only ADR-0001…0006 are Accepted; every other choice named here is Proposed until the owner
approves it — see `architecture-decisions/index.md` before treating anything as decided.
