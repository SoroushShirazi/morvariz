# Agent Assignments (10 specialists + Integration Lead)

> Rule: one writer per file-area at a time. The Integration Lead owns merges,
> final verification, and the green master. Agents coordinate through this file
> and SPRINT_BACKLOG.md — never by editing each other's owned surfaces.

| Agent | Ownership (files) | Backlog head | Output | Tests owned |
|---|---|---|---|---|
| A01 Backend/Core | `src/DentalLab.{Domain,Application,Infrastructure}` (excl. AI/Automation) | P3.OPS.01/02, P1.AUTH.* support | Services, migrations (additive) | Unit + integration for owned code |
| A02 API/Auth | `src/DentalLab.Api/**` (endpoints, middleware, auth) | P1.AUTH.*, P4.QA.02 | Endpoints, policies, antiforgery wiring | API contract + authz e2e assists |
| A03 AI Platform | `src/**/AI/**`, `AiOptions`, providers, copilot service | P2.AI.01/02, P1 groundwork | Providers, routing, memory, evals | Provider tests, grounding e2e assists |
| A04 Agents/Automation | `Automation*` backend + runtime + scheduler | P1.AUTO.02–04, P2.AI.05 (pilot) | Nodes, catalog, approvals, audit | Workflow execution + approval e2e (with A08) |
| A05 Frontend platform | `frontend/src/{components,api,i18n}` shared, router, shell | Cross-cutting UI primitives for waves | Reusable components, tokens | Component + RTL checks |
| A06 Feature UI | `frontend/src/pages/**` per assignment | Wave-assigned screens | Screens wired to real APIs | Page-level Playwright specs |
| A07 Learning/UXW | Learning Center, tours, tips engine, glossary, onboarding | P2.LEARN.* | Content + engine + paths | Tour/learning e2e, locale matrix |
| A08 E2E/QA | `frontend/e2e/**`, seeds/helpers, run scripts | P0.VER.*, P4.QA.* | Green suite, triage reports | Full Playwright suite |
| A09 Data/DB | Migrations, seed scripts, Test_E2E lifecycle, perf queries | Migration reviews, P3 analytics stores | Additive migrations, indexes | Migration + data-integrity tests |
| A10 Docs/Release | `docs/**`, installer scripts, release notes | All waves' evidence + notes | Accurate, implementation-linked docs | Doc-vs-code audits |
| **Lead (Integration/Architecture)** | Cross-cutting reviews, merges, final gates | Unblocks agents; owns master greenness | Verified commits only | Final sign-off per Definition of Done |

Line of succession for conflicts: Lead decides; decision logged in DECISIONS.md with reason.
