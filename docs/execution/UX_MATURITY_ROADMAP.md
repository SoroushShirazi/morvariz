# Morvariz — UX Maturity Roadmap (Phases 62–70)

Statuses: Not started / In progress / Implemented / Verified / Blocked.
Evidence: `docs/execution/ux-before-62/` (before) + `docs/execution/ux-after/` (after).
No push/deploy; no prod changes.

## Phase 62 — Global navbar/sidebar/topbar — VERIFIED (committed `e518cbb`)
- Before: `docs/execution/ux-before-62/` (admin/tech × en/fa, dentist en).
  After: `docs/execution/ux-after/62-after-*` (admin en/fa, globe + appearance popovers).
- Delivered: deep-navy sidebar (own tokens, both themes, white brand tile, slim
  identity footer) + white topbar (breadcrumb + Ctrl+K + globe/palette/Aa/profile).
  Footer selects removed; prefs live in popovers incl. mobile drawer row.
  Device prefs scoped per user id (JWT `sub` suffix; scoped-wins + unscoped
  fallback; writes scoped when logged in; login/logout/restore re-resolve).
  Popover a11y: no focus move on open (drawer focus theft fixed), Escape/outside
  close, focus returns to trigger, RTL `end-0` positioning.
- Tests: desktop 45+2skip, mobile 42+1skip (app-shell incl. BUG-001 wall + fonts,
  nav-scope, command-search, workspace incl. theme-via-popover + prefs-isolation +
  drawer controls, shell, dashboard incl. BUG-002 post-fix). i18n + tsc clean.
- BUG-002 distinction: HISTORICAL = full mobile suite 216 pass + 1 fail
  (dashboard:162; outbox relay lands org.created ~T+5s, assertion at ~T+8s lost),
  desktop confirmation failed identically. POST-FIX = settled-state assertions
  (poll audit for organization.created → assert bars + Top actions): 2/2 isolated,
  green in every later leg both viewports. No app defect; test raced infra timing.

## Phase 63 — Personalization — VERIFIED (committed `b3461e3`)
- Accent: blue/teal/violet `[data-accent]` tokens (light+dark), semantic colors
  untouched, live preview via immediate apply, reset-to-blue, per-user scoped
  keys + fallback reads, login/logout/restore re-resolve. Popover radiogroup
  with arrow-key nav + aria-checked.
- Density: comfortable/standard/compact via `[data-density]` + utilities-layer
  attribute selectors (section padding, table cells, input heights, nav rows).
  Font sizes never touched; touch targets >= 40px (nav 38px compact). Reset
  restores standard + standard type.
- Jitter gate: measured zero geometry drift on scroll+hover (en+fa, 134 samples);
  removed `transform` from the global button/link transition (motion owns
  transforms). Regression test pins transition-property + zero-drift.
- Drawer popover defect (found by mobile Persian gate): trigger-anchored panels
  overflowed the narrow drawer onto the backdrop (unclickable). Fix: row-anchored
  full-width dropdown sheets in the drawer. Verified mobile + desktop.
- Persian gate: fa + teal + compact, RTL intact, no overflow (desktop + mobile),
  screenshots in `ux-after/63-*`.
- Tests: appearance.spec (accent/density/jitter) + persian-gate.spec +
  workspace prefs/drawer tests — desktop + mobile green (see commit record).

## Phase 64 — Typography — VERIFIED (committed `197682b`)
- Centralized type scale tokens (`--text-*`) consumed by base element styles
  (body/h1-h3/small/table); script-aware leading (`--leading-*`: fa/ar body
  1.85, en/de 1.6; headings/tables tuned per script). No page rewrites.
- Weights: Vazirmatn ships 400/500/700 (semibold resolves to 700 — real glyphs,
  documented); Inter has true 600; Noto Arabic 400/700. No synthetic faces added.
- Aa control confirmed as root rem-scaling (preserved as-is, per-user scoped).
- No local font-family overrides in app pages (audit: only marketing + odontogram
  Latin labels, both intentional). Icons independent of text stacks.
- Tests: `e2e/typography.spec.ts` (stacks + leading per locale incl. ar/de,
  no-Latin-tracking on fa/ar headings+eyebrow, Aa scale, .tnum LTR isolate).
  Desktop + mobile green; geometry/drawer/prefs/theme legs re-greened after the
  change (no nav instability from leading).
- Screenshots: `ux-after/64-{fa,en}-home/cases/detail`, `64-de-cases`.

## Phase 65 — Search/palette — VERIFIED (committed `2f4422e`)
- Audited: palette already had debounce/abort/grouped permission-guarded record
  search (cases/clinics/items via list endpoints), Enter-to-first, drawer path.
- Implemented: full arrow-key operation (Up/Down/Home/End move real DOM focus
  across nav + record groups; Enter activates natively; Escape closes via Dialog).
  Tasks have no free-text `q` filter server-side → not added (directive: only add
  securely searchable entities; no backend scope creep).
- Tests: new `command-search` arrow-key regression; full palette + shell suites
  green desktop (8 pass + 1 pre-existing skip) and mobile leg to follow at commit.

## Phase 66 — Notifications — BLOCKED (feasibility assessed 2026-11; no fake UI built)
- Real today (verified, E2E-covered): rule-based attention/exceptions worklists,
  leave awaiting-review strips, sampled activity trail, role-scoped dashboard
  signals, QC awaiting-inspection block. No fabricated counts anywhere.
- Available event sources: persisted audit trail (queryable per org), outbox
  relay (async dispatch), per-service domain events.
- Missing for a real center: Notification entity + additive migration (requires
  explicit owner approval per repo migration rules), write path, read API,
  inbox UI, read/unread state, dedup, retention policy; external push/email/SMS
  delivery (no provider, no credentials — only OTP dev-inbox/test/disabled senders
  exist, and those are auth-only).
- Decision: no bell badge or inbox UI until the migration is approved AND (for
  push) a provider is configured. Implementing a client-only "notification center"
  would be fake state and violate product honesty rules. Design sketch recorded
  in roadmap for when blockers lift: audit/outbox → audience rules → inbox API
  with idempotency keys → center UI with read-state + deep links + retention.

## Phase 67 — Role dashboards — VERIFIED (committed `2a2172d`)
- Backend: `GET /orgs/{id}/dashboard/case-flow?days=` (cases.read, org match,
  UTC-day buckets from immutable history, 1..90 validation, no migration, no
  row cap — the window (max 90 days × 2 action types) is bucketed in full so
  counts stay exact). Service tests: counts/window/validation/tenant
  isolation/forbidden (CaseFlowTests, incl. negative authz per §4). Full
  backend green (68+8+340).
- Frontend (`Home.tsx` only, no new routes): 9-KPI row (5 existing hooks intact +
  Blocked/Submitted/Completed drill-downs + Pending-QC `#quality` anchor jump);
  CaseFlowPanel (7/14/30d SVG chart + sr-only table + UTC-basis note);
  StagePanel (open/in-progress/blocked doughnut, counts + drill-downs, disclosed
  open-task denominator); TeamWorkloadPanel (disclosed 200-task window, admin-only);
  DeliveriesPanel (due-sorted rows with clinic + patientRef, honest deadline
  labeling). Restricted tech dashboard unchanged in contract (zero-alert rule held).
- Fixes during verification: deliveries row omitted patientRef (added); stage empty
  copy was case-worded (now `noTasks`); QC KPI query fired pre-permission (403s
  broke tech zero-alert rule) → gated on resolved perms; x-axis clip (padL).
- All dashboard.spec hooks byte-identical; desktop 14/14 + panels; mobile 32/32;
  backend 340; i18n + tsc clean.
- Screenshots: `ux-after/67-after-admin-{en,fa}`, `67-after-deliveries-{en,fa}`.

## Phase 68 — Cases — VERIFIED, no code changes required
- Audited list (URL-persisted filters/sort/page, inline creation wizard with gap
  summary, role-aware creation, empty states), detail (scroll-spy anchor nav,
  draft editing, clinical grouping), odontogram (FDI, persists) — all present,
  all E2E-pinned, fa/en/mobile screenshots clean. No P0-P2 defects found.
- Genuine gaps recorded as blocked (not bugs): case saved views need a backend
  table + migration (explicit approval required, cf. P2-1); case bulk ops need
  per-record reason semantics (business decision). No placeholder built.
- Regression: cases 21 + dental-chart + chart-navigation desktop 23/23,
  mobile 22/22. Screenshots: `ux-after/68-cases/detail-{en,fa}(-390)`.

## Phase 69 — Production — VERIFIED, no code changes required
- Audited board (4 status columns over persisted task states, card assign from
  roster, rework-kind filter in URL), queue (cases/tasks views, URL-persisted
  assignee/due/status filters, saved task-views), my-work (assigned tasks +
  cases), deadlines (unassigned/blocked/overdue/rework bottlenecks + due
  buckets), workload (per-member mix) — all present, all E2E-pinned, fa/en
  screenshots clean (board shows live Mill job in Open; queue row carries
  clinic + patientRef + Rush/Accepted; bottleneck counts honest). No P0-P2
  defects found.
- Genuine gaps recorded as blocked (not bugs): month-grid calendar needs
  scheduling-rule decisions; no drag-and-drop scheduling and no second task
  system built (deliberate — board moves are explicit server-validated
  transitions). No placeholder built.
- Regression: board + production + queue desktop 14/14, mobile 14/14.
  Screenshots: `ux-after/69-board/queue/mine/deadlines-{en,fa}-1280`.

## Phase 70 (product track) — Documents, communication & collaboration — VERIFIED
- Track note: the UX-track Phase 70 (nav remediation, VERIFIED) follows
  immediately below. Same number, different tracks — history preserved.
- Documents (no duplicate entity; uses DigitalAsset + supersedes chain + links):
  in-app preview dialog for server-sniffed png/jpeg/pdf via the existing
  authorized download endpoint (blob object URLs, revoked on close; HTML/SVG/
  office excluded by design); version lineage subtitle (`Supersedes v{n} name`);
  client-side filename filter (appears at >1 file); pending-upload filenames in
  the busy status (same P2 class as the portal fix); portal files get the same
  shared preview dialog. Shared `FilePreviewDialog` in `ui.tsx` (Dialog
  focus/Escape/backdrop behavior inherited).
- Communication (no second system): threaded case notes with reply quotes,
  kind pills (Message/Decision/Approval), clinic-visibility badges, author +
  timestamps, attachment links — all pre-existing, re-verified; task comments,
  portal notes (mine/lab attribution + replies), support tickets, timeline —
  all E2E-pinned. No notification inbox built (blocked); no fake delivery
  states; portal upload shows real pending names.
- File security re-verified: allowlist + magic-byte sniffing, 200 MB cap,
  tenant-prefixed keys, authz'd downloads (401 anon / 404 cross-org + blind),
  idempotent delete — covered by files E2E + backend FileStoreTests.
- Regression: desktop files 4 (incl. new preview/lineage/filter test) +
  portal 3 + portal-scope 1 + task-comments 2 + notes 1 + timeline 2 + desk 2
  = 15/15; mobile files 4 + portal 3 + task-comments 2 + notes 1 = 10/10;
  tsc clean; i18n +1 key ×4 (`supersedes`), `preview`/`search` reused.
  Screenshots: `ux-after/70-files-{en,fa}-1280` (preview dialog + v2 lineage).
- Blocked (unchanged): notification inbox + push (migration/provider); malware
  scanning (no AV wired — allowlist + sniffing is the enforced control);
  document review/approval workflows beyond existing design decisions (needs
  semantics); retention automation (no purge job).

## Phase 70 (UX track) — Navigation remediation (P0 directive) — VERIFIED
- P0 root cause (owner-reported sidebar bugs): `.sidebar-link:hover` carried a
  pre-Phase-62 `translateX(±1px)` nudge. Every non-active link twitched on
  pointer enter/leave (measured ±1px on painted box, en + fa) while layout
  position stayed fixed — the Phase 63 offsetTop gate was blind to it. Removed;
  hover feedback remains the sidebar background wash. Regression test pins the
  painted box on hover (fails 1px on old CSS, green on fixed).
- P1: mobile drawer close dropped keyboard focus to `<body>`. Focus now
  returns to the More trigger (open→closed transition only, never on mount).
  Existing drawer test extended with `toBeFocused` assertion.
- Probe evidence (temp specs, deleted after run): all 24 sidebar destinations
  navigate with matching h1 in en + fa; back/forward/refresh on nested routes;
  density compact/comfortable keeps 24 links; RTL geometry mirrors; drawer
  open/pick/Escape + bottom nav + Tab-to-nav all pass; German labels fit w-64
  (longest `Release und Support` wraps cleanly, no truncation anywhere).
  Zero pageerrors throughout.
- Regression: app-shell desktop 4/4 (incl. new pixel-geometry test, proven to
  fail on pre-fix CSS); mobile app-shell + workspace + appearance +
  persian-gate 20/20; tsc clean.
- N/A by design (not built): sidebar collapse/expand and nested menus do not
  exist; flat grouped nav is the approved pattern. No drag-and-drop anywhere.

## Phase 71 — Reports + list density — VERIFIED
- Reports page audited: server-computed counts with drill-downs, attention
  band, clinic statement (cap-500 disclosed, CSV with BOM + formula guard),
  stock report — all present, E2E-pinned; no changes needed.
- Page-size control (P3 backlog) on all five list pagers (Cases, Queue cases,
  Queue tasks, Clinics, Desk): 10/25/50/100 via `size` URL param (default 25,
  persists + reload-safe), end-of-list gate now `page * size >= total`.
  Shared `parsePageSize`/`PAGE_SIZES` in `ui.tsx`; +1 i18n key ×4 (`pageSize`).
  Regression: desktop cases 23 (incl. new 25-exact + size-50 tests) + queue 5 +
  crm 3 + desk 2 + portal 4 (incl. new MB-unit test) + reports 2 + workspace 12
  = 51/51; mobile same set 51/51; tsc clean.
- Small fixes: stock CSV export disabled while loading/empty (`Reports.tsx`);
  portal `formatKB` now B/KB/MB tiers (was KB-only).
- Screenshots: `ux-after/71-pager-{en,fa}-1280` (size select in pager, RTL).
- Infrastructure note (honest): mid-phase HMR served a stale Cases bundle —
  root-caused by fetching served source (missing `PAGE_SIZES`), dev server
  restarted clean + vite cache cleared, bundle re-verified before green runs.
  No test result from the stale window is reported as valid.

## Phase 72 — Reliability evidence: tablets, backup, dependencies — VERIFIED
- Tablet viewports (P3 backlog): 768×1024 + 1024×768 across home/cases/queue/
  production/reports (en+fa) — zero horizontal overflow, sidebar (not bottom
  nav) visible with all destinations, h1 present on every route, zero
  pageerrors. Temp probe deleted after run. Screenshots:
  `ux-after/72-tablet-{en,fa}-768`.
- Backup drill (first evidence ever): `BACKUP DATABASE [DentalLabOs_Dev] ...
  WITH INIT, CHECKSUM` → 29,130 pages OK; `RESTORE VERIFYONLY` → "backup set
  valid"; scratch file deleted. Non-destructive (dev DB only, verify-only, no
  restore executed). Full restore drill remains future work.
- Dependency audit: `dotnet list package --vulnerable --include-transitive`
  → 0 vulnerabilities all 7 projects; `npm audit --omit=dev` (frontend) → 0
  vulnerabilities. No new dependencies added.

## Phase 73 — Arabic RTL depth — VERIFIED
- P3 backlog: home/cases/queue/production/reports in Arabic — `dir=rtl`,
  zero horizontal overflow, all headings render, sidebar + bottom nav
  localized and mirrored, zero pageerrors. Temp probe deleted after run.
  Screenshots: `ux-after/73-ar-cases-1280`, `73-ar-queue-390`.

## Phase 74 — Automated accessibility (axe-core) + contrast remediation — VERIFIED
- Adopted `@axe-core/playwright@4.14.0` (devDependency, no prod impact); new `e2e/accessibility.spec.ts` pins zero serious/critical violations (wcag2a+2aa) on login + home/cases/queue/production (en+fa). Immediately paid off:
- P1 BUG-107 (found by the new gate): `--ink-3` failed contrast on main surfaces (2.70:1 light, 4.17:1 dark vs 4.5 floor). Retuned to `#5f6f81` (5.15/4.62 on surface/tint) and `#7e93ad` (5.7+ on all dark surfaces), hierarchy vs `--ink-2` preserved. Login suite went green.
- P1 BUG-108 (found by the new gate): sidebar small text still failed after retune — root cause was a cascade-layer inversion: unlayered `.st-faint`/`.eyebrow` beat the layered `.shell-side` overrides, rendering sidebar metadata in the main faint tone (3.38:1 on navy). Moved the four shell text-color overrides out of `@layer` with an explanatory comment.
- P1 BUG-109 (found by the new dark loop): primary buttons pair `text-white`
  with `bg accent` — in dark theme the accent is luminous (`#6ea8f2`), failing
  contrast. New `--on-accent` (`#ffffff` light / `#0b1526` dark) and `--on-err`
  tokens applied to Button, ConfirmDialog, the unknown-org wall link, and the
  intake step pill; danger buttons use `--on-err`. Hover states verified
  (`accent-ink` + `--on-accent` passes both themes).
- P1 BUG-110: same latent pattern on `--err` buttons (white on `#e57a85`
  ≈ 2.8:1 in dark) — fixed preemptively with `--on-err` (6.4:1).
- Regression: accessibility desktop 2/2 + mobile 2/2 (light + dark, en + fa);
  app-shell + appearance + persian-gate + workspace mobile 11/11 and desktop
  20/20 (token change is palette-wide, so visual suites re-ran); tsc clean.
  Screenshot: `ux-after/74-contrast-en-1280`. German evidence `73-de-queue`
  committed alongside (captured during Phase 73 verification).

## Phase 76 — Release page tidy-up — VERIFIED
- Extracted shared `MigrationRow` (applied + pending lists shared 90% markup);
  Copy buttons no longer self-disable after copy and announce via `aria-live`.
- Owner follow-up (lighter list): rows no longer render GUID-dense timestamps
  or per-row index badges — `shortMigrationName` strips the `YYYYMMDDHHMMSS_`
  prefix for display (full id kept in `title` + Copy output); single-line slim
  rows; pending styling retained. Caught-by-test fix included: `truncate`
  directly on the flex-item `li` collapsed rows to padding height (the crush
  test failed honestly); truncation moved to an inner `block` span.
- No copy, contract, or behavior changed (buttons, counts, empty states intact).
- Regression: release.spec desktop 4/4 + mobile 4/4; tsc clean.
  Screenshots: `ux-after/76-release-{en,fa}-1280`.

## Phase 295 — Permission groups: role member counts — VERIFIED
- Directory gap (directive §9.3): role cards showed permissions but not
  membership. `RoleDetails` gains `MemberCount`, filled by a single grouped
  `CountGrantsByOrgAsync` query (org-scoped via role join; `IgnoreQueryFilters`
  required on `OrgRoles` — the tenant filter is empty outside request middleware
  and silently zeroed the first correlated-subquery attempt; caught by the new
  test, fixed with an explicit join). Additive response field, no migration.
- Frontend: `Role.memberCount` + `roleMembers` ×4 locales (`{count} members` /
  `{count} عضو` / `{count} أعضاء` / `{count} Mitglieder`), `.tnum` line under
  each role name. E2E asserts Administrator `1 members` + renamed Member
  `0 members` on a fresh org.
- Regression: unit 68 + arch 8; integration 341/341 (incl. new
  `List_Includes_Member_Counts_Per_Role_With_Isolation`: seeded grants,
  grant/reactivity, cross-org isolation with zero-reporting, forbidden list);
  governance desktop 4/4 + mobile 4/4; tsc clean. Screenshots:
  `ux-after/70-roles-{en,fa}-1280`.
- Deferred with reason: per-permission human descriptions (105 × 4) need native
  terminology review to avoid machine-style wording; raw permission strings
  remain the honest fallback. Access preview already exists (members
  effective-permissions attribution, E2E-pinned).

## Phase 75 — Full-suite green + stale-spec repair — VERIFIED
- Full desktop suite: 238 passed, 6 pre-existing conditional skips, 0 failed
  (244 total). Full mobile suite: chunked after an environment reap killed the
  runner mid-pass (infrastructure, not app); chunk A 87 + chunk B 147 passed,
  0 failed on re-run (account.spec fix verified both viewports).
- P1 test-debt BUG-110 (found by the full run): `display/errors-i18n/locale`
  specs still targeted the pre-Phase-62 sidebar footer selects (removed when
  prefs moved to topbar popovers + mobile drawer sheets) — 3 failures on an
  otherwise-green tree. Rewritten to the real controls (globe/Aa popovers,
  drawer sheets, tab clicks, per-user scoped-key assertions); the scoped-key
  assertions additionally caught a wrong unscoped-`dl.font`/`dl.tz` expectation.
  Desktop 13/13 + mobile 13/13.
- P2 test fix: `account.spec` matched the hidden desktop sidebar twin on mobile;
  scoped to `<main>` (verified both viewports).
- Backend 417/417 stands (no backend files touched since). tsc clean.
