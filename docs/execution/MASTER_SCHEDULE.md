# Master Schedule — Morvariz Evolution

> Capacity assumption (stated, rescaleable): **1 senior engineer (me) + parallel
> subagents for verification**. Calendar math below uses ~20 engineering-days/month.
> With N engineers, divide durations by ~0.7×N (coordination overhead), never by N.
> Quality gates per task: build → typecheck → unit → integration → e2e → i18n/RTL →
> evidence. Statuses: NOT_STARTED, READY, IN_PROGRESS, BLOCKED, IMPLEMENTED_NOT_VERIFIED, VERIFIED, DEFERRED_WITH_REASON.

## Wave plan (dependency order, not forced)

> Ecosystem track (patient platform) is integrated here, not in a parallel
> schedule: Wave 2 picks up P2.LEARN foundation, Waves 4–5 carry the patient
> domain behind the Wave-1 green gate. Details: `ecosystem/` docs.

| Wave | Content | Entry condition | Duration* | Status |
|---|---|---|---|---|
| 0 | Discovery + inventory (this doc set) | — | 2–3d | IN_PROGRESS |
| 1 | Stability closure: e2e re-baseline, PID 3600, green-master discipline | Wave 0 | 1–2 wks | IN_PROGRESS (suite running) |
| 2 | Auth hardening leftovers + automation delay/approval nodes + blueprint follow-ups | Wave 1 green | 3–4 wks | NOT_STARTED |
| 3 | Learning foundation: tips engine, help infra, Learning Center, error-recovery copy | Wave 1 green | 5–7 wks | NOT_STARTED |
| 4 | AI core: routing/health, memory, grounded tools + approval | Wave 2 (perms) | 6–8 wks | NOT_STARTED |
| 5 | Clinical depth: preflight coverage, dental twin v1, intent engine v1 | Wave 2 | 8–12 wks | NOT_STARTED |
| 6 | Enterprise ops: finance, inventory, notifications, PWA, installer | Waves 2–3 | 8–12 wks | NOT_STARTED |
| 7 | Agents + predictive + knowledge graph (pilot-first) | Wave 4 | 10–14 wks | NOT_STARTED |
| 8 | Full validation gate (Wave-8): regression, security, perf, usability | All above | 3–4 wks | NOT_STARTED |
| 9 | Release readiness + notes | Wave 8 | 1–2 wks | NOT_STARTED |

*Expected case; conservative = ×1.5. Single-engineer calendar: Waves 0–2 ≈ 2 months; full program ≈ 12–14 months.

## Milestones (expected)

- M1 (end Wave 1): full e2e green on isolated stack; single-Dev restored; no orphan locks pending except user-admin action.
- M2 (end Wave 2): auth gaps closed with permission-matrix e2e; automation has delay+approval nodes.
- M3 (end Wave 3): Learning Center live with 12+ real articles; error-recovery copy done.
- M4 (end Wave 4): provider routing + conversational memory + first grounded tool, all audited.
- M5 (end Wave 5): dental twin v1 + intent v1 behind real e2e journeys.
- M6 (end Wave 6): finance/inventory/notification depth live; PWA installable.
- M7 (end Wave 7): one pilot agent with approvals + audit; radar v1 with evidence links.
- M8/M9: validation gate signed; release notes published.

## Sprints (1-week cadence from 2026-11-15)

- Sprint 1 (current): P0.VER.01–03, P1 backlog grooming, Wave-0 docs. Success = suite result + reds triaged.
- Sprint 2: P0.VER.02 fixes + P1.AUTH.01–03 + P1.AUTO.02 design.
- Sprint 3+: per WBS order; re-forecast every Friday (planned vs actual).

## Critical path

e2e re-baseline → permission-matrix tests → automation delay/approval → grounded AI tools → pilot agent. Anything touching authz or the automation runtime sits on it; learning content and analytics are parallelizable off-path.
