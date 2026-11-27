# Ecosystem Progress — 2026-11-15 (evening snapshot)

## Done today (ecosystem track)

- Wave 0 inventory: FEATURE_INVENTORY.md (89 routes, 67 endpoint files, ~905 mappings, 82 domain files, 126 migrations, 571+843 backend tests green, 120 e2e specs).
- Requirement registry reconciled across all three master prompts (this folder: UNIFIED_REQUIREMENTS.md).
- Domain boundaries + data relationships + auth matrix + event catalog + API contracts + security matrix + test plan + unified architecture written from verified sources.
- Confirmed by fresh specialist sweeps: NO patient entity exists (opaque Case.PatientRef only); customer == clinic; no appointments/consents/family domain; notifications in-app only; email/SMS sandbox-only; portal pattern is the reuse model (do NOT branch PortalShell).

## Running now

- Full e2e re-baseline on isolated stack (desktop-1280 in flight; mobile to follow).
- 5 analysis subagents: 3 reported (patient domain: NO patient entity — Case.PatientRef opaque only; portal shell = reuse model; notifications in-app only, no patient channels).

## Triaged real bugs (fix AFTER suite lands — code freeze in effect)

- P1 PrecisionMeasurement dead links (3×): links to `/org/:orgId/cases/:id/design` which does not exist (correct: `/org/:orgId/design/:caseId`). Fix all three + verify navigation in browser.
- P1 `destPath('controlTower'|'orgStructure')` yields unregistered URLs (`/controlTower`, `/orgStructure`); Home recents render dead links. Fix mapping + extend navMeta.test coverage.
- VERIFY `Login.tsx:636` `next` handling vs `safeNext` (open-redirect shaped); harden if needed.
- All new work uncommitted (rule); suite + fixes commit together after green.
- 5 analysis subagents (patient domain ✓, frontend ✓, notifications ✓, portal ⏳, auth ⏳).

## Next (gated on suite landing)

1. Triage reds (app-bug vs stale-spec) → fix → rerun affected → drop Test_E2E → commit evidence.
2. Start P1.AUTH.01 (session-expired UX) + P2.LEARN.01 design; first patient-slice design (identity+link) after Wave 1 green.
3. Weekly free-LLM report #2 due ~2026-11-22.

## Risks / watch items

- Suite runtime dominates the loop (~1h+ per full pass); keep changes batched.
- PID 3600 still needs an admin kill for `dotnet run` Debug flows.
- No commitment made to any feature date beyond Sprint 1 until the re-baseline lands.

## 2026-11-17 — 15-agent reality-check wave deployed + installed-app telemetry

- HEAD `a44527d` (quality phase committed); 19 uncommitted entries (inventory replay-idempotency + fail-closed JWT key + test tweak + docs + 2 new e2e specs + marketing/). Those 12 product files are HANDS-OFF for all agents.
- Installed :5199 is DOWN (its run completed with the metrics dump below); isolated :5399 UP (build a44527d, committed tree). Dev :5173 server up for source-tree checks.
- Installed-app production telemetry 2026-11-15→17 (real Dev-DB traffic, read-only evidence):
  - `POST /auth/refresh` → 500 ×2 (~0.57s). Expected 401 on reuse/expiry, never 500 — flagged to Agent 07 as suspected refresh-path defect.
  - `POST /orgs/{id}/inventory/receipts` + `/reservations` → 403 ×5 each. If the UI offers these actions to roles the backend forbids, that is a P1 UX/authZ inconsistency — flagged to Agent 13 (determine from permission catalog + UI gating, do not change permissions).
  - Several 499s labeled `error.type: 500` (effective-permissions, notifications, inventory/movements). 499 = client-cancelled; labeling cancellations as 500 errors pollutes error telemetry — flagged to Agent 07 as suspected logging defect.
  - `GET /files/{id}/content`, clinic detail sub-routes, price-lists, inventory-center overview: healthy 200s with sane latency bands.
- 15 agents deployed with exclusive file ownership (Agent 01 owns the tracker + matrix; all builders/spec-fixers/verifier as briefed). Browser tools unavailable in this runtime — visual verification runs via headless Playwright + screenshots read from disk; state this limitation in the final report, do not claim headed inspection.
- Next: collect agent reports → central targeted Playwright reruns on fresh isolated stack → full gate → report.

## 2026-11-19 — lead verification loop (browser tools restored, 14/15 agents errored on provider model availability)

- Browser re-verified (dev :5173, current tree): `/login` renders warm greeting + email/mobile/code tabs + labeled inputs; code-tab panel copy correct; zero console errors. Screenshot captured (tab pill "Sign in with mobile" wraps to 2 lines vs 1-line siblings — recorded as P3 visual nit, not fixed per priority rules).
- `npm run verify` green (4904 base keys, 140 permission scopes ×4 locales, tsc clean). Backend Release build green (1 unrelated warning delta from others' uncommitted Program.cs/inventory work — not mine; Application project itself 0 warnings).
- P1 fix implemented: `AuthService.RefreshAsync` now fails closed (uniform 401) on ANY infrastructure failure between revocation and issue (deadlock victim, connection drop, concurrently-removed membership), not just the concurrency race. Previously such failures escaped as 500s (matches installed-app telemetry: 2× 500 on POST /auth/refresh). Revocation is never persisted on the failure path, so client retry with the same token stays valid. Evidence: M04IdentityTests 17/17 green (existing suspend/reuse/race assertions intact).
- Agent wave status: 01 tracker done; 03 retried once (pending); 02,04-15 errored with provider-side "model not available in your country" (not prompt-fixable from here). Proceeding as orchestrator+implementer; wave will be re-driven per-area if availability returns.

## Execution checkpoint — 2026-11-15 (continuous-improvement directive received)

- Current task: let desktop-1280 baseline finish (41 ok / 18 fail / 1 skip at test ~56); code freeze holds so the baseline stays valid.
- Completed: git + services + migration inventory reconciled (HEAD 78bd669, M126 latest, isolated API :5399 + web :5390 healthy, installed :5199 untouched, squatter :5299/PID 3600 still present); 10 read-only discovery agents running; failing-test list triaged to cases/command-search/crm/delivery clusters (many 1.0m timeouts — app-bug vs stale-spec vs seed/env TBD after landing).
- In progress: full e2e re-baseline; 10 discovery sweeps (capability, frontend/design, API auth, data, security, observability, integrations, dead-links, AI/workflow, QA coverage).
- Blockers: X-ENV3600 (elevated kill needed); X-GIT (no commit/push without approval); suite-gate blocks all product-code edits.
- Test results: partial desktop run only — 41 pass, 18 fail (cases ×9, command-search ×5, crm ×2, delivery ×1, chart-nav ×1), 1 skip; no green claim made.
- Known defects (fix AFTER landing): PrecisionMeasurement 3× dead design links; destPath controlTower/orgStructure bad slugs; Login `next` hardening to verify; auth-audit notes (otp/link gate, SaaS platform operator-plane, ValidationFilter gaps, ProviderTimeoutSeconds dead option).
- Files changed: docs/execution/ecosystem/PROGRESS_REPORT.md only (this checkpoint). Zero product-code changes.
- Next: suite landing → classify every red → batch P1 dead-link/login fixes → backend verify + frontend verify + check:i18n → rerun affected specs → drop Test_E2E → single commit only with explicit approval.

## QA coverage audit — 2026-11-15 (ses_e2042fe4dffecaERD7MFkF4uZe, read-only)

- Backend: 193 test files (37 unit + 145 integration + 2 architecture + 1 drill); src scale Domain 82 / Application 306 / Infrastructure 328 / Api 129. Infrastructure has no dedicated unit project (integration-via-Test-DB only).
- Frontend: 120 e2e specs on disk but `scripts/run-e2e.ps1` gates only 46; ~30 mp*-evidence + performance/responsive/accessibility/app-shell/analytics/automation-blueprint/knowledge/partner/saas and others excluded by design. `npm run verify` = encoding + i18n + typecheck only (no unit/e2e); `test:unit` runs 1 file (`src/studio/geometry.test.ts`), 8 other `*.test.ts` orphaned.
- Implication for the gate: the running desktop-1280 baseline covers the 46-spec gate, not the full 120. Full-repo claim needs the excluded set triaged separately after landing.
- Suite progress at record time: tests 59–61 green (dental-chart, design ×2); earlier fails still cluster in cases/command-search/crm/delivery.

## AI + workflow audit — 2026-11-15 (ses_e2042fe4fffee0zXNtHUaFFXN1, read-only)

- Providers: `local-deterministic` default; `ollama` loopback-only, `openai-compatible` env-key-only; singletons in DependencyInjection; no retry/Polly; timeouts clamped 15–600s; `ProviderTimeoutSeconds=15` declared but unconsumed.
- Copilot: one context + one intent + one allowlisted tool; 15 permission-gated tools; question ≤500 chars; facts/sources capped; SafeRoute org-scoped; validator fail → Unexpected; audit metadata only; LLM rewrite opt-in only, re-validated, fallback to template.
- Automation: deterministic engine v1, 7 triggers / 2 actions / 4 templates; DAG ≤30 nodes/60 edges; branches yes; approvals at governance level; manual retry only (blocked after side-effect); no delays; idempotency keys + chain-depth 3.
- Workflows: intelligence read-only with sample floors and coverage states; engine authoring vs runtime split; Copilot binds fixed 30-day overview only.
- Explicitly NOT supported: no autonomous approvals/QC/completion, no model routing, no SQL/shell/HTTP, no invented numbers, no generative automation, no AI billing beyond char counts.
- Fix queue add: `AiAutomationAdvisor` copy is stale (claims no engine) — update wording after suite lands.

## Frontend + design audit — 2026-11-15 (ses_e20431c38ffdPreSC9HtB11IT3, read-only)

- Routes/shell/tokens/i18n structurally sound: ~70 lazy org routes, single NAV registry, token source `index.css`, `LANGS=[fa,en,ar,de]` with compile-time key parity, five audited pages all have loading/empty/error states (only Copilot has dedicated permission copy).
- Violations queued (post-suite): sidebar `transition-[width]`; sticky `backdrop-blur-md` heads/bars + hover lift cards; raw durations/easings + `duration-500` bars; `uppercase/tracking-*` on translated labels; physical `left/pl/pr` in landing/decorative + `Clinics.tsx:70` chip; touch targets below 44px in Intake/Clinics/dense nav; skeletons on `animate-pulse` instead of token shimmer.
- No invented metrics; demo labeling by convention; reduced-motion respected in shell.

## Data-layer audit — 2026-11-15 (ses_e20431bbeffe6l2ni6C3aC2oIH, read-only)

- Single `OperationsDbContext` (Identity, ~200 DbSets, fail-closed tenant query filters); 40 entity configs; 93 migration versions / 185 files (M03 → M126), additive only.
- Soft-delete only on `DigitalAsset` (service-level guard, no query filter); `Archived` is status-enum elsewhere; audit history append-only (OutboxAuditWriter + idempotent handler); retention metadata only (`RetentionPolicy`, 90-day webhook retention) — no purge/erase/archive job exists.
- Files: streaming SHA-256, allowlist + magic-byte sniff, opaque tenant/date keys, traversal/cross-tenant guards; version chains + hash dedupe.
- Import: catalog-item only, duplicate rows skipped; export: manifest-tracked, explicitly non-destructive; duplicates via unique indexes + service Conflict guards.
- Fix queue: no data-layer code change now; retention enforcement is an owner-policy decision (deferred with reason).

## Observability + resilience audit — 2026-11-15 (ses_e20431bb3ffeizlkzlqsYvYj6l, read-only)

- Exists: Serilog structured logs + CorrelationId middleware (GUID, echoed, in problem+json/audit/frontend); health live/ready + anonymous `/api/v1/info` + perm-gated ops/health (DB/migrations/queues/storage/recent failures); OTel counters (outbox/jobs, console dev-only); poll-loop background workers (outbox/jobs/automation-scheduler/webhooks/reports/tracking/billing); webhook delivery states + replay; workflow/case/portal histories; local error aggregation; manual backup/restore scripts with VERIFYONLY + restore-verify drill record.
- Missing by design/decision: no OTLP/Prometheus/metrics endpoint/latency histograms; no alerting/on-call/Sentry; no scheduled backups, no filestore backup, no PITR; production telemetry invisible; no field redactor (caller discipline).
- Fix queue: none now — all missing items need owner decisions (staging host, vault, scheduler, alerting); honest `Backup:(unverified,none)` stays until then.
- Suite note: test 67 `errors-i18n` fa-direction FAILS while en/ar pass (68–69 ok) — real fa-specific bug candidate for post-landing triage.

## Capability map — 2026-11-15 (ses_e20431c38ffeKrLLGIgZYyWE0K, read-only)

- Frontend ~75 routes, backend ~905 Map* across 60+ endpoint files, domain ~85 files, application services per-domain complete.
- Verdict: cases/production/quality/finance/inventory/equipment/CRM/scheduling/portal/knowledge/automation-workflows/analytics/integrations/governance ALL EXISTS-complete; no missing major domain.
- No duplicate patient store (no Patient entity; case-attached representation only). Overlaps (not duplicates): 3 orchestration runtimes (workflow-engine vs automation vs scheduling-engine); notification (in-app vs portal feed vs outbox); documents (binary assets vs doc-intelligence vs knowledge docs).

## Security + privacy audit — 2026-11-15 (ses_e20431bbcffepxMqdu2HClCuIQ, read-only)

- Strong: refresh in HttpOnly + CSRF; OTP salted single-use; JWT 15m + TokenVersion; anti-escalation + portal ceiling; fail-closed tenant filters; file auth per-action + blind 404; secrets clean (env-only, hash-only, no prod secrets in repo); AI boundaries permission-gated + SafeRoute.
- Hardening queue (post-suite): Program.cs zero-key fallback → throw instead of padding; keep IgnoreQueryFilters review-ban; confirm edge/WAF throttle if internet-exposed; pre-org audit events need explicit IgnoreQueryFilters path; prod must stay local-deterministic/loopback or cover external LLM with DPA; default DevTools:Enabled to false so prod safety never hinges on env alone.
- Suite note: errors-i18n de/offline failing (70, 72) alongside fa (67) — en/ar pass; points at locale-specific error-path bug, not infra.

## API auth + validation audit — 2026-11-15 (ses_e20431c34ffewCZSeWdkm9fFpP, read-only)

- Auth: group `RequireAuthorization` everywhere except intentional anonymous (auth flows, dev-only, invitation accept-by-token, PartnerV1 API-key+scope, SaaS billing HMAC webhook, public `/api/v1/info`). No public-by-accident endpoint found; every `/{orgId}` route compares `ctx.OrgId`.
- Flags (post-suite): `POST /auth/otp/link` needs `RequireAuthorization` for consistency; SaaS platform plane is group-auth-only (confirm operator gate in service); non-orgId ID routes rely on service blind-404 (by design, keep review-ban).
- Validation gaps: systematic missing `ValidationFilter` on body-bearing POST/PUT/PATCH — automation (0/12), intake (0/8), org-structure (0/8), workflows (0/16), reviews (0/12), scheduling (0/8), precision (0/8), forecasting/scenario, design PUT/POST, mesh/model/studio, doc-intel, copilot ask/feedback, portal feedback/visibility, case lines, SaaS/platform DTOs. Clean files (all DTO posts filtered): case (except lines), commercial, CRM, customer, finance, shipment, inventory/equipment/enterprise/integration/procurement/quality/knowledge/branding/asset/portal.
- Rate limiting only on auth/dev/invite-accept/partner; no antiforgery tokens (cookie mutations use manual ValidateRequestAsync; bearer JSON consistent).

## Dead-links + buttons audit — 2026-11-15 (ses_e20431b8affeTIKq6vfyLxe1Mv, read-only)

- Nav gaps (route exists, no shell entry, direct-URL only): `branding`, `onboarding`, `search`, `customer-success` (latter only via one Analytics link). `destPath()` also omits branding/commercial from recents.
- Dead pages (exported, zero importers, no route): `CaseTrackingPreview`, `PortalUpdates`, `PortalTrackingPanel`, `PortalPrescriptionSection`, `PortalCollaborationSection`.
- Links: no confirmed broken literal target; earlier PrecisionMeasurement `cases/:id/design` + `destPath` controlTower/orgStructure findings stand from the other sweep (not contradicted here). Suspect: KnowledgeAssistant server-provided routes without same-org guard; JobPack empty `moveItem` deep link; Design `#` tab-link intentional.
- Buttons: none handler-less (54 single-line + ~150 Button + ~35 multi-line spot-read all carry handlers).

## Integration + enterprise audit — 2026-11-15 (ses_e20431bb1ffeoatpSbO3JIIqUd, read-only)

- Public API: flat `v1` route prefix only, no v2/deprecation; `/api/v1/info` + `/health/live|ready` real; dev confirmation dev-only.
- PartnerV1: API-key (dlp_, hash-only, scope-per-request, blind cross-org) narrow surface — clinics/cases/handoffs/shipments/catalog/invoices reads + shipment-tracking callback; no admin scope.
- Webhooks: 5-event catalog, HMAC-signed, SSRF-guarded (public https only; loopback test-only simulated); inbound restricted to SaaS billing HMAC webhook + authenticated partner callback.
- Connectors: only FileBased (local manifest) + TestAdapter (SIMULATED); CAD/CAM/DICOM/live-device explicitly blocked, not faked.
- Enterprise: org+branches + member branch pin + BranchScope; multi-branch transfers/workcells/locations/agreements real; OrgStructure descriptive only, never authZ.
- SaaS: tenant-scoped provision/suspend/reactivate + subscriptions/entitlements/usage; exports manifest-only; sandbox billing (HMAC webhook, trial/grace/dunning); operator plane real.
- Onboarding/invites: checklist computed from stores; 7-day TTL invites; support tickets real lifecycle; knowledge real; academy split (learn = frontend-static localStorage, rest backed by Workforce).
- Exports capped: audit CSV 2000 rows; reports CSV-only; data-requests intake+list only.
- Do NOT invent: no OAuth/OIDC IdP, no Stripe/Adyen/SAP/DICOM/CAD connectors, no help-center API, no full-org dump.

## Baseline landed + P1 fix batch #1 — 2026-11-15 (implementation)

- Baseline (isolated stack :5399/:5390, Test_E2E, tag full1): desktop-1280 → 166 passed / 53 failed / 5 skipped (32.2m); mobile-390 → 167 passed / 48 failed / 9 skipped (31.0m). Both projects EXIT:1. Fail clusters: cases ×9, command-search ×5, queue ×3–4, workspace ×3–4, ux-hardening ×4–5, errors-i18n fa/de/offline (en/ar pass), plus delivery/desk/files/finance/forecast/governance/inventory/leave/locale/onboarding/otp/procurement/production/release/studio singles. Many 1.0m timeouts (seed/env shape TBD) + fast real-bug candidates (governance ownership 500ms, leave 400–600ms, suspend 356–403ms, onboarding 2.2s, procurement 2.8–3.3s).
- Fix batch #1 (code freeze lifted at landing):
  - `frontend/src/pages/PrecisionMeasurement.tsx:678,683` — dead `/org/:orgId/cases/:caseId/design` → `/org/:orgId/design/:caseId` (matches registered `design/:caseId`, App.tsx:307).
  - `frontend/src/components/navMeta.ts:102-103` — `destPath('controlTower')` → `/control-tower`, `destPath('orgStructure')` → `/org-structure` (matches App.tsx:254,319); `navMeta.test.ts` extended with both kebab cases.
  - `src/DentalLab.Api/Endpoints/AuthEndpoints.cs:173` — `POST /auth/otp/link` gains `.RequireAuthorization()` (same pattern as change-password:185).
  - `Login.tsx:636` `next` handling VERIFIED safe (`safeNext` blocks non-`/` and `//`; open-redirect closed) — no change.
- Evidence: `npm run verify` green (encoding + i18n 4683 keys ×4 + tsc); `navMeta.test.ts` 10/10; `dotnet build Api Release` 0 warn/0 err (after isolated-stack stop freed the bin lock); `dotnet test UnitTests Release` 571/571.
- Fix batch #2 (stale-spec, test-only, zero product risk): root-caused the fast-fail cluster — specs hardcoded `src/DentalLab.Api/bin/Debug/net10.0/dev-inbox` while the isolated stack runs Release binaries, so every `inboxToken` read died with ENOENT (e.g. governance ownership 514ms). `governance/leave/otp/production/ux-hardening` specs now honor `E2E_INBOX_DIR` with Debug fallback (same pattern as `helpers.ts`/`auth.spec.ts`). Expected to clear: governance ownership, leave ×3, otp fa journey, production ×2 (skill-gating TBD), ux-hardening suspend/invite/skills. Verify green; targeted rerun on a fresh isolated stack is next.
- Harness lessons (recorded 2026-11-15): (a) isolated stacks MUST start via `scripts/start-e2e-stack.ps1` (`dotnet run`, project content-root) — a bare `dotnet <dll>` from the repo root misses project `appsettings*.json` (Jwt Issuer/Audience) and every authenticated endpoint 401s; (b) the vite proxy target is baked from `E2E_API_URL` at vite start — restart vite after changing the API port or UI logins hit the wrong DB.
- Rerun evidence (fresh Test_E2E, :5399/:5390): governance ownership PASS (4.5s); leave 4/4 PASS (incl. :200 after confirming Cancel opens a ConfirmDialog — stale-spec fixed in `leave.spec.ts:246-247`); otp full journey PASS; production :49 PASS (Queue sr-only checkbox label vs link text — spec now asserts the link role, product a11y unchanged); production :226 skill-gating PASS. So the inbox fix cleared the whole fast-fail cluster.
- REAL BUG fixed — member reactivate 500 (P1): `PATCH /memberships/{id}/reactivate` threw `ArgumentNullException` in `SaasQuotaService.GuardAsync` (non-generic overload built `Result<object?>.Ok(null)`; `Result<T>.Ok` rejects null). One-line fix with non-null sentinel (`SaasQuotaService.cs:150-157`); only caller is `MembershipService.ReactivateAsync`. Suspended members could never be reactivated — data-integrity class. Rerun: suspend/reactivate spec PASS (4.2s). No unit harness exists for quota ports; the e2e suspend→reactivate spec is the regression guard (failed before, passes after).
- Fix batch #3 (spec-side, root-caused per failure with evidence):
  - `queue.spec` Operations `getByLabel` → section+heading scoping (`Section` renders no aria-label; matches repo convention); dashboard pending/failure specs PASS.
  - `production.spec:105` queue link text → `getByRole('link', name)` (checkbox sr-only label duplicates the title text; product a11y pattern stands): Journey P PASS; skill-gating PASS (was inbox-caused).
  - `procurement.spec` Qty → anchored `/^(Qty|تعداد)$/` (stepper buttons "Qty -1/+1" triple-match); request/order `li` → `tr` (tables, not lists): Journey P + cross-org + supplier-edit PASS 3/3.
  - `onboarding.spec` clinic name → `/^(Clinic|کلینیک)$/` (pin-button "Pin module: Clinics" substring collision); dentist name scoped to Dentists section (contacts form reuses "Full name"): 2/2 PASS.
  - `ux-hardening` catalog price → `dd:has(EUR)` contains 99 + unit dd (pill design splits amount/currency); price-list validity → CalendarRangeSelect day-button clicks (visual calendar replaced raw date inputs); pin-label collisions → exact match; PillSelect `label` locators → `getByLabel` (aria-label, no `<label>` element): 7/7 PASS.
  - `command-search.spec` palette trigger `/Ctrl K/` → `/Ctrl\+K/` (product renders "Ctrl+K"): 5/5 PASS.
- Verified rerun totals this session (fresh Test_E2E, :5399/:5390): governance ownership, leave 4/4, otp journey, production Journey+skill, procurement 3/3, onboarding 2/2, ux-hardening 7/7, command-search 5/5 — all PASS live.
- Harness lesson (stack deaths): vite dev servers died twice mid-session (silent, no node left); API `dotnet run` child survived shim kills confusing PIDs. Always verify ports before a rerun batch; prefer one big batch per stack lifetime. Never start API via bare `dotnet <dll>` (misses project content-root config → all-auth 401); never start vite without `E2E_API_URL` in its env (proxy defaults to :5199).
- Teardown 2026-11-15 ~20:20 UTC: isolated API+vite stopped; `DentalLabOs_Test_E2E` dropped; single-dev state restored (installed :5199 untouched, squatter :5299/PID 3600 still needs elevated kill). Remaining DBs: Design/Dev/Test.
- Worktree: 8 product files + 7 spec files + PROGRESS_REPORT uncommitted (rule). NOT committed/pushed. NOTE: `frontend/otp-*-fa.png` (3 files) were regenerated by otp e2e runs — test-output contamination, left untouched, needs owner call (regenerate-during-verify vs gitignore).
- Remaining reds for next session (triaged hypotheses): cases ×9 + chart-nav + delivery + desk + queue ×3 + release ×2 + files multi-upload + finance/forecast + inventory ×2 + locale de/ar + errors-i18n fa/de/offline + tasks-triage + workspace ×4 + studio-mobile + crm ×2 + tasks-triage — many cluster around (a) search/palette-adjacent flows, (b) 1.0m timeouts (seed/env shape on big suites), (c) table-vs-list and label-collision selector drift (same classes fixed above). Suggested order: crm (same stale date-fill class), queue tasks-views, cases filters, then locale/i18n error paths (likely real fa/de bugs).
- Teardown: isolated API :5399 (PID 18132) + web :5390 (PID 14008) stopped; `DentalLabOs_Test_E2E` dropped; remaining DBs Design/Dev/Test untouched; installed :5199 untouched; squatter :5299/PID 3600 still present (needs elevated kill).
- Files changed (uncommitted): 4 product files + this report. No commit/push.
- Next: classify the 53/48 reds (app-bug vs stale-spec vs seed/env) starting with fast-fail cluster (governance/leave/suspend/onboarding/procurement/production-skill) + errors-i18n fa/de/offline; then targeted reruns on a fresh isolated stack.

## Execution checkpoint — 2026-11-17 (AGENT 01 tracker init, UNCOMMITTED)

- Hands-off (dirty at 2026-11-17, no agent edits unless brief explicitly assigns): `docs/execution/ecosystem/PROGRESS_REPORT.md` (AGENT 01 only), `docs/quality/app-audit.md`, `frontend/src/i18n/automationStrings.ts`, `frontend/src/pages/AutomationBuilder.tsx`, `frontend/src/pages/Integrations.tsx`, `frontend/src/pages/PortalOrder.tsx`, `src/DentalLab.Api/Endpoints/InventoryCenterEndpoints.cs`, `src/DentalLab.Api/Endpoints/InventoryEndpoints.cs`, `src/DentalLab.Api/Program.cs`, `src/DentalLab.Application/Inventory/InventoryDetails.cs`, `src/DentalLab.Application/Inventory/InventoryIntelligenceService.cs`, `src/DentalLab.Application/Inventory/InventoryService.cs`, `tests/DentalLab.IntegrationTests/OpsReliabilityTests.cs`; untracked (hands-off): `docs/commercial-readiness-pack.md`, `docs/governance/`, `docs/operations/pilot-operator-quickstart.md`, `docs/operations/pilot-plan.md`, `frontend/e2e/ai-grounding.spec.ts`, `frontend/e2e/automation-schedule-params.spec.ts`, `marketing/`. Branch master, HEAD a44527d.
- Ownership matrix (zero overlap; builders own source only, repairers own specs only; shared shell `App.tsx`/`navMeta.ts`/`index.css`/`components/ui*` owned solely by integration lead unless a brief names them):
  - 02 auth-shell: pages Login/Register/Password/ConfirmEmail/AcceptInvite + Api AuthEndpoints + Application Auth/*.
  - 03 workspace-home: pages Home/Overview/Workbench/Search/Notifications/Academy/Account/MyTasks + Api Workbench/GlobalSearch/Notification/OnboardingEndpoints.
  - 04 dental-cases: pages Cases/CaseDetail/Intake/Catalog/CatalogItemDetail/ToothDetail/Odontogram/JobPack + Api Case/IntakeEndpoints + Application Cases/*.
  - 05 clinics-commercial-front: pages Clinics/ClinicDetail/CustomerAccounts + Api Customer/CustomerSuccess/CrmEndpoints.
  - 06 production-ops: pages Production*/Scheduling/Queue/Ops/Desk/Import + Api Production*/Scheduling/Ops/ShipmentEndpoints + Application Production/* Scheduling/*.
  - 07 digital-studio: pages Studio/Design/CadCam/MeshIntelligence/PrecisionMeasurement/ModelComparison/ReviewRoom/CasePresentation + Api Studio/Design/MeshIntelligence/ModelComparison/PrecisionMeasurementEndpoints.
  - 08 quality: pages QualityCenter/QualityIntelligence/QualityInspectionExecution/DataQuality/Exceptions/Records/Release + Api Quality/QualityIntelligence/Review/Exception/GovernanceRecordsEndpoints.
  - 09 inventory-equipment (explicit dirty assignee): owns dirty InventoryCenter/InventoryEndpoints.cs + Application Inventory/* (3 dirty files) + dirty OpsReliabilityTests.cs + pages Inventory*/Equipment*/Procurement + Api Equipment/Supply/Procurement/InventoryCenterEndpoints.
  - 10 finance-saas: pages Finance/Commercial/Pricing/Reports/Analytics/Executive/Saas/CustomerSuccess + Api Finance/Commercial/Analytics/Saas/KnowledgeAssistant? no — + Api Finance/Commercial/Analytics/SaasEndpoints.
  - 11 portal-dentist (explicit dirty assignee): owns dirty PortalOrder.tsx + pages Portal*/CaseTrackingPreview + Api Portal/PortalTracking/PortalCollaboration/PartnerEndpoints.
  - 12 automation-ai (explicit dirty assignee): owns dirty AutomationBuilder.tsx + automationStrings.ts + untracked automation-schedule-params.spec.ts? no (specs to repairers) — + pages AutomationBuilder/Copilot/Workflow*/Knowledge/DocumentIntelligence + Api Automation/WorkflowEngine/WorkflowIntelligence/Ai/Copilot/Knowledge*Endpoints.
  - 13 cross-cutting (explicit dirty assignee): owns dirty Program.cs + dirty Integrations.tsx + pages Integrations/Partners/EnterpriseCenter/Branding/OrgStructure/Org/Members/Governance/Landing + Api Integration/Enterprise/OrgStructure/Info/Dev/Branding/GovernanceEndpoints. Docs + marketing/ hands-off for all.
  - 14 spec-repair-A (specs only, incl. untracked automation-schedule-params.spec.ts): frontend/e2e a–l prefix specs.
  - 15 spec-repair-B (specs only, incl. untracked ai-grounding.spec.ts): frontend/e2e m–z prefix specs.
- Verification protocol: agents run ONLY `npm run verify` (frontend/) and `dotnet build -c Release` (backend). NO Playwright, NO integration/unit test runs, NO stacks, NO DB ops. Integration lead runs all live verification centrally. Agent status stays IMPLEMENTED_NOT_VERIFIED until lead reruns.
- Issue table: P0 none open | P1 inventory dirty cluster (IN_PROGRESS→09 on assignment), auth-shell hardening (NOT_STARTED) | P2 locale/i18n error paths fa/de (NOT_STARTED), stale-spec selector drift backlog (IN_PROGRESS→14/15) | P3 E-BLK-03/04/05 DEFERRED_WITH_REASON, E-BLK-06 OPEN. Reports from 02–15 pending relay; table updates appended here only.

## 2026-11-19 - lead verification loop + ChangePassword session-kill (Agent 07 finding 1)

- Implemented in clean AuthService.cs: ChangePasswordAsync now mirrors reset - on success revokes the whole refresh family + writes auth.password-changed audit + saves (access tokens <=15min TTL still expire naturally, same contract as reset). Also added OperationCanceledException filter to the refresh fail-closed catch (Agent 07 finding 4) so client aborts propagate as cancellation.
- Evidence: backend Release build 0 errors (Application project 0 warnings); unit tests 604/604 green; single caller (AuthEndpoints change-password route) unaffected in contract.
- BLOCKED integration proof: tests/DentistPortalTests.cs (dirty WIP by another author) does not compile - SetupAsync never captures OwnerMembershipId but line 214 uses it. Hands-off per ownership rules; flagged for its owner. M04 suite will run in the central gate once the tree compiles.
- Agent 03 retry SUCCEEDED (transient model outage confirmed over); anti-slop copy fixes in, verify green. Agents reported so far: 01, 02, 03, 04, 05, 06, 07, 08, 10, 11, 12, 14. Pending: 09, 13, 15.

## 2026-11-19 - lead review of Agent 09 hunks (approved, still needs live click-through)
- QualityCenter ReleaseRing: pct-only reading -> pass/total count + aria-label; ring stays decorative. Honest, minimal.
- QualityInspectionExecution criterion bar: screen-reader "75%" -> "criteria: done/total". Correct.
- Queue bulk block/complete: Apply disabled until note entered (server mandates reason/note); hint via existing t.errCheckFields (4 locales per agent). Matches server guards; cancel path untouched.
- No backend changes from 09; verify+build green per agent. Live click-through deferred to central rerun.

## 2026-11-19 - gate sequencing: active parallel test run detected, holding
- FIX-1 (DentistPortalTests OwnerMembershipId) compiles: 0 CS errors (verified via isolated-output build).
- A live vstest run (started 21:10, CPU-accumulating) currently holds the test bin and the shared Test DB. Per no-interference rules: no kill, no parallel integration run, no rebuild against locked outputs, no e2e gate yet.
- Next in order: (1) run clears, (2) Release rebuild, (3) backend unit plus integration including M04, (4) fresh isolated stack, (5) full e2e gate desktop plus mobile, (6) final report update.
