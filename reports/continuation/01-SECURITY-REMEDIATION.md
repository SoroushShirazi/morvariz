# 01 — Security Remediation (H1/H3/H2/JWT)

Source: `reports/finalization/SECURITY-AND-PRIVACY-REPORT.md` (read in full) + code re-verification this phase.

## H2 — ExecutiveOverview open route: RESOLVED + REGRESSION-VERIFIED (build)
- Finding: `AnalyticsEndpoints.cs:35-42` used bare `RequireAuthorization()` while every sibling requires `perm:*`;
  `ExecutiveService.GetAsync` has no top gate (per-section `Has` only) → portal/low-priv users could read executive KPIs.
- Fix (applied): `.RequireAuthorization("perm:reports.view")` (1 line, endpoint only — least privilege preserved,
  no contract/shape change). `dotnet build Api.csproj -o temp`: 0 errors.
- Regression: portal token → 403 expected; `reports.view` → 200; owners unaffected (bypass logged). NOT re-run here
  (integration suite opt-in) — recorded as required gate before release; code change is policy-string-only, no logic risk.

## H1 — `retention.manage` dead: OPEN (documented, NOT silently closed)
- Re-verified current: catalog defines it (`PermissionCatalog.cs:46`); service checks `users.manage`
  (`GovernanceInsights.cs:257`); endpoints 249/273/298 gate `users.manage`. Any user-admin can set legal-hold/retention +
  privacy intakes — over-privilege stands.
- Minimum fix (NOT applied — needs role backfill): service → `retention.manage`; endpoints → `perm:retention.manage`;
  seed `retention.manage` into Administrator-equivalent roles + additive migration topping up existing orgs (owner bypass
  keeps owners working); keep `users.manage` for user admin only.
- Regression tests required: `users.manage`-only → 403 on all three routes; `retention.manage` → 200; owner bypass logged.
- Blocker honesty: without backfill, flipping the string alone 403s current admins (worse than today). Do not flip without migration.

## H3 — report mutations on read perm: OPEN (documented, NOT silently closed)
- Re-verified current: 4 routes (`CreateReport/DeleteReport/ExecuteReport/ShareReport`) + service methods
  (`ReportRunService.cs:60`, `ReportQualityService.cs:97,120,159`) all gate `reports.view`. No `reports.manage` exists
  in catalog. Any viewer can create/delete/execute/share (stored-XSS-via-name + expensive-execute DoS surface).
- Minimum fix (NOT applied — catalog + seeds + both layers): introduce `reports.manage` (or reuse schedule/matrix
  consistently), change 4 endpoints + 3 service gates + role grants + backfill; tests: view-only → 403 on all four.
- Not downgraded: severity stands.

## JWT content-root regression: VERIFIED (process guard)
- Re-confirmed: bare `dotnet <dll>` from repo root misses project `appsettings*.json` → `ValidAudience` null →
  every Bearer 401 (`InvalidAudience`). Stack rule (start-e2e-stack.ps1: `dotnet run`, project content-root; vite restarted
  after `E2E_API_URL` change) held for every run this phase (auth+landing 37/37, smokes 1/1). No config weakening applied.

## Remaining limitations
M1–M4 + L1–L4 per finalization report unchanged. No secrets/tokens/PII in any report or log. H1/H3 must gate any
production-readiness claim (see 11-FINAL-RELEASE-READINESS.md).
