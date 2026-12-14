# Root-cause analysis

| # | Symptom | Root cause | Fix location | Status |
| --- | --- | --- | --- | --- |
| R1 | No end-to-end workflow UX possible | No engine domain model; Automation graphs advisory-only | `Domain/Workflows/WorkflowEngine.cs`, `Workflows/Engine/*`, M124 | Fixed |
| R2 | Units/teams/positions unrepresentable | `Domain/Organization` lacked structure entities | `Domain/Organization/OrgStructure.cs`, M124 | Fixed |
| R3 | Multi-role users faceless | No `ActiveRoleId` persistence or selector | `MemberHomeLayout.ActiveRoleId`, `HomeLayoutService.SetActiveRoleAsync`, `RoleContextEndpoints`, `ShellControls` | Fixed |
| R4 | Cross-entity findability gap | No unified search contract; palette fan-out only | `Search/GlobalSearchService`, `GlobalSearchEndpoints`, `SearchPage` | Fixed |
| R5 | Onboarding untrustworthy | Totals-based 4-item checklist | `Onboarding/OnboardingService`, `OnboardingEndpoints`, `OnboardingPage` | Fixed |
| R6 | Published-version mutation risk | No version model at all | Draft/Published/Archived + clone-on-edit + pin `WorkflowVersionId` | Fixed by design |
| R7 | i18n TS1117 duplicates | New `wfTitle`/`wfTask` reused intelligence keys | Renamed to `wfeTitle`/`wfeTask` (4 locales) | Fixed |
| R8 | Shell type drift | Props extended in one call-site only | Optional `membershipId`/`roles` on `ShellControls`; `TopBar` extended | Fixed |
| R9 | Test/build blockage | Orphan `DentalLab.Api.exe` (PID 3600) locks `Api/bin` | Verified via `BaseOutputPath` publish + fresh `api-pub` run | Workaround documented |
| R10 | E2E stale copy (47 red) | Copy/markup drift pre-dating this cycle | Not touched; re-baseline scheduled | Open |
| R11 | Hero 3D tooth blank | Unrelated canvas defect, release-verification log | Not in scope; left open | Open |
| R12 | Academy Learn English-only | Lesson/tour prose hardcoded EN + badge | Full fa/en/ar/de rewrite (`LText`/`LList`), version 2 | Fixed |
| R13 | Sidebar overview mislabeled | `overview: t.governance` | Corrected to `t.overview` | Fixed |
| R14 | New pages invisible in nav | No dest/routeKeyOf for tasks/workflows | dests + mappings + registry, verified is-active | Fixed |
| R15 | Group collapse amnesia | `openGroups` memory-only | `readNavGroups`/`writeNavGroups` + tests | Fixed |
| R16 | Drawer closed on any click | Wrapper `onClick=close` caught toggles/pins/search | `onPick` on NavLinks only; controls keep drawer open | Fixed |
| R17 | Drawer opened as link wall | All 8 groups open (~60 links, 3551px) | Focused default (active group; workspace fallback) | Fixed |
| R18 | Background scrolled behind drawer | No scroll lock | `overflow:hidden` while open, restored on close | Fixed |
| R19 | Stale drawer search | Query survived close | Cleared on close | Fixed |
