# 00 — Execution Baseline (Implementation Phase 2)

Date: 2026-12-13. Branch: `master @ af05433`. Tree dirty: 148 changed entries (130 files +27/-3 untracked groups),
carried over from audit phases — preserved untouched (no reset/stash/checkout/restore, no commits).

## Starting position (from finalization + continuation reports)
- Frontend `npm run verify`: green (encoding/i18n/typecheck/unit 418/build).
- Backend: Api-only temp-out build 0 errors; full-slnx build blocked by running-API file lock (Demo :5399 holds
  shared bin output; E2E :5299 runs pre-H2 DLLs — H2 is policy-string-only, no behavior delta for E2E).
- E2E isolated stack (:5299/:5290, `DentalLabOs_Test_E2E`): auth+landing 37/37; cases+studio 31/34
  (3 deterministic stale selectors); studio-home 1/1; tooth-map 1/1.
- Security: H2 fixed (compiled); H1/H3 open with remediation plans; JWT content-root rule holds.
- Features: 01/02 PARTIAL (routed smokes); 03–10 unit-only, unmounted.
- PWA: SW v4 + prefix fixed; device/MIME proofs pending.

## Environment
- NET SDK 10.0.402; Node via Program Files; Vite 7/React 19/TS ~5.9/three 0.186.1; Playwright system Chrome.
- Stacks running (all pre-existing, none started/stopped this phase except E2E own stack): dev :5199/:5173,
  E2E :5299/:5290 (mine, content-root-correct DLL run + vite), Demo :5399/:5390 (other chat — untouched).
- DBs: Dev/Test/Test_E2E/Demo present; no resets, no migrations applied, no prod contact.

## Pre-existing warnings (not introduced here)
- `vite build` chunk-size warnings (ModelViewport ~692KB, index ~2MB); 151 pre-existing CS warnings in Api build.
- 3 stale E2E selectors (in recovery); H1/H3; M135–M137 unapplied; Paged unwired; axe color-contrast + button-name
  findings; seed mojibake rows in Demo DB (script fixed at source).

## Gate for this phase
IMPLEMENT → TEST → VERIFY → DOCUMENT. Reports describe implemented work only; unit-only logic is never claimed
as product completion. Next: 01-SECURITY (H1/H3 + H2 regression), 02-E2E (full green), 03+ features in order.
