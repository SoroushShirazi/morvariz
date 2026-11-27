# ADR Index — Morvariz

Single home: `docs/architecture/architecture-decisions/`. Status rule: **Accepted** ONLY where grounded in
the Master Prompt or an explicit owner approval (grounding cited per ADR). Everything else stays **Proposed**
until the owner approves — no silent promotion. Conformance basis: `../m01-conformance-review.md`.

| ID | Title | Status | Grounding / approval needed |
|---|---|---|---|
| ADR-0001 | Modular Monolith | Accepted | Master Prompt §2.3 + C-5 |
| ADR-0002 | Clean Architecture layers | Accepted | Master Prompt §2.2 |
| ADR-0003 | DDD tactical design | Accepted | Master Prompt §2.3 + M01 (details Proposed) |
| ADR-0004 | Multi-tenancy single-DB | Accepted | Owner C-3 |
| ADR-0005 | Identity + replaceable boundary | Accepted | Owner C-2 |
| ADR-0006 | TFM net10.0 + SDK policy | Accepted | Owner C-1 |
| ADR-0007 | EF Core + SQL 2019 + migrations | Accepted (scoped) | Owner A1; open: temporal tables, 2022+ features |
| ADR-0008 | FK/relations policy | Accepted | Owner A2 |
| ADR-0009 | File storage | Accepted (port + local dev) | Owner A6; open: prod backend, scanner, thumbnails |
| ADR-0010 | Events/outbox/inbox | Accepted (mechanics) | Owner A7; broker only via new ADR |
| ADR-0011 | Background jobs | Accepted (built-in) | Owner A7; Hangfire only via new ADR |
| ADR-0012 | API versioning/errors/validation/pagination | Accepted | Owner A8 + A4 |
| ADR-0013 | Audit/observability | Accepted (scoped) | Owner A4; open: prod sinks, fail-safe detail, retention |
| ADR-0014 | Secrets/config/file security | Accepted (scoped) | Owner A5; open: vault, rotation, prod story |
| ADR-0015 | Test strategy (no Docker) | Accepted | Owner A3 + A4 |
| ADR-0016 | Deployment/backup/restore/DR | Proposed | needs: target, RPO/RTO, schedules, Q8 (CI/remote) |
| ADR-0017 | Authorization + clinic separation | Proposed | needs: mechanics, SoD pairs (M04), bypass allowlist |
| ADR-0018 | Deletion/retention | Proposed | needs: periods per type, hold owner, audit retention |
| ADR-0019 | Reporting architecture | Proposed | needs: budgets, KPI sign-off |
| ADR-0020 | AI policy + clinical limits | Proposed | needs: provider+terms, budget, tool registry, red-line changes |
| ADR-0021 | Delivery service boundary + extraction path | Accepted (scoped) | Owner direction 2026-11-23: in-process module now; extraction only via new ADR/triggers |

## Consolidated approval checklist for the owner — APPROVED 2026-10-19 (A1–A8)
1. ADR-0007/0008: EF major + Guid PKs + 19,4 money + schema-per-context + no-cross-FK. **APPROVED (A1, A2).**
2. ADR-0012/0015: URL versioning + FluentValidation + NetArchTest/test-reset packages + test-DB choice. **APPROVED (A8, A4, A3).**
3. ADR-0013/0014: Serilog + OTel + sinks + vault-or-env decision. **APPROVED scoped (A4, A5): env+user-secrets now, vault later; dev sinks now.**
4. ADR-0009/0010/0011: dev file root + outbox/relay + built-in jobs approach. **APPROVED (A6 port+local, A7).**
5. ADR-0016/0018: deploy target + backup schedule + retention periods. (needed by M03/M04; periods final by M23)
6. ADR-0017/0019/0020/0005-mail: SoD pairs IMPLEMENTED per M01 §3 in M04 (owner-transfer, self-change bans, must-possess grants; full-matrix proof on identity slice, portal/business proof in slices); report budgets (M19), AI provider+budget (M20), mail/SMS provider still DEFERRED (LoggingSender declares delivery=manual).
