# Work Breakdown Structure — Morvariz Evolution

> Source: `docs/product/FEATURE_INVENTORY.md` (2026-11-15, verified from source).
> Every NEW-BUILD task assumes reuse of the listed existing surface; "new" means
> genuinely absent, verified by grep, not by assumption.
> Effort unit: person-day (1 senior engineer, includes own tests + evidence).
> Ranges = expected..conservative. Review overhead +15% is already folded in.

## Naming: `P<program>.<stream>.<epic>.<task>` · Priority P0–P3

---

## P0 — STABILITY & VERIFICATION CLOSURE (Wave 1)

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P0.VER.01 | Finish full e2e re-baseline on isolated stack (120 specs, Test_E2E, :5399/:5390) | Proves the green build end-to-end | P0 | 2–4 (runs+triages) | Test_E2E migrated (done) | Suite result recorded; reds classified app-bug vs stale-spec |
| P0.VER.02 | Fix reds found in P0.VER.01 (spec-first: container-scoped selectors; app-second: real fixes) | No weakened tests | P0 | 2–5 | P0.VER.01 | Affected specs re-run green; TEST-RESULTS updated |
| P0.VER.03 | Drop Test_E2E + stop stack after green (restore single-Dev) | User constraint: one dev DB | P0 | 0.25 | P0.VER.02 | Only DentalLabOs_Dev remains |
| P0.INFRA.01 | Kill orphan PID 3600 (elevated shell) — USER ACTION | Unblocks Debug `dotnet run`/`dotnet ef`, frees :5299 | P0 | 0.1 (user) | User admin shell | `dotnet ef database update` + Debug run succeed |
| P0.INFRA.02 | After P0.INFRA.01: verify `dotnet run` Debug stack + `dotnet ef` end-to-end | Removes Release-only workaround | P1 | 0.5 | P0.INFRA.01 | setup-e2e-db + stack boot on documented commands |
| P0.OPS.01 | Commit + verify cycle discipline (verify/build/spec per change) | Keeps master green | P0 | ongoing | — | No red master, categorized commits, no push without approval |

## P1 — AUTH HARDENING (Program 11 remainder; audit 2026-11-15)

Verified present: JWT+bearer, HttpOnly refresh + rotation + reuse-revoke, antiforgery, rate limits, lockout 5/10min, anti-enumeration, audit. Social login: absent by design (no credentials).

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P1.AUTH.01 | Session-expired UX: explicit expired-session screen + resume-after-login (verify current redirect covers it; add if missing) | Users understand sign-outs | P1 | 1–2 | P0.VER.01 | E2E: expire session → clear message → re-login resumes |
| P1.AUTH.02 | Access-denied polish: required-permission explanation on AppShell forbidden wall (no data leak) | Fewer support tickets | P1 | 0.5–1 | — | E2E: scoped user sees reason, not blank wall |
| P1.AUTH.03 | Permission-matrix e2e: member vs admin vs scoped (portal) across 5 representative endpoints | Proves tenant isolation | P1 | 2–3 | P0.VER.01 | New spec green on isolated stack |
| P1.AUTH.04 | OAuth groundwork (provider-agnostic endpoints + config shape, NO credentials, UI hidden) | Future social login without rework | P2 | 3–5 | P1.AUTH.01 | Unit+integration green; no visible UI change; documented as disabled |
| P1.AUTH.05 | Security headers/CSP audit + `Trusted Types`-readiness check | Hardening | P2 | 1–2 | — | Report + low-risk fixes; no console regressions |

## P1 — AUTOMATION ENGINE EXTENSION (Programs 03/11, Innovation 11)

Reality: deterministic engine, 7 triggers, 2 actions, 4 templates, editor + NEW blueprint view (committed 2026-11-15).

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P1.AUTO.01 | E2E for automation CRUD + blueprint view (created this wave) | Locks the new surface | P0 | done | — | automation-blueprint.spec.ts 2/2 (recorded) |
| P1.AUTO.02 | Delay/scheduled-follow-up node (first non-instant action; uses existing scheduler) | Enables reminder workflows | P1 | 5–8 | P1.AUTH.03 (perm model) | Migration additive; unit+integration+e2e green; docs |
| P1.AUTO.03 | Approval-step node wired to existing governance (submit/approve) | Human control in loops | P1 | 5–8 | P1.AUTO.02 | E2E approval flow green; audit entries verified |
| P1.AUTO.04 | Template gallery growth (payment-follow-up, delivery-notify) from REAL catalog additions | User value without new primitives | P2 | 2–3 | P1.AUTO.02 | Catalog + e2e green |

## P2 — LEARNING & UNIVERSAL UX (Section 4; biggest new build, phased)

Reality: Section hints + autoNodeHint exist; no center/paths/tours.

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P2.LEARN.01 | Tips engine backend+UI (levels, dismiss/bookmark, frequency control, analytics events) | Contextual teaching | P1 | 8–12 | — | Migration + e2e (dismiss persists, no repeats); 4 locales |
| P2.LEARN.02 | Learning Center shell (search, bookmarks, role/module filters) + first 12 articles from REAL flows | Findable help | P1 | 8–12 | P2.LEARN.01 | E2E: search → article → related screen link works |
| P2.LEARN.03 | Error-recovery copy pass on top 20 errors (what/why/next-step + direct action) | Fewer dead ends | P1 | 4–6 | — | Copy reviewed in 4 locales; e2e spot-checks |
| P2.LEARN.04 | Role onboarding paths (13 roles, beginner/intermediate/advanced skeletons → full content) | New-hire ramp | P2 | 15–25 | P2.LEARN.02 | Progress persists; skip/resume; e2e per 3 roles |
| P2.LEARN.05 | Interactive tours (patients, case intake, copilot) on REAL UI with validation hooks | Guided doing | P2 | 10–16 | P2.LEARN.04 | Tours break loudly (test fails) if UI changes |
| P2.LEARN.06 | Glossary (dental+software terms ×4 locales, reviewed — no raw MT for clinical terms) | Shared language | P2 | 5–8 | — | Reviewed glossary, e2e search |
| P2.LEARN.07 | Practice tenant design (isolated sample org + reset) — implement only after data-mixing safeguards proven | Safe practice | P3 | 10–15 | P2.LEARN.02 | Tenant isolation tests green; labeled training data |

## P2 — COPILOT 2.0 & GROUNDED AI (Programs 01/02/04/09)

Reality: scoped Q&A with sources, honest engine reporting, Ollama local.

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P2.AI.01 | Provider health + model routing + per-task model selection (fast vs strong) | Resilient AI | P1 | 6–10 | — | Kill-one-provider tests green; routing logged |
| P2.AI.02 | Conversational memory (scoped threads, history UI, per-org isolation) | Usable assistant | P1 | 8–12 | P2.AI.01 | E2E threads persist per user+org; isolation tests |
| P2.AI.03 | Tool-using grounded actions (permit-listed tools only: search records, build filtered views) + approval gate | Actions, not just answers | P2 | 12–20 | P2.AI.02, P1.AUTH.03 | Tool-call audit; approval e2e; no direct DB access |
| P2.AI.04 | Outcome/QA analytics grounded in REAL records (remake rates, delay causes with evidence) | Trusted insight | P2 | 10–15 | P2.AI.03 | Every number links to its filtered queue; no invented KPIs |
| P2.AI.05 | Agent network (registry, scoped tools, approvals, audit) — ONE pilot agent first (recall/follow-up) | Autonomous ops | P3 | 20–30 | P2.AI.03 | Pilot e2e; human-approval gate enforced |

## P3 — CLINICAL & LAB DEPTH (Innovations 01–07)

Reality: ToothDetail/JourneyScenes/Studio + sample geometry; preflight exists in intake review (verify coverage first).

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P3.CLIN.01 | Preflight coverage audit (PASS/WARN/BLOCKED vs required fields) + gap fixes | Fewer bad submissions | P1 | 4–7 | — | E2E matrix over required fields |
| P3.CLIN.02 | Living Dental Twin v1 (versioned tooth conditions + timeline on REAL records) | Longitudinal record | P2 | 20–30 | P3.CLIN.01 | E2E: record → revise → compare versions |
| P3.CLIN.03 | Clinical Intent Engine v1 (structured extraction preview + approval, fa+en) | Faster ordering | P2 | 15–25 | P2.AI.01 | Missing-info detection e2e; never invents data |
| P3.CLIN.04 | Chairside/outcome/scenario/predictive modules | per-innovation value | P3 | 25–40 each | P3.CLIN.02 | Each: e2e journey + evidence rules honored |

## P3 — ENTERPRISE OPS (Programs 09/10/14/15/17/18/19 + Innovations 08/09)

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P3.OPS.01 | Finance operations (partial payments, dunning, reconciliation, statements) | Real money flows | P2 | 15–25 | — | Transactional tests; audit-complete |
| P3.OPS.02 | Inventory depth (lots/expiry/stock moves audit) + procurement loop | Traceability | P2 | 12–20 | — | Lot trace e2e |
| P3.OPS.03 | Notifications center (templates, preferences, digest, escalation) | Less noise | P2 | 8–12 | — | Preference e2e; sandbox-only external sends |
| P3.OPS.04 | Knowledge graph v1 (glossary-linked search over REAL docs, cited answers) | Findable knowledge | P3 | 15–25 | P2.AI.01, P2.LEARN.06 | Citations verified; no fabricated sources |
| P3.OPS.05 | Practice radar v1 (drop-off, delays, remakes — all with drill-down evidence) | Actionable insight | P3 | 12–20 | P2.AI.04 | Every insight links to records |
| P3.OPS.06 | PWA installability + mobile core journeys (case review, approvals, notifications) | Field usability | P2 | 10–16 | — | Lighthouse + device-matrix e2e |
| P3.OPS.07 | Update/install hardening (rollback, health gates, config preserve — extends Update-Local) | Safe upgrades | P2 | 6–10 | — | Failed-update recovery tested |

## P4 — VALIDATION & RELEASE (Program 20, continuous + final gate)

| ID | Task | Value | Pri | Effort | Depends | Acceptance |
|---|---|---|---|---|---|---|
| P4.QA.01 | Smoke suite on installed build (scripted, post-update) | Catch install regressions | P1 | 3–5 | — | Runs green after each Update-Local |
| P4.QA.02 | Permission-matrix + tenant-isolation suites | Security proof | P1 | 5–8 | P1.AUTH.03 | Green on isolated stack |
| P4.QA.03 | Accessibility + RTL + locale-matrix pass (existing + new screens) | Universal UX proof | P1 | 6–10 | — | Lighthouse + e2e matrix |
| P4.QA.04 | Performance baselines (API latency, heavy pages, AI response) | No regressions | P2 | 4–6 | — | Budgets recorded, CI-checked |
| P4.QA.05 | Full Wave-8 validation + release notes | Shippable | P2 | 5–8 | all above | Definition-of-Done checklist signed |

Effort total (engineering, expected case): P0 ~5d · P1 ~20d · P2 ~90d · P3 ~130d · P4 ~20d ≈ 265 person-days ≈ 12–14 calendar months at 1 senior engineer (+25% review/coordination already included; parallelizes sub-linearly with more engineers).
