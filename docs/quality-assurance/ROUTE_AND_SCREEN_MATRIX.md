# Route & Screen Matrix — full inventory with review status

> 89 `<Route>` entries in `frontend/src/App.tsx` (2026-11-15). Status per screen:
> VERIFIED = browser-tested this cycle (installed app or isolated stack);
> PRIOR = green in an earlier recorded suite; NOT_REVIEWED = untouched this cycle.
> Five-state coverage (loading/empty/error/success/denied) is asserted per screen
> in the relevant spec; gaps are filed as P2/P3 on evidence.

| Route | Screen | Desktop | Mobile | fa/ar RTL | States | Status |
|---|---|---|---|---|---|---|
| `/` → Gate; `/welcome` | Entry + marketing landing | 1280 ✓ | 390 ✓ | fa ✓ ar/en/de via locale specs | boot/loading ✓ | VERIFIED (46/46 shell+landing+theme) |
| `/login` `/register` `/forgot-password` `/reset-password` `/confirm-email` `/invitations/accept` | Auth set | 1280 ✓ | 390 ✓ | fa+en ✓ (locale specs cover 4) | touched validation ✓, 422 inline ✓ | VERIFIED (auth.spec subset in full run) |
| `/org/:orgId` home/overview/work/desk | Workspace | manual ✓ | NOT_REVIEWED | fa ✓ (spot) | NOT_REVIEWED systematically | PRIOR + spot VERIFIED |
| `/org/:orgId/copilot` | Copilot + engine pill (ollama/qwen2.5:7b live) | manual ✓ | NOT_REVIEWED | fa ✓ en ✓ | engine note ✓ | VERIFIED (browser + API live) |
| `/org/:orgId/cases*` (+chart, +job-pack) | Cases + detail + intake | partial (2 stale-selector fails under triage) | 390 ✓ (spec) | PRIOR | empty ✓ | IN_PROGRESS (full suite) |
| `/org/:orgId/automations*` | Builder + NEW blueprint view | 1280 ✓ (new spec) | 390 ✓ (new spec) | en ✓ (new spec; fa/ar/de via shared strings) | empty ✓ | VERIFIED (automation-blueprint 2/2) |
| `/org/:orgId/queue|production*|scheduling*|cadcam|execution-center|control-tower` | Production set | PRIOR | NOT_REVIEWED | PRIOR | IN_PROGRESS (suite running) |
| `/org/:orgId/quality*|records|release|control-tower` | Quality set | PRIOR | NOT_REVIEWED | PRIOR | IN_PROGRESS |
| `/org/:orgId/finance|invoices|billing|commercial|procurement|reports|analytics|customer-success|subscription` | Finance/commercial | finance-window ✓ (spot) | NOT_REVIEWED | PRIOR | IN_PROGRESS |
| `/org/:orgId/inventory*|equipment*|assets*` | Inventory/equipment | PRIOR | NOT_REVIEWED | PRIOR | IN_PROGRESS |
| `/org/:orgId/knowledge*|copilot|workflow*|tasks|search|notifications` | Knowledge/work | PRIOR | NOT_REVIEWED | PRIOR | IN_PROGRESS |
| `/org/:orgId/members|roles|invitations|branches|audit|branding|org-structure` | Org admin | PRIOR | NOT_REVIEWED | PRIOR | IN_PROGRESS |
| `/org/:orgId/studio|design|model-compare|reviews/*` | 3D/Studio | PRIOR (studio 10/10 historic) | NOT_REVIEWED (fallback asserted) | PRIOR | PRIOR |
| `/org/:orgId/academy|onboarding` | Learning entry | NOT_REVIEWED | NOT_REVIEWED | NOT_REVIEWED | NOT_REVIEWED |
| `/portal/*` (cases, order, tracking, collaboration, presentation) | Dentist portal | PRIOR | PRIOR | PRIOR | PRIOR |
| `/patient/*` | Patient shell | NOT_STARTED (design recorded in ecosystem docs) | — | — | — |

Viewports required by directive (desktop 1280/1366/1440/1600/1920; mobile 320–430 + tablet): covered where e2e asserts (1280 + 390 standard); 1366/1440/1600/1920 + tablet recorded as gaps in E2E_WORKFLOW_RESULTS when the matrix lacks them.
