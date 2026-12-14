# Morvariz — Backend

> Enterprise dental laboratory management platform. Backend-first.
> Stack: C# · ASP.NET Core Web API · EF Core · SQL Server · Clean Architecture · DDD · Modular Monolith.
> Working product name: `Morvariz`.

Master reference: `DentalLab_OS_Master_Prompt_Backend.md` (outside repo, provided by product owner).

## Status (M03 — 2026-10-19)

- **State:** Foundation built and green: `DentalLab.slnx` (7 projects, net10.0), build 0 warnings/0 errors, tests 57/57 (25 unit + 4 arch + 28 integration), `DentalLabOs_Dev`/`DentalLabOs_Test` on local SQL 2019 (compat 150, M03_Operations applied). Zero commits (no-commit policy holds).
- **Decisions:** A1–A8 approved and applied (see `docs/architecture/architecture-decisions/index.md`); 0007–0015 carry scoped Accepted status with documented open remainders; 0016–0020 stay Proposed.

- **Origin:** GREENFIELD. Repository folder was empty, not a Git repo, no solution/projects.
- **Baseline:** No code, no build, no tests, no migrations. Nothing to regress.
- **Environment verified:**
  - .NET SDK 10.0.402 (also 9.0.315, 10.0.301 installed; runtimes 8/9/10). No `global.json`.
  - SQL Server 2019 Enterprise (15.0.2000.5) on `localhost`, Windows Auth OK. No database created for this project yet.
  - No Docker. MSSQLSERVER + LocalDB available.
- **Policy:** No commits without explicit user approval. No broad rewrites. No fake-done claims.

## Docs

- `docs/project/milestone-status.md` — per-milestone reports (M00/M01/M02 inside).
- `docs/project/assumptions-and-open-questions.md` — assumptions + open questions.
- `docs/domain/` — M01 domain specs (8 docs). `docs/architecture/` — M02 ADRs + supporting docs.

## Next

- M04 — Identity & Organization (users, memberships, branches, permissions, invitations, last-owner invariant, suspension, audit, tenant middleware, IDOR matrix). READY: foundation, filters, outbox, jobs, harness, and DB line all exist.

See `docs/project/milestone-status.md` for the authoritative reports and acceptance criteria.
