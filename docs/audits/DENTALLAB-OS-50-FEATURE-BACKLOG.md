# Morvariz — Remaining Work Backlog (from the 50-Feature Audit)

**Audit date:** 2026-11-08  
**Basis:** `DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`  
**Rule:** no task is “done” without executable evidence. Complexity is used instead of hour estimates.

---

## P0 — Critical / release-blocking

### P0-01 — Unify the two product states and migration chains

- **Feature IDs:** 18, 19–26, 50 (all features indirectly)
- **Problem:** `master` has untracked `M97_LabDigitalTwin`; `feature/product-suite-mp01-mp17` has `M97_CaseIntake`…`M101_QualityIntelligence`, with 56 untracked files and 70 modified files. The installed app/Dev DB is B; the main checkout is A. A Twin request returns 500 against the installed DB.
- **Current state:** A `0488c56` + dirty Twin; B `acf5eea` + dirty MP23–26; DBs at M101.
- **Files:** `src/DentalLab.Infrastructure/Persistence/Migrations/*`, `OperationsDbContext.cs`, `OperationsDbContextModelSnapshot.cs`, `src/DentalLab.Api/Program.cs`, `DependencyInjection.cs`, `frontend/src/App.tsx`.
- **Work:**
  - Freeze both worktrees; decide the canonical branch.
  - Commit or deliberately discard Twin and MP23–26.
  - Renumber/merge M97–M101 (one chain, one snapshot).
  - Rebuild Dev/Test/Demo from empty with the merged chain; verify `--migrate`.
  - Produce a clean-clone build and a versioned artifact.
- **Acceptance:** clean clone builds; empty DB migrates to a single head; installed app reproducible from a commit; `/twin` and AI routes work in the same build; no duplicate migration IDs.
- **Dependencies:** none (first).
- **Risk:** Very High (data loss / branch loss if done carelessly).
- **Complexity:** Very High.

### P0-02 — Fix integration-test isolation and make the full suites green

- **Feature IDs:** all
- **Problem:** A: 506/614 passed, 108 failed (org/membership not found, duplicate email, fixture state). Representative failures pass when run alone. B: 408 passed, then test host crashed.
- **Current state:** Targeted tests pass; full gate is not trustworthy.
- **Files:** `tests/DentalLab.IntegrationTests/TestInfrastructure.cs`, `TestDatabase`, collection definitions, Respawn configuration, shared dev-inbox/file roots, new `twin`/`documents` schemas.
- **Work:** make DB reset deterministic per class/collection; isolate mailboxes/files; include all schemas in reset; remove reliance on shared mutable DB; diagnose B host crash (memory/DB/connection); run both suites on clean DBs.
- **Acceptance:** A and B full integration suites pass on a clean DB; no order-dependent failures; CI runs them.
- **Dependencies:** P0-01.
- **Risk:** High.
- **Complexity:** High.

### P0-03 — Restore the frontend build/test gate

- **Feature IDs:** 1, 10, 50
- **Problem:** A `npm run build` fails with 8 `TS2307: Cannot find module 'vitest'`; `npm run test:unit` fails because the binary is missing. B passes.
- **Files:** `frontend/package.json`, `frontend/tsconfig.json`, test files, `node_modules`.
- **Work:** install per lockfile (`npm ci`), or exclude test files from the production tsconfig and use a separate test tsconfig; ensure `vitest` is available in the gate.
- **Acceptance:** `npm ci && npm run build && npm run test:unit && npm run check:i18n` green in a clean checkout.
- **Dependencies:** none.
- **Risk:** Low.
- **Complexity:** Low.

### P0-04 — CI/CD and reproducible artifacts

- **Feature IDs:** 49, 50
- **Problem:** No `.github/`, no pipeline, no artifact provenance; installed build came from a dirty tree.
- **Files:** repo root, `deploy/windows/*`, `Directory.Packages.props`, `global.json`.
- **Work:** pipeline for restore/build/typecheck/unit/arch/integration/E2E smoke; artifact hash/version manifest; DB migration check; secret injection; publish stage.
- **Acceptance:** every PR runs the gates; a tagged commit produces a hash-verified artifact; clean-clone reproduction documented.
- **Dependencies:** P0-01…P0-03.
- **Risk:** Medium.
- **Complexity:** High.

### P0-05 — Staging, backups, restore proof, monitoring, ownership

- **Feature IDs:** 48, 49, 50
- **Problem:** Local-only environments; backup/restore proven only on scratch DB; no monitoring/alerting; no named support owner; batch-99 is CONDITIONAL NO-GO.
- **Work:** staging host/TLS/DNS/secrets; scheduled encrypted DB+file-store backup; real-size restore drill; OTLP/metrics/dashboards/alerts; incident/on-call ownership; RPO/RTO sign-off.
- **Acceptance:** staging smoke green; restore produces a working DB+file store within RPO/RTO; alerts fire; owner named; pilot scope signed.
- **Dependencies:** P0-01…P0-04.
- **Risk:** High.
- **Complexity:** High.

---

## P1 — High / commercial SaaS baseline

### P1-01 — Navigation IA and accessibility cleanup

- **Feature IDs:** 1, 2, 10
- **Problem:** duplicate Recent/Pinned/grouped entries; sidebar longer than viewport; two search inputs; no skip link; drawer/dialog focus trap incomplete; 36px controls.
- **Files:** `frontend/src/components/layout.tsx`, `ui.tsx`, `index.css`, `navMeta.ts`.
- **Work:** dedupe destinations, collapsible groups, one search entry, skip link, focus trap, 44px floor, keyboard/axe tests.
- **Acceptance:** each destination appears once per context; keyboard-only navigation works; axe pass on shell; mobile/tablet/desktop visual check.
- **Dependencies:** none.
- **Complexity:** Medium.

### P1-02 — Cases page hierarchy and saved-view UX

- **Feature IDs:** 1, 7
- **Problem:** new-case wizard permanently open above list; duplicate “Cases”/“Search” labels; saved-view controls bolted on; primary list below fold.
- **Files:** `frontend/src/pages/Cases.tsx`, `FilterViews.tsx`, `dataWorkspace*`.
- **Work:** wizard behind a primary action/modal or collapsible; single search; toolbar layout; default view; preserve URL filters.
- **Acceptance:** list above fold; one search; E2E updated; mobile parity.
- **Dependencies:** P1-01.
- **Complexity:** Medium.

### P1-03 — AI positioning, provider decision, and permissions

- **Feature IDs:** 21–27
- **Problem:** no LLM/OCR/embeddings; `IAiProvider` unused; `ai.read/execute` not seeded to Administrator; non-owner admins see AI as unavailable.
- **Files:** `Application/AI/*`, `Infrastructure/AI/*`, `PermissionCatalog.cs`, `OrganizationService.cs`, AI pages.
- **Work:** product decision (real provider vs “deterministic assistance” naming); seed permissions; if provider: adapter, secrets, timeouts, cost/token limits, privacy/eval; make UI copy truthful.
- **Acceptance:** approved positioning; admin access; provider path tested (if approved); no “AI” claim without evidence.
- **Dependencies:** P0-02, P0-05 (privacy).
- **Complexity:** High.

### P1-04 — Unified Digital Manufacturing Traveler

- **Feature IDs:** 31
- **Problem:** Job Pack excludes operations, no print CSS, no PDF/share/sign-off; operations live only in Case Detail.
- **Files:** `frontend/src/pages/JobPack.tsx`, `CaseDetail.tsx`, `ProductionOperation`/`ManufacturingService`, new server projection.
- **Work:** server traveler read model incl. operations/materials/QC/signatures; PDF renderer; print stylesheet; share/export.
- **Acceptance:** one immutable traveler document; operations/materials/QC included; PDF/share/sign-off; tests.
- **Dependencies:** P0-01.
- **Complexity:** High.

### P1-05 — CAPA UI completion

- **Feature IDs:** 34
- **Problem:** backend supports investigation edit/close, corrective actions complete/verify/close; UI only starts investigation.
- **Files:** `frontend/src/pages/QualityCenter.tsx`, `Application/Quality/*`.
- **Work:** investigation edit/close, action create/complete/verify/close, CAPA lists, second-person verification UX, evidence upload.
- **Acceptance:** full CAPA lifecycle usable in UI; segregation-of-duties enforced; tests.
- **Dependencies:** none.
- **Complexity:** Medium.

### P1-06 — Portal collaboration, design approval, tracking notifications

- **Feature IDs:** 36, 37, 39
- **Problem:** clinic cannot approve/reject design; revision requests are staff-only; case tracking is pull-only/coarse; no delay notifications; collaboration is notes/files only.
- **Files:** `PortalService`, `PortalEndpoints`, `DesignApprovalService`, `Portal.tsx`, `CaseDetail.tsx`, notifications.
- **Work:** clinic design approval/revision with scoped permissions, clinic-visible milestones, delay/ETA notification, shared threads/attachments.
- **Acceptance:** clinic can approve/reject a design and see revision requests; milestone/delay notification delivered; E2E.
- **Dependencies:** P1-01.
- **Complexity:** High.

### P1-07 — Enterprise identity and branch boundaries

- **Feature IDs:** 43, 48
- **Problem:** no MFA/SSO/SCIM/session management; branch is not a security boundary; no platform-admin separation.
- **Files:** Identity/DI/API middleware, `Membership`, stores/filters, `Saas`, `PermissionCatalog`.
- **Work:** MFA/WebAuthn + SSO/OIDC/SAML decision, session list/revoke, branch row filters/roles if branch must isolate, platform-admin control plane.
- **Acceptance:** MFA/SSO flows; per-session revoke; branch isolation tests; platform admin separated.
- **Dependencies:** P0-05.
- **Complexity:** High.

### P1-08 — Reporting execution, SaaS billing, entitlements

- **Feature IDs:** 44, 45
- **Problem:** saved reports cannot execute/schedule/export; no billing provider/trials/grace; entitlements only enforced on partner API; any org admin can change its plan.
- **Files:** `Analytics/*`, `Saas/*`, `SaasEndpoints`, `Saas.tsx`, `Analytics.tsx`.
- **Work:** report execution/schedule/server export; billing adapter/contracts; quotas/enforcement; platform admin; revenue reporting.
- **Acceptance:** scheduled report artifact; billing lifecycle; entitlements enforced on chosen features; cross-org tests.
- **Dependencies:** P0-05, P1-07.
- **Complexity:** High.

### P1-09 — Observability and recovery

- **Feature IDs:** 49
- **Problem:** console-only OTel; no alerts/dashboards; readiness doesn’t check pending migrations; no scheduled backup/file-store backup; no real restore.
- **Files:** `Program.cs`, `Diagnostics.cs`, `HealthChecks.cs`, `deploy/windows/*`, `Ops.tsx`.
- **Work:** OTLP/Prometheus/metrics/alerts; migration readiness; scheduled encrypted backups; file-store backup; real-size restore drill.
- **Acceptance:** dashboards/alerts; readiness includes schema; restore proven at scale.
- **Dependencies:** P0-05.
- **Complexity:** High.

---

## P2 — Medium / premium depth

### P2-01 — Localization correctness and content
- **Feature IDs:** 6
- **Work:** pre-paint lang/dir; unify `dl.lang`; translate remaining literals/lesson bodies/backend bodies; currency decision; number formatting.
- **Acceptance:** no RTL flash; no raw keys/literals; locale tests; ar/de content verified.
- **Complexity:** Medium.

### P2-02 — Generic advanced data workspace
- **Feature IDs:** 7
- **Work:** grouping/multi-sort/server saved views/export jobs/inline edit/detail panel parity across Cases/Queue/Inventory/Finance.
- **Acceptance:** one grid contract; server-side operations; performance proof.
- **Complexity:** High.

### P2-03 — Dashboard and command center depth
- **Feature IDs:** 3, 4
- **Work:** server role/widget contract, server layout, permission-aware provider prefilter, server search index if volume requires.
- **Acceptance:** role-correct defaults; no 403 widgets; fast global search; tests.
- **Complexity:** Medium.

### P2-04 — Anatomy/design spatial depth
- **Feature IDs:** 12, 13
- **Work:** surfaces/regions, tooth↔3D mapping, spatial annotations, mesh design revisions, clinical UX validation.
- **Acceptance:** clinician-reviewed workflow; persisted spatial data; tests.
- **Complexity:** High.

### P2-05 — Measurement/comparison rigor
- **Feature IDs:** 15, 16
- **Work:** server anchor validation, persisted sections, continuous geodesic/volume, registration/ICP, exact/adaptive Hausdorff, signed distance, export.
- **Acceptance:** no off-surface anchors; accurate comparison; documented tolerances.
- **Complexity:** High.

### P2-06 — Inventory/equipment depth
- **Feature IDs:** 32, 33
- **Work:** lot master/FEFO/recall, stock count/valuation, downtime/OEE, calibration gates, recurring maintenance.
- **Acceptance:** recall workflow; expired/held stock blocked; utilization reports.
- **Complexity:** High.

### P2-07 — Commercial/customer success depth
- **Feature IDs:** 36, 38, 41, 42
- **Work:** branding (P3), portal pricing/invoices, prescription PDF/signature, health scoring/segmentation, quotes/contracts/tiers/discount approvals.
- **Acceptance:** end-to-end commercial workflow with approvals.
- **Complexity:** High.

---

## P3 — Advanced / product-decision dependent

### P3-01 — Automation/Visual Workflow Builder
- **Feature IDs:** 28, 35
- **Work:** definition/versioning/publish, node types, conditions/branches/approvals/timers/notifications/assignments, execution engine with idempotency/retry, monitoring, permissions, UI, tests.
- **Acceptance:** a real workflow can be authored, published, executed, monitored, and audited; no canvas-only fake.
- **Complexity:** Very High.

### P3-02 — Production scheduling/optimization
- **Feature IDs:** 30
- **Work:** capacity/shift/calendar policy, scheduler/optimizer, conflict detection, manual override, what-if, UI.
- **Acceptance:** constraint-aware schedule with real conflicts; no invented capacity.
- **Complexity:** Very High.

### P3-03 — Branding/white-label/custom domain
- **Feature IDs:** 40
- **Work:** branding model/UI, logo/colors, custom domain/TLS, email branding/domain verification, portal theme, isolation tests.
- **Acceptance:** tenant-safe branding; domain verification; no cross-tenant leakage.
- **Complexity:** High.

### P3-04 — Real AI/OCR/RAG/ML (only if justified)
- **Feature IDs:** 21–27
- **Work:** provider/eval/guardrails/cost/privacy; OCR; embeddings/vector store; calibrated forecasting/quality models; human review.
- **Acceptance:** provider selected, data-processing agreement, eval thresholds, cost caps, privacy review, human-in-the-loop.
- **Complexity:** Very High.

### P3-05 — Spatial Digital Twin/telemetry
- **Feature IDs:** 18
- **Work:** coordinates/floor plan/3D, machine telemetry/state, production/inventory binding, E2E.
- **Acceptance:** live spatial twin with real equipment status; no static-only claim.
- **Complexity:** Very High.

---

## Suggested first sprint (2 weeks, no product-code freeze exceptions)

1. P0-01 design/merge plan + migration renumbering (do not apply to production).
2. P0-02 test isolation fix on a clean Test DB.
3. P0-03 frontend build gate fix.
4. P1-01/P1-02 nav/Cases UX cleanup.
5. P1-03 AI naming/permission decision and copy correction.

**Definition of done for the sprint:** clean clone builds; both full integration suites green; frontend build/test/i18n green; one canonical branch; audit screenshot regressions captured; no new uncommitted feature code.
