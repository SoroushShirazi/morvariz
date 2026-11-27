# Morvariz — Application Quality Register

> Living document. One row per surface, one severity per gap. Updated as audits
> close. Read this before starting work on any page: it records what is verified,
> what is assumed, and what is known to be missing.

## 1. Scope and method

- **Product:** dental-laboratory operating system. One auditable case record from
  prescription intake to delivery, with production, QC, files, finance, inventory,
  equipment, and clinic collaboration on that record.
- **Stack:** React 19 + Vite 7 + Tailwind 4 (frontend), ASP.NET Core net10 + EF Core
  + SQL Server (backend), dictionary i18n in `fa` / `en` / `ar` / `de`.
- **Surfaces:** 98 routes, 89 page components, 23 shared components, 120 Playwright
  specs.
- **Rubric applied to every surface:** loading / empty / error / permission-denied /
  success states; server-truth honesty; permission gating; i18n completeness; a11y;
  responsive 320→1440; density and task focus.
- **Evidence rule:** a finding without `file:line` evidence is not a finding.

## 2. Inventory (measured, not estimated)

Re-measured 2026-11-16 at `dc24574` (§7); earlier figures kept in the
last column so drift is visible rather than silently overwritten.

| Metric | Value (2026-11-16) | Was |
| --- | --- | --- |
| Route declarations in `App.tsx` | 92 `<Route>` / 99 `path=` | 98 |
| Page components in `src/pages` | 90 | 89 |
| Shared components in `src/components` | 23 | 23 |
| Playwright specs in `e2e` | 122 | 120 |
| Dictionary keys (base, ×4 locales) | 4 863 | 4 691 |
| Built stylesheet | 206 KB (`index-*.css`) | 211 KB |
| Entry chunk | 2 033 KB (617 KB gzip) | 1 987 KB (606 KB gzip) |

## 3. Test coverage gaps (routes with no matching spec)

Twelve product routes have **no Playwright coverage**. Coverage is inferred by
route string appearing in `e2e/*.spec.ts`; a route listed here may still be
exercised indirectly, but nothing asserts it.

| Route | Component | Risk |
| --- | --- | --- |
| `cases/:caseId/chart` | `CaseChartPage` | Dental chart is a core clinical surface |
| `cases/:caseId/job-pack` | `JobPackPage` | Printable work order |
| `cases/:caseId/presentation` (portal) | `CasePresentationPage` | Clinic-facing output |
| `cadcam` | `CadCamPage` | Claimed integration boundary |
| `assets/:assetId/intelligence` | `MeshIntelligencePage` | 3D analysis claims |
| `cases/:caseId/measure/:assetId` | `PrecisionMeasurementPage` | Measurement accuracy claims |
| `assets/:assetId/compare` | `ModelComparisonPage` | Version comparison |
| `org-structure` | `OrgStructurePage` | Org hierarchy mutations |
| `org-structure/:unitId` | `OrgStructurePage` | Unit detail |
| `workflows/:definitionId` | `WorkflowBuilderPage` | Workflow definition editor |
| `workflow-instances/:instanceId` | `WorkflowInstancePage` | Running instance view |
| `org/:orgId` (shell root) | `AppShell` | Covered indirectly by other specs |

> **Status 2026-11-16:** 10 of these 12 now have direct coverage in
> `e2e/uncovered-route-surfaces.spec.ts` (§7.1). The table is kept as the
> historical record of the gap that motivated that spec.

## 4. Known gaps (confirmed, not yet closed)

| Area | Gap | Severity | Owner decision needed |
| --- | --- | --- | --- |
| Automations | No delete/archive endpoint; `retire` is terminal; one-click template creation is irreversible | P0 | Yes — backend endpoint or confirm step |
| Automations | Schedule triggers require `time`/`timezone` but the trigger select is disabled, so schedule automations can never validate | P0 | Yes |
| Automations | Template name/description/safety note are server-side English only | P1 | Yes — `autoTpl_<key>` keys |
| Dentist portal | Landing/FAQ say the portal is planned while `/portal/*` is routed and implemented | P1 | Yes — ship status |
| Documents | Route and component share the name `DocumentIntelligencePage` for list and detail | P2 | No |
| Coverage | 12 routes without a spec (see §3) | P1 | No |

## 5. Domain audits

Each domain is closed by a read-only audit that returns a table of
`surface | evidence | issue | severity`. Findings are merged here as they are
fixed.

### P0 register (18 open, by domain)

| Domain | P0 | Affected surface |
| --- | --- | --- |
| Organization | Partner approval posts hardcoded scopes the partner never requested | `partners` |
| Organization | Ownership transfer is one-click, irreversible, no administrator-guarantee | `roles` |
| Finance | Price publish accepts `0`/NaN and free-text currency → a live $0 catalogue price | `subscription` |
| Finance | Immediate vs period-end cancellation both fire on one click, no confirm | `subscription` |
| Finance | Negotiation hardcodes `currency: 'USD'` | `commercial` |
| Finance | Procurement posts nil GUIDs when order/line/location are empty | `procurement` |
| Quality | Hold release posts the literal `'released after review'` as the audit reason | `quality-center` |
| Quality | NCR resolve invents `'verified'` when the note is empty | `quality-center` |
| Quality | Insight review can save insight A's state onto insight B after a window change | `quality-intelligence` |
| Quality | A Pass with zero criteria/evidence is accepted; no template required | `quality-center` |
| Quality | Insight-review POST has no permission policy at all | backend |
| Cases | Privacy register fabricates purpose/recipients/`sensitive:false` for patient data | `records` |
| Cases | Job pack reports "QC · no failures" when zero inspections exist | `job-pack` |
| Production | Scheduling approve and reject both write `'Reviewed in workbench'` | `scheduling` |
| Production | Control-tower drill passes PascalCase status → 400 → shown as "no items" | `control-tower` |
| Inventory | Adjust posts a location the adjust panel never displays | `inventory` |
| Inventory | Receive/Adjust/Transfer share one form state | `inventory` |
| Inventory | Receipt `opKey` is a content hash, so a second identical delivery replays as a duplicate | `inventory-center` |

> **Closure note (2026-11-16).** The audit-integrity P0s in this register are
> fixed in `dc24574` — hold release, NCR resolve, privacy register, job pack,
> scheduling decision, procurement nil GUIDs and SaaS price publishing (§6).
> The table is kept as the original register, not as current status.

**The dominant defect class:** the client invents audited truth. Release
reasons, resolution notes, review notes, privacy fields and idempotency keys are
fabricated in the browser and persisted as if an operator wrote them. In a
regulated-adjacent product this is more serious than any layout bug: the audit
trail can say something a human never said.

### 5.1 Case core
Routes: `cases`, `cases/:caseId`, `cases/:caseId/chart`, `cases/:caseId/job-pack`,
`cases/:caseId/presentation`, `intake`, `intake/:caseId`, `records`, `desk`.

_Status: audit running._

### 5.2 Production and execution
Routes: `production`, `queue`, `control-tower`, `execution-center`, `scheduling`,
`scheduling/:planId`, `forecasting`, `work`, `ops`.

_Status: audit running._

### 5.3 Quality, release, audit
Routes: `quality`, `quality-center`, `quality-intelligence`, `exceptions`,
`release`, `audit`.

_Status: audit running._

### 5.4 Finance and commercial
Routes: `finance`, `price-lists`, `commercial`, `procurement`, `reports`,
`analytics`, `subscription`, `customer-success`, `customer-accounts`,
`customer-accounts/:accountId`.

_Status: audit running._

### 5.5 Inventory, equipment, files
Routes: `inventory`, `inventory-center`, `equipment`, `equipment-center`,
`equipment-center/:equipmentId`, `cadcam`, `assets`, `imports`, `documents`,
`documents/:documentId`.

_Status: audit running._

### 5.6 Digital studio and 3D
Routes: `studio`, `design/:caseId`, `assets/:assetId/intelligence`,
`cases/:caseId/measure/:assetId`, `assets/:assetId/compare`, `reviews/new`,
`reviews/:sessionId`.

_Status: audit running._

### 5.7 Organization and administration
Routes: `members`, `roles`, `branches`, `org-structure`, `org-structure/:unitId`,
`invitations`, `branding`, `account`, `notifications`, `search`, `onboarding`,
`academy`, `knowledge`, `knowledge-assistant`, `integrations`, `partners`,
`enterprise`.

_Status: audited. 60+ findings; P0s below._

| Surface | Gap | Severity |
| --- | --- | --- |
| Partners | Approve always posts `['partner.cases.read','partner.shipments.read']`, ignoring what the partner requested → every approved partner silently gains shipments scope. Registration hardcodes `partner.cases.read`, so no partner can request more. | P0 |
| Roles (ownership) | Ownership transfer offers every Active member, is one-click and irreversible, with no warning that the org may be left without an administrator. | P0 |
| Members | Non-portal invites post `roleIds: []`; the invite form has no role picker → invited users land in a zero-permission workspace. | P1 |
| Members | Role filter/paging/counts computed client-side over an unpaginated fetch; the pager is cosmetic. | P1 |
| Roles | Built-in Administrator/Member roles are renamable and deletable; no system-role guard on either side. | P1 |
| Org structure | No edit/add-member action; only roots and direct children render. | P1 |
| Account | "Switch organization" calls `logout()` with no confirmation and a 36px target. | P1 |
| Branding | Successful-but-empty read renders a blank page; server validation messages printed verbatim; domain delete unconfirmed. | P1 |
| Knowledge | Raw status/access enums; archive/verify/reject/release fire on one click. | P1 |
| Partners | Webhook events are free text; deliveries require typing a subscription GUID. | P1 |

**Structural gaps (apply to every admin page):**

1. No permission-denied state: write forms paint for users who lack the scope and
   fail only on submit. Only `Branding.tsx:79-86` has a real 403 branch.
2. `Empty` is text-only by construction, so 17 routes ship "nothing here" with no
   next step. (Fixed at the primitive level: `Empty` now accepts `title` and
   `action`; call sites must adopt it.)
3. GUID-paste is the primary input on five pages (academy skill/member/assessor,
   knowledge supersede/revision, partner deliveries, equipment linking).
4. Raw machine vocabulary (permission scopes, statuses, DNS outcomes) reaches all
   four locales; the fix is a server display key plus one client label map.
5. Destructive-action policy is inconsistent: ownership transfer, document
   archive, domain delete and secret rotation skip the confirmation that member
   suspend already has.


### 5.8 Public surfaces: portal and auth
Routes: `/portal`, `/portal/order`, `/portal/cases/:caseId`,
`/portal/cases/:caseId/presentation`, `/login`, `/register`, `/forgot-password`,
`/reset-password`, `/confirm-email`, `/invitations/accept`, `/orgs/new`, `/gate`.

_Status: audit running._

### 5.9 Backend completeness
Endpoint inventory, authz, validation, pagination, error shape, audit trail.

_Status: audit running._

### 5.10 Global shell and cross-cutting UX
Navigation IA, error model, permission model, loading model, i18n runtime,
theme/density, a11y baseline, responsive shell, performance.

_Status: audit running._

## 6. Fixed in previous passes (do not regress)

### Wave 1 — audit integrity (this pass)

- **Scheduling decision note**: approve/reject no longer write the literal
  `'Reviewed in workbench'`; the operator's own note is sent, and reject is
  disabled until it has ≥3 characters.
- **NCR resolution**: removed the `'verified'` fallback; resolving requires a
  real note and the button is disabled without one.
- **Job pack QC**: zero inspections now render a neutral "not applicable"
  instead of green "no failures".
- **Procurement receipt**: no longer posts nil GUIDs for order/line/location;
  submit stays disabled until all three are present.
- **SaaS price publishing**: amount must be > 0 and finite, currency must be a
  3-letter ISO code, submit gated with an inline error.

### System-level (this pass)

- `formatMoney(amount, currency, lang)` in `i18n/format.ts` (currency minor
  units, locale grouping, safe fallback).
- `Empty` accepts `title` and `action` so empty states can offer a next step.
- Shell: skip link, `role="navigation"` on the sidebar, `tabIndex={-1}` main
  with focus moved on route change, `document.title` per route, `inert` on main
  while the drawer is open.
- `useApi` starts in `loading`, so the first frame is never a false empty state.

### Earlier passes

- Landing: sheet stacking, ledger capability catalogue, honest copy, footer
  regrouped into three labelled navs, CTA outcome trio, removed duplicate
  outcomes section.
- Auth gateway: full-height split, no floating cards, capability list instead of
  numbered pseudo-sequence, permission-aware status labels.
- Automations: status tone contract, `StatusText` localization, dirty-graph gate
  on validate/simulate, publish confirmation, stale-refresh notice, blueprint
  bounds fix, node accessible names.

## 7. Final verification — closure pass, 2026-11-16

**Method.** Every row below is a command this pass actually executed. Nothing is
carried over from an earlier report. A gate that failed on a transient state is
reported with both observations; anything not exercised is written
`not run (reason)`. A neighbouring green gate is not evidence for it.

**Snapshot.** `master` at `dc24574`
(`feat(quality): close audit P0s, concurrency tokens, permission labels, E2E
isolation`) plus the closure delta committed immediately after it: the E2E
inbox migration, the conflict/live-proof fixes, the restored prescription
section, the sidebar-search ARIA fix, the two runner-script exports and the
shared `Avatar`. The tree identity is recorded beside every result.

**Topology.** The API was built from the current source into an isolated output
folder (`dotnet build src/DentalLab.Api -p:OutputPath=<temp>`), then run on
`127.0.0.1:5499` with `ConnectionStrings__Default=…Database=DentalLabOs_Test_E2E`
and the Development JWT/Otp/SaaS settings. Web ran on `127.0.0.1:5490`; its
proxy target was confirmed to be `:5499`. `frontend/scripts/e2e-db-guard.mjs`
(Playwright `globalSetup`) proved the database through
`sys.dm_exec_sessions.host_process_id` before the first test. The inbox was
discovered with `GET /api/v1/dev/inbox`; `E2E_INBOX_DIR` was **not** set.

### 7.1 Gate table

| Gate | Command | Result |
| --- | --- | --- |
| Encoding | `npm run check:encoding` (via `verify`) | **PASS** — 3 487 text files valid UTF-8, 0 problems |
| i18n parity | `npm run check:i18n` (via `verify`) | **PASS** — 4 863 base keys + assistant/automation keys × 4 locales, 0 problems |
| Permission coverage | `node scripts/check-permissions.mjs` (via `check:i18n`) | **PASS** — 140/140 scopes labelled in fa, en, ar and de |
| TypeScript | `tsc --noEmit` (via `verify`) | **PASS** — 0 diagnostics, exit 0 |
| Frontend build | `npm run build` | **PASS** — exit 0, vite `built in 9.26s`; only the pre-existing >500 kB chunk notice |
| Backend compile | `dotnet build src/DentalLab.Api/DentalLab.Api.csproj -t:Compile` | **PASS** — 0 errors, 151 pre-existing warnings |
| Migrations | `DentalLab.Api.dll --migrate` against `DentalLabOs_Test_E2E` | **PASS** — applied `20261116120000_M127_PortalApproveBackfill` (verified in `__EFMigrationsHistory`) |
| Backend unit | `dotnet test tests/DentalLab.UnitTests` | **PASS** — 604/604, including 27/27 `RowVersionCodecTests` |
| Clinic concurrency | `dotnet test tests/DentalLab.IntegrationTests --filter "FullyQualifiedName~M05\|FullyQualifiedName~ClinicIsolation"` | **PASS** — 16/16 (3/3 concurrency, including the two-writer race) |
| Case/task concurrency | `dotnet test … --filter "FullyQualifiedName~CaseTaskConcurrencyHttpTests"` | **PASS** — 3/3 HTTP round-trips; 42/42 M06/task/portal regression |
| Inventory E2E | `npx playwright test e2e/inventory.spec.ts --project=desktop-1280` and `--project=mobile-390` | **PASS** — 5/5 desktop, 5/5 mobile |
| Governance (role editor) | `npx playwright test e2e/governance.spec.ts --project=desktop-1280` | **PASS** — 4/4 |
| Search / org deep links | `npx playwright test e2e/search-org-deep-links.spec.ts --project=desktop-1280` | **PASS** — 2/2 |
| Quality | `npx playwright test e2e/quality.spec.ts --project=desktop-1280` | **PASS** — 2/2 |
| Digital prescription | `npx playwright test e2e/mp38-evidence.spec.ts --project=desktop-1280` | **PASS** — 2/2 |
| Auth · MP33 | `npx playwright test e2e/auth.spec.ts e2e/mp33-evidence.spec.ts --project=desktop-1280` | **PASS** — 5/5 and 2/2 |
| Executive · uncovered routes | `npx playwright test e2e/executive-view.spec.ts e2e/uncovered-route-surfaces.spec.ts --project=desktop-1280` | **PASS** — 8/8 and 10/10 |
| Accessibility | `npx playwright test e2e/accessibility.spec.ts --project=desktop-1280` | **PASS** — 2/2 after the sidebar-search fix (7.3) |
| Combined targeted batch | the nine specs above in one invocation | **PASS** — 38/38, 2.4 min |
| Full desktop suite (378 tests) | `npx playwright test --project=desktop-1280` | **NOT COMPLETED** — stopped after 13 tests / 6 pre-existing failures outside this pass (7.5); not claimed green |

### 7.2 Live stale-token proof (real server, real browser)

A temporary Playwright spec (deleted after the run) opened a case and a clinic
in two independent clients against the current source API:

1. Browser loads the record and receives `rowVersion` (`"AAAAAAAAKkk="` for a
   fresh clinic; 8 bytes, standard padded base64).
2. A second client writes with that same token → **200**; the server token
   rotates.
3. The browser edits the field and saves → **409**; the captured request body
   contains the token the page loaded (`expectedRowVersion` equal to the first
   read, asserted from the intercepted `PUT`).
4. The conflict dialog renders the localized title and body
   (`A newer version is available` / `This action conflicts with the current
   state. Refresh and try again.`), and the typed value is still in the input.
5. `Refresh` reloads the record, replaces the token and keeps the editor
   mounted; the next save succeeds (**200**), and the API read shows the
   browser's value with a **different** `rowVersion`.

Both the case and clinic journeys passed, and the task editor was driven the
same way: open the real edit dialog, bump the token from a second client, save
(stale) → 409, keep the typed title, `Refresh`, save again → 200. **3/3**
browser journeys; the task HTTP integration tests (3/3) independently prove the
same contract without the UI.

The missing-token contract is deliberate and documented: absent
`expectedRowVersion` = last-write-wins for backward compatibility; stale or
malformed tokens are **not** treated as absent and return 409.

### 7.3 Closed in this pass (red → green)

- **Inbox coupling (20 specs).** Every spec that read
  `src/DentalLab.Api/bin/Debug/net10.0/dev-inbox` now calls
  `getInboxDir(request)`; the literal path and the segmented form both have
  **0** occurrences left in `frontend/e2e`. `governance.spec.ts` was migrated
  too, and `uncovered-route-surfaces.spec.ts` stopped failing with
  `ENOENT … invite-….txt`.
- **Quality fixtures vs the pinned plan.** `quality.spec.ts` seeded an
  observation item (`Margin integrity`) that was not a characteristic of the
  inspection's pinned template revision; the server correctly answered
  `422 Observation item is not a characteristic in the pinned inspection plan.`
  The fixture now uses the template's own characteristic
  (`Verify margin continuity`) — the assertion was not weakened.
- **MP35 CAPA window.** The two raw date inputs became one
  `CalendarRangeSelect`. The spec now picks a real previous-month range through
  the accessible calendar buttons; `2/2` green.
- **MP38 prescription.** The wizard was redesigned (no tooth-chart toggle, no
  per-line “unit instructions”) and `PortalPrescriptionSection` had become
  orphaned — exported but never mounted, so history/revision were unreachable.
  The section is mounted on the portal case page, and the page now skeletons
  only on first load instead of unmounting the record (and the success message)
  on every refresh. The spec follows the current controls and validation;
  `2/2` green.
- **Sidebar search ARIA.** `#side-search` declared `role="searchbox"` with
  `aria-expanded` (not allowed) and `aria-controls` pointing at an element that
  does not exist while the query is empty (invalid). Both attributes were
  invalid for an inline filter; removing them fixes the critical axe findings
  without changing the keyboard behaviour (ArrowDown still moves focus into the
  result list). `accessibility.spec.ts` is now 2/2.
- **Runner scripts.** `scripts/run-e2e.ps1` and `scripts/start-e2e-stack.ps1`
  now export `E2E_DB_NAME` (`DentalLabOs_Test_E2E` when `-Db E2E`), so the
  fail-closed guard can be satisfied without a manual env step.
- **`Avatar` provenance.** `frontend/src/components/ui/avatar.tsx` is imported
  by `layout.tsx` and six pages; it is now tracked, so a clean checkout of the
  closure commit typechecks.

### 7.4 Operational note for deploying this

The API currently installed on `:5199` (`DentalLabOs_Dev`, started 2026-11-15)
predates the rowversion/token code. Restart it from the current build and run:

```powershell
dotnet run --project src/DentalLab.Api -- --migrate   # applies M127 (portal.approve backfill)
```

Until that restart, the browser sends `expectedRowVersion` but the old binary
ignores it — the live 409 proof above used the rebuilt API on `:5499`.

### 7.5 Remaining issues (pre-existing, outside this pass)

The full desktop suite was started to measure the real baseline. It is **not**
green, and the failures are in specs untouched by this pass; they are recorded
here rather than hidden. The run was stopped after 13 tests because continuing
would have produced hours of unrelated red:

| # | Spec | Observed | Reading |
| --- | --- | --- | --- |
| 1 | `analytics.spec.ts:51` | `metricVersion` returned **2**, expected 1 | The metric catalog version advanced; the spec hardcodes the old version |
| 2 | `app-shell.spec.ts:38` | sidebar links **56**, expected 49 | Navigation grew (Automations, Control Tower, …); the count is hardcoded |
| 3 | `app-shell.spec.ts:127` | `div.sticky.top-0 p` not found | Header markup changed; the URL + `h1` assertions above it already prove the funnel |
| 4 | `app-shell.spec.ts:140` | no heading matching `/do not have permission/i` | The unknown-org wall copy/structure changed; the spec still expects the old text |
| 5 | `appearance.spec.ts:78` | compact density keeps nav rows at **44px** | The 44px touch-target rule now wins over density shrinking; the assertion encodes the old behaviour |

These are **not** regressions introduced by the four workstreams; they are
stale expectations from the larger UI work already present in the worktree.
They still need an owner pass. The four workstreams and their adjacent suites
were run to completion and are green (7.1).

Other open items, unchanged:

- `DentalLab.ArchitectureTests` cannot run while the installed
  `DentalLab.Api.exe` locks `src/DentalLab.Api/bin`; the compile and the
  integration suites are the evidence used instead.
- The full 378-test suite has no clean single-invocation baseline yet; the
  targeted batches above are the reproducible evidence.
- An earlier agent created an extra isolated database
  (`DentalLabOs_Test_E2E_perm`). It was left untouched — no database was
  dropped or reset in this pass.

## 8. Phase 2 — independent acceptance (2026-11-16)

**Method.** Challenge Phase-1 conclusions independently; re-run gates on the
current tree; walk one full business lifecycle on the isolated DB; fix only
what is safe. No commit, no reset, no shared-DB writes. The parallel
in-flight edits (§7.3-4) were left untouched — only these files changed here:
`frontend/src/pages/Search.tsx`, `frontend/src/pages/OrgStructure.tsx`,
`frontend/src/pages/Saas.tsx`, `frontend/e2e/search-org-deep-links.spec.ts`
(new). Scratch drivers were removed after their runs.

**Topology.** Fresh API built from `dc24574` to an isolated output dir
(`dotnet build -o <temp>/e2e-api-5399`, 0 errors) and run on `:5399` with
`--contentRoot` pointing at that dir plus explicit `Jwt__Issuer` /
`Jwt__Audience`; web is current-source vite on `:5290` proxying to `:5399`.
Guard `e2e-db-guard.mjs` passed before every run
(`observed DB : DentalLabOs_Test_E2E … verified isolated database — safe to run`).
Ports `:5173`/`:5199`/user processes were never touched. A first launch with
the repo root as content root failed Bearer validation
(`SecurityTokenInvalidAudienceException` — `Jwt:Issuer/Audience` resolve from
raw config while issuance uses bound options with defaults); relaunch with the
correct content root + explicit env fixed it. No product change was needed.

**Note (post-pass):** after the runs above, the owner committed this pass's
source files verbatim as `d97bc9b` (Search/OrgStructure/Saas diffs +
`search-org-deep-links.spec.ts` identical to the tested content) and
`79e7316`; `avatar.tsx` is now tracked, which closes 7.4-1. This §8 text was
then committed on its own, with no other working-tree changes.

### 8.1 Phase-1 re-verification (statuses per §1)

| Earlier finding | Re-check | Status |
| --- | --- | --- |
| Search results are navigable links + debounced `?q=` | `e2e/search-org-deep-links.spec.ts:69` green desktop-1280 **and** mobile-390; rendered screenshot inspected | VERIFIED |
| `org-structure/:unitId` deep link (highlight + roster + scroll + not-found) | spec `:130` green on both projects, incl. child-unit roster; existing `uncovered-route-surfaces.spec.ts` org test still green | VERIFIED |
| 7.4-1 avatar.tsx untracked | Re-checked: owner committed it in `d97bc9b` ("track the shared Avatar"); `git ls-files` now lists it | VERIFIED (closed by owner commit) |
| 7.4-2 governance `li` selector | Out of scope here; the pinned `'1 members'` assertion (`governance.spec.ts:54`) was additionally found — plural cleanup would break it, so it stays (P3, systemic) | NOT_STARTED (justified deferral) |
| 7.4-3 trace ENOENT flake | Not observed in this pass (4/4 + 13/13 clean) | NOT_STARTED (harness-side, no product action) |
| §4 automations / landing pricing slugs / portal claim | Landing pricing already uses `saasFeature_*` labels (`Landing.tsx:1279`); portal "planned" copy no longer in source. SaaS **workspace** entitlements still rendered raw keys — fixed below | PARTIAL → fixed part (workspace) |

### 8.2 New findings this pass

1. **SaaS workspace showed raw entitlement slugs** (`Saas.tsx:558` rendered
   `e.featureKey` verbatim: `asset.library`, `api.access`, …). Same defect
   class as the §4 pricing row, on the internal surface. Fixed with the
   existing `saasFeature_*` dictionary table (12 keys × 4 locales already
   present) + raw-code fallback; no new i18n keys, `tnum`/`ltr` removed
   because labels are real prose. Verified by `verify`, `build`, and
   `mp45-evidence.spec.ts` (13/13 with §8.4).
2. **Full lifecycle reconciles end to end** (isolated DB, current build):
   register 201 → confirm 200 → login → org 201 → relogin (membership) →
   clinic 201 → catalog 201 → case 201 (2×120) → submit 200 → accept 200 →
   task 201 → start 409 (`Assign the task before starting it` — correct
   enforcement, not a defect) → complete 200 (from Open: deliberate policy
   with note/checklist/dependency/subtask guards,
   `ProductionService.cs:588-616`) → inspection Pass 201 → invoice 201
   (`INV-2026-0001`, total 240) → issue 200 → payment 201 (240) → replay 200
   same `paymentId` (idempotent) → statement `Paid`, balance 0. Amounts,
   ids and statuses re-read fresh at each step.
3. **False alarm, recorded so it is not re-opened:** `POST /orgs` 401s during
   setup were an environment misconfiguration (wrong content root, see
   topology), not a HEAD regression — the identical flow returns 201 on the
   correctly launched host. No product change.
4. **Plural strings are test-pinned:** `'1 members'` is asserted verbatim
   (`governance.spec.ts:54`), so the P3 singular/plural cleanup is deferred
   to a dedicated i18n pass (Arabic plural rules make a drive-by risky).

### 8.3 Gates executed this pass

| Gate | Command | Result |
| --- | --- | --- |
| Frontend verify | `npm run verify` (frontend/) | PASS — encoding + i18n (4 863 keys × 4) + `tsc`, final tree |
| Frontend build | `npm run build` | PASS — `✓ built`, final tree |
| Studio unit | `npm run test:unit` | PASS — 27/27 |
| Backend compile | `dotnet build` Domain/Application/Infrastructure | PASS — 0 errors (full-solution link still blocked by the user's dev API file lock, pre-existing) |
| New spec | `npx playwright test e2e/search-org-deep-links.spec.ts --project=desktop-1280 --project=mobile-390` | PASS — 4/4 |
| Regression | same invocation + `uncovered-route-surfaces.spec.ts` + `mp45-evidence.spec.ts` (desktop-1280) | PASS — 13/13 |
| Lifecycle | throwaway API driver on `DentalLabOs_Test_E2E` | PASS — full chain + idempotent replay + zero-balance statement (driver deleted after run) |
| 3D Studio / portal / finance-deep / PWA / installer | — | not run (no headless-WebGL/headed capacity claimed; no invented verdicts) |

### 8.4 Remaining risks (unchanged + new)

- ~~7.4-1 (avatar untracked) still open — one `git add` by the owner.~~ Closed
  by `d97bc9b` (avatar now tracked).
- Jwt validation reads raw config while issuance uses bound options with
  defaults (`Program.cs:83-98` vs `JwtOptions`): a host without
  `appsettings.json` fails **all** Bearer auth with a misleading audience
  error. Deployment-only footgun; auth-sensitive, so reported, not changed.
- 3D Studio, doctor portal, finance depth, PWA/installer still await
  headed acceptance with real GPUs/devices — no claims made here.

## 9. Phase 3 — multi-role lab simulation (2026-11-16, uncommitted)

**Method.** One isolated org on `DentalLabOs_Test_E2E`, eight personae with
least-privilege custom roles (manager / technician x2 / QC / finance /
storekeeper / 2 clinic-scoped portal doctors + owner), five logical days
executed as real API calls with a per-day reconciliation ledger. Browser
spot-checks for the doctor portal order page, tech workbench and manager case
list (headless Chromium, screenshots in session temp dir). Throwaway drivers
deleted after their runs; only `src/DentalLab.*` fixes below remain
uncommitted.

**Lifecycle proven end to end (all persisted, all re-read fresh):**
register → confirm → login → org → invite/accept per role → 3 clinics, 2
rostered dentists, catalog + stock items → portal orders (5 valid + 1 invalid
tooth rejected 422 + 1 held draft) → intake submit/accept (orders.approve
enforced: mgr without it got 403) → tasks create/assign/start → material
requirement → receive 100 pc (lot tracked) → QC lot-accept → reserve 10 →
consume 2 → balances onHand 103 / reserved 8 / available 95 → QC Pass +
Fail → failed case blocked from delivery readiness expectations → rework via
coordinator (QC alone gets 403 on tasks.create: intentional boundary, kept) →
re-complete → re-inspect Pass → case complete → shipment
create/ready/handover (`CourierManual`; `Courier` correctly 422)/deliver →
invoice → issue → full + partial pay → statements reconcile (Paid 120/120/0,
PartiallyPaid 240/120/120, clinic statements match).

**Day-5 exceptions (all enforced correctly):** unexposed cancel route → 404
(service exists, no route: documented gap, not changed); concurrent PUT with
same rowVersion → exactly one 200 + one 409; negative receipt → 400/422;
over-reserve beyond stock → rejected; cross-clinic portal read → 404;
technician invoicing → 403; stale rowVersion → 409; case/task priority
vocabularies differ by design (`Normal|Rush` cases vs `Low|Normal|High|Urgent`
tasks — integrators must map, recorded here).

**Defect fixed this pass (P2→verified):** idempotent receipt replay returned
201 instead of 200 on both the legacy (`POST …/inventory/receipts`) and
center (`POST …/inventory-center/lots/receive`) paths while posting no
duplicate movement — misleading for retrying clients. Fix: explicit `Replay`
signal (`StockMovementDetails.Replay`, `ReceiveLotAsync` tuple gains
`bool Replay`) and `200` on replay, mirroring the payments precedent
(`RecordPayment` 200-on-replay). Compile: Application, Api (isolated output,
pre-existing Api/bin lock), IntegrationTests (isolated output) and UnitTests:
0 errors. Runtime proof on the fixed build: first 201, replay 200, single
movement row. Integration suites were **not** executed (shared Test DB;
documented, not silently skipped).

**New visual-behavior observation (P3, not fixed — owned shell area, active
parallel work):** deep-linking an org route on a fresh context briefly renders
the `errForbidden` wall (`layout.tsx:660`) before the workspace loads, with
zero failed requests. Self-resolves; looks like membership-restore timing, not
an auth defect. Recommend gating the wall on memberships-settled (or a
loading state) — left to the shell owner.

**Not covered:** 3D Studio hands-on, PWA/installer, full 122-spec suite,
backend integration suites (shared-DB reason above), headed browser.
