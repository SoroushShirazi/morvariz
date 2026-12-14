# E2E Workflow Results — running log (desktop-1280 project + mobile where spec'd)

> Suite started 2026-11-15 ~18:20 on isolated stack (:5399/:5392x… :5399/:5390, Test_E2E). Per-suite logs under Temp. Honest statuses only.

## Landed so far

- shell/landing/landing-theme/auth/login-validation/gate-entry: green on the installed build (46/46 with blueprint spec later).
- automation-blueprint.spec.ts: 2/2 green on isolated stack (catalog-driven blueprint + mobile stepper + no-external-imagery assertion).
- In-flight run: cases/chart-navigation/command-search show 2 stale-selector timeouts + 1 content assertion under triage (likely spec-side; root-cause at landing, no verdict yet).

## Triage rule

App-bug → fix + regression spec + re-run affected. Stale-spec (duplicated hidden nodes, hardcoded counts, drifted copy) → fix selector/expectation minimally, never weaken the assertion's intent. Every entry lands in BUG_FIX_REGISTER.md with evidence links.

## Matrix coverage

Desktop 1280 default project; mobile assertions inside specs (390); tablet spot (768 in scheduling). Wider viewports (1366/1440/1600/1920) + full ar/de journey matrix recorded as gaps until scheduled.
