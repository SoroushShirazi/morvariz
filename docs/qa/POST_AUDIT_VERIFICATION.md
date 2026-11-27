# Post-Audit Verification & Remediation Checkpoint

**Date:** 2026-10-31 · **Branch:** master · **HEAD:** `c970ea0`
**Verifies:** `eeaf7ce` → `05377fe` → `c970ea0` · Answers the 7 verification demands. No push, no deploy, no prod changes, no migrations, no deletions.

## 1. Commit verification

**Ancestry (linear, verified via `git log`):**
`eeaf7ce` (Phase 295: role member counts) → `05377fe` (bug fixes, 21 files, +143/−72) → `c970ea0` (audit report, 1 file +237).

| Commit | Files | Migrations | PNGs touched | Prod data |
|---|---|---|---|---|
| `eeaf7ce` | backend (4) + test (1) + frontend (3) + roadmap + 2 screenshots | none | none | none |
| `05377fe` | 20 source/spec files (list in §3 table) | none (grep-verified) | none (working tree still only the 8 pre-existing noise PNGs) | none (dev/test DB only) |
| `c970ea0` | `docs/qa/COMPREHENSIVE_DENTALLAB_OS_AUDIT_REPORT.md` only | none | none | none |

**Scope change (report-only → fixes):** the audit directive forbade source changes, but the owner's explicit follow-up order **"fix all bugs"** overrode report-only for confirmed, unblocked defects. Authorization = that direct owner instruction. Nothing blocked was touched: no migration files, no provider credentials, no external activation, no schema change. Unrelated user work preserved (only the 8 known noise PNGs remain modified, uncommitted, as before).

## 2. BUG-101 independent verification (success-gated mutations)

**Original behavior:** `useMutation().run()` returned `Promise<void>` and swallowed outcomes. 34 call sites chained `.then(close/clear)` which fired on success AND failure — failed saves closed dialogs and discarded user input (worst case: typed reasons, comments, payment references).
**Root cause:** fire-and-forget contract at the shared hook; failure surfaced only via a page-level `ErrorBox` while the dialog holding the context closed.
**Fix (`ui.tsx` + 34 sites):** hook returns `Promise<boolean>`; every UI-destroying chain gated on `ok`. Precedent already existed locally (ticket `run()` at `CaseDetail.tsx:2731` returned boolean with the same comments) — the fix unifies the codebase on it.
**Failure handling:** on failure, dialog/input stays, `busy` resets, single `ErrorBox` shows; no refresh fires (refresh is inside the try, skipped on throw — verified in hook source).
**Dependent ops:** a failed save no longer closes the flow, so no dependent step can act on unpersisted state; retry keeps the draft.
**Loading/duplicates:** `busy` guard + `disabled` buttons unchanged; boolean return adds no new request path, so no duplicate-op risk.
**Pattern audit:** all 34 added `.then((ok)` chains verified to chain on `run()/act()/transition()` (boolean). The 20 inner `api().then(...)` chains were already success-only (rejection skips `.then`); gating them was attempted, proven wrong by the crm failure (204-empty body is falsy), and reverted — net-zero confirmed by diff.
**Regression test:** governance duplicate-rename (409) → dialog stays open + input kept (`governance.spec.ts:85+`). Executed green desktop + mobile.

## 3. Bug register (all fixed in `05377fe` unless noted)

| ID | Repro | Root cause | Files | Regression test | Command | Result | Limits |
|---|---|---|---|---|---|---|---|
| BUG-101 (P2) | fail any save (e.g. duplicate rename → 409) → dialog closed, input lost | void runner + unconditional `.then` | `ui.tsx`, 10 pages (§2) | duplicate-rename 409 keeps dialog+input | `npx playwright test --project=desktop-1280 e2e/governance.spec.ts` | 4/4 (desktop+mobile) | inner chains rely on rejection-skip (correct, documented) |
| BUG-102 (P3) | exactly 25/25 items → Next led to empty page | `items.length<25` gate | Cases/Queue×2/Clinics/Desk pagers | seed-exactly-25 → Next disabled (`cases.spec`) | `npx playwright test --project=desktop-1280 e2e/cases.spec.ts -g 'full final page'` | pass | pageSize fixed 25 (no user control — P3 backlog) |
| BUG-103 (P3) | unknown slug crumb | fallback `t.home` | `layout.tsx` | funnel test (`app-shell.spec`) — **finding:** unmatched slugs never render the shell; `*` → /gate → home. Fix kept as defense-in-depth; test pins safe landing | `npx playwright test --project=desktop-1280 e2e/app-shell.spec.ts` | 5/5 (+5 mobile) | wrong-label branch unreachable via routing (trace evidence) |
| BUG-104 (P3) | bare `u` unit | hardcoded cryptic label | `Studio.tsx` + `modelUnits` ×4 | studio suites (render paths) | `e2e/studio.spec.ts` | 9/9 desktop | — |
| BUG-105 (P3) | bare `…` uploading | no pending info | `Portal.tsx` | portal suites | `e2e/portal.spec.ts` | 3/3 desktop+mobile | — |
| BUG-106 (P3) | duplicate misleading resend link | label/purpose mismatch | `Register.tsx` | auth suites (login resend form is the real path) | `e2e/auth.spec.ts` | 7/7 desktop | — |

## 4. QA evidence (this session; no double-counting)

Backend (API stopped → build → test → restarted → 200s verified):
- `dotnet test tests/DentalLab.UnitTests` → **68/68**
- `dotnet test tests/DentalLab.ArchitectureTests` → **8/8**
- `dotnet test tests/DentalLab.IntegrationTests` → **341/341** (1m19s)
- `npx tsc --noEmit` → clean.

Desktop E2E post-fix executions (serial, one runner): 32 (cases21+desk2+gov4+queue5) + 38 (cases21+crm3+delivery3+desk2+gov4+queue5) + 48 (auth7+board3+inv5+portal3+proc3+prod6+studio9+ws12) + 5 (app-shell incl. funnel test) = **123 executions, all pass** (86 unique tests; overlaps are re-executions, not double-counted uniques).
Pre-fix baseline (separate): 15 (gov4+app-shell4+auth7), all pass — superseded by post-fix re-runs except app-shell, which was re-run post-fix (5/5).
Mobile post-fix: 45 (cases21+gov4+portal3+queue5+ws12) + 5 (app-shell) + 14 (board3+prod6+delivery3+desk2) = **64/64**.
First-run failures (all resolved, none hidden): crm over-application (root-caused, reverted); spec syntax error (fixed pre-run); Vite server reaped (restarted, re-green); funnel-test expectation rewritten to actual routing behavior.

**Phase 69 acceptance — explicitly covered post-fix:** board 3/3 + production 6/6 + queue 5/5 desktop AND mobile, plus delivery 3/3 + desk 2/2 both viewports. Verdict: **Phase 69 re-acceptance PASSES post-fix** (its suites were green at commit `5dcc401` and re-green after `05377fe`, which touched CaseDetail flows those suites exercise).

## 5. BLOCKED → dependency records

| Item | Exists | Missing | Blocker type | Dependency | Independent work? | Owner decision needed | Steps | Tests |
|---|---|---|---|---|---|---|---|---|
| Notifications | attention worklists, audit/outbox | entity+migration+inbox UI+read-state | approval + external | migration approval; provider | yes (worklists usable) | approve migration; choose provider | entity→migrate→write API→inbox→retention | integration + E2E |
| Recipes/BOM | — | entities/costing/valuation | architectural + approval | data-model decision; migration | yes | approve model + migration | tables→services→UI→margin reports | domain+integration+E2E |
| Automation | — | rule store/scheduler/history | architectural | engine design; migration | yes | approve scope | store→triggers→history UI | integration+E2E |
| Integration adapters | ImportService only | contracts/adapters/ledger | external | partner specs; credentials | yes | approve partners | adapter→test-double→ledger→health UI | contract+integration |
| AI | nothing | provider/abstraction/eval | external+legal+financial | provider choice, consent, budget | yes (deterministic rules) | select provider; privacy review | abstraction→eval→feature pilots | eval datasets + E2E |
| Push | — | provider + delivery | external+financial | provider credentials | yes | choose provider | provider→device registry→prefs | integration+E2E |
| Scheduling (month-grid) | agenda buckets | scheduling rules | owner decision | business semantics | yes | define rules | rules→grid→capacity | E2E |
| Saved case views | task views (M38) | case table+migration | approval | migration approval | yes (task views) | approve migration | mirror M38→UI | integration+E2E |
| Bulk ops | task bulk (guarded) | per-case reason semantics | owner decision | business semantics | yes | define semantics | semantics→bulk API→UI | integration+E2E |
| Google/Apple auth | hardened email+OTP | OAuth config/callbacks/linking | external | credentials + domain verification + review | yes (email/OTP complete) | provide creds; approve | config→callback→linking→tests | security+E2E |
| SaaS billing | ops finance | subscription/metering | owner decision | business model | yes | define model | plan→entitlement→billing | integration+E2E |
| Malware scanning | allowlist+sniff | AV integration | external+financial | scanner service | yes | choose service | scan hook→quarantine→audit | integration |

## 6. Prioritized remediation backlog (estimates labelled)

**P0:** none open.
**P1:** none open (verified this session).
**P2 (missing enterprise functionality):** (1) permission descriptions 105×4 — impact: admin usability; roles: admins; work: frontend map + terminology review; DB: none; perms: none; acceptance: governance E2E renders descriptions; deps: terminology authority decision; est: M. (2) expired-token refresh E2E — test-only gap; est: S. (3) realtime provider for messaging — impact: live updates; deps: X-MSG; est: L.
**P3 (polish):** tablet viewports 768/1024 (est: M); axe/pa11y adoption (M); snapshot visual regression (M); `pageSize` user control (S); Portal `formatKB` MB tier (XS); backup-restore drill (M, needs owner); dependency audit (S); per-env CSP/HSTS (S); German/Arabic flow depth (M).
**Blocked:** §5 (no code until approvals; tracked, not abandoned — independent work continues).

## 7. Safety preserved

No push. No deploy. No prod DB contact. No migrations (verified by filename grep on the fix commit). No deletions (noise PNGs intact, uncommitted; temp probe specs deleted after runs — they were mine, not artifacts). No history rewrite (append-only commits). Working tree = 8 pre-existing noise PNGs only.

---
*Next: continue the authoritative roadmap (UX_MATURITY_ROADMAP Ph295+/ERP/AI tracks) without routine approval requests. Phase 69 stands re-accepted; no P0/P1 open.*
