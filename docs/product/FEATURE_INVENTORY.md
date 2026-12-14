# Morvariz — Feature Inventory (Wave 0, verified from source)

> Baseline: repo `master` @ `78bd669`, 2026-11-15. Every entry below was read
> from code, config, database, or a running server — not from memory.
> Status vocabulary follows the project Definition of Done.

## 1. Frontend routes (89 `<Route>` entries, `frontend/src/App.tsx`)

| Area | Routes | Status |
|---|---|---|
| Product entry | `/` → session Gate; `/welcome` marketing landing; `/login`, `/register`, `/forgot-password`, `/reset-password`, `/confirm-email`, `/gate`, `/orgs/new`, `/invitations/accept` | VERIFIED (browser-tested on installed build, desktop 1280) |
| Dentist portal (`/portal`) | cases, order, cases/:id, tracking, collaboration, presentation | VERIFIED (prior e2e; G06 waves green) |
| Workspace (`/org/:orgId`) | home, overview, work, governance, workbench, tasks, workflows, automations (+builder), copilot, search, notifications, onboarding, academy, account | VERIFIED (anonymous smoke + authenticated spot-checks; full re-baseline running) |
| Dental cases | cases, cases/:id (+chart, +job-pack), intake, clinics (+detail), customer-accounts, catalog (+item), queue | VERIFIED (prior suites) |
| Production | production, control-tower, scheduling (+plan), cadcam, execution-center, shipments, delivery | VERIFIED (prior suites) |
| Quality | quality center/intelligence, data-quality, exceptions, records, release, review-room | VERIFIED (prior suites) |
| Finance & commercial | finance, invoices, billing/saas, commercial, procurement, reports, analytics, customer-success | VERIFIED (prior suites) |
| Inventory/equipment | inventory (+center), equipment (+center), assets, mesh-intelligence, precision-measurement, model-comparison | VERIFIED (prior suites) |
| Organization | members, roles, invitations, branches, org-structure, branding, audit | VERIFIED (prior suites) |
| Knowledge/AI | knowledge, knowledge-assistant, copilot, workflow-intelligence, document-intelligence, forecasting | Copilot VERIFIED live (fa+en, ollama); assistants covered by prior suites |

## 2. Backend API (67 endpoint files, ~905 mapped operations)

- ASP.NET Core minimal APIs, versioned under `/api/v1`, org-scoped with `MembershipContext` per request and `perm:*` authorization policies.
- Auth: JWT bearer (15 min) + HttpOnly refresh cookie with rotation, reuse detection (family revoke), antiforgery on cookie endpoints, rate-limited auth endpoints, lockout 5 attempts / 10 min, no-enumeration errors, audit-logged.
- No CORS policy configured: same-origin only (correct for the self-hosted installed app; any cross-origin use must add an explicit allow-list, not `AllowAnyOrigin`).
- Social login (Google/Apple/Facebook/OTP-email): **NOT implemented** — no handlers, no buttons, no packages. Must stay unadvertised until real provider credentials exist.
- 126 EF migrations applied (latest M122–M126); additive-only policy.
- Background: outbox relay, job runner, automation scheduler, SaaS billing monitor (sandbox-gated).

## 3. Domain & data

- 82 domain source files (Clean Architecture: Domain → Application → Infrastructure → Api).
- SQL Server `DentalLabOs_Dev` is the single dev database (3 real users / 3 real orgs after 2026-11-15 scrub; test DBs dropped, recreatable via `scripts/setup-testdb.ps1` / `setup-e2e-db.ps1`).
- Reserved: Sazmanyar*/SharePoint* databases are never touched.

## 4. AI subsystem (verified live 2026-11-15)

- `AiOptions.Provider` switch: `local-deterministic` (default, safe) | `ollama` (loopback-only, no key) | `openai-compatible` (env key only).
- `OllamaAiProvider` (qwen2.5:7b, loopback-guarded), `OpenAiCompatibleAiProvider`, `LocalDeterministicAiProvider`; grounded composition with template fallback in `CopilotService`; honest engine reporting (`local-llm-grounded/ollama/...` vs `local-deterministic/rule-template-v1`).
- Copilot is scoped Q&A with sources + suggestions; it is NOT an action-taking agent (see gap G-agents).

## 5. Automation engine (verified in source + browser)

- Real allow-listed catalog (`AutomationCatalogRegistry`): 7 triggers (`manual.start`, `case.created`, `case.accepted`, `quality.ncr.created`, `document.uploaded`, `schedule.daily/weekly`), 2 actions (`notification.send`, `task.create`), 4 templates, engine `deterministic-automation-v1`, `GenerativeAi = false`.
- Editor (`AutomationBuilder`): typed nodes (trigger/condition/action/end), drag, typed connections, validation, simulation, governance (submit/approve/publish), execution history.
- NEW (uncommitted→committed this wave): blueprint visualization of the live graph + template gallery from the real catalog. No Sheets/n8n/Slack connectors exist and none are depicted.

## 6. Localization & accessibility baseline

- 4683 base keys + assistant/automation keys × 4 locales (`fa/en/ar/de`), `check:i18n` clean; RTL for fa/ar; local WOFF2 fonts.
- Non-negotiables enforced: five data states, 44px targets, visible focus, transform/opacity-only motion, no invented metrics.

## 7. Test baseline (2026-11-15)

- Backend UnitTests: **571/571 green**. IntegrationTests: **843/843 green**.
- E2E: 120 spec files; anonymous public-surface subset 46/46 green on the installed build; authenticated + full-suite re-baseline RUNNING on the isolated stack (`Test_E2E`, :5399/:5390) at time of writing.
- Known reds: ~47 stale-copy failures from the prior full run (re-baseline in progress to confirm/fix).

## 8. Gap register (input to the roadmap waves)

- G-auth-social: no OAuth providers (blocked on real credentials, not on code).
- G-agents: no autonomous/tool-using agents; copilot is Q&A-only (Program 02 / Innovation 10).
- G-workflow-visual: builder is structural (lists/typed canvas); no execution-branching beyond condition nodes, no delays/approvals-as-nodes (Program 03 / Innovation 11).
- G-learning: tips/hints exist; no Learning Center, paths, tours, or practice tenant (Section 4).
- G-task-attachments: task file upload / time tracking / help requests not wired (KNOWN-LIMITATIONS #3).
- G-totp: TOTP 2FA out of scope pending decision.
- G-email-sms: providers sandbox/dev-only; production delivery undecided.
- G-infra-3600: orphan elevated PID 3600 holds `src/.../bin/Debug` lock (killing needs admin PowerShell); Debug `dotnet run`/`dotnet ef` blocked until then; Release builds unaffected.
- G-e2e-baseline: full-suite green not yet re-established (in progress).

## 9. Inventory maintenance

Re-generate any row by re-reading its stated source. Numbers above are a snapshot, not a contract.
