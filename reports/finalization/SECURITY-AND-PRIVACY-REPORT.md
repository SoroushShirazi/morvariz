# Security + Privacy Report

## Verdict
No CRITICAL remote-code-exec/auth-bypass found. Foundations sound (per-request membership+TokenVersion+portal-scope
re-read, blind-404 posture, tenant filters, PortalVisible gates, memory-only bearer, SW never caches /api).
3 HIGH findings: H2 FIXED this phase; H1+H3 open with remediation plans. No production-ready security claim until H1/H3 closed.

## HIGH
- **H1 — `retention.manage` dead (OPEN).** Catalog defines it (`PermissionCatalog.cs:46`); service+endpoints gate retention/
  privacy reviews by `users.manage` (`GovernanceInsights.cs:257`, `GovernanceRecordsEndpoints.cs:249,273,298`). Any user-admin
  can set legal-hold/business-retention + privacy intakes. Remediation: gate to `retention.manage`, seed/top-up roles
  (migration/backfill), keep `users.manage` for user admin only. Tests: `users.manage`-only → 403; `retention.manage` → 200;
  owner bypass logged.
- **H2 — `ExecutiveOverview` unauthenticated-perm (FIXED).** Was `.RequireAuthorization()` with no `perm:` while every
  sibling requires one (`AnalyticsEndpoints.cs:35-42`); portal/low-priv users could read executive KPIs (service has no top
  gate, per-section conditionals only). Fix: `.RequireAuthorization("perm:reports.view")` (this phase, compiled 0 errors).
  Tests: portal token → 403; `reports.view` → 200.
- **H3 — report mutations on read perm (OPEN).** Create/Delete/Execute/Share gated by `perm:reports.view` at BOTH endpoint
  (`AnalyticsEndpoints.cs:183,194,205,252`) and service (`ReportRunService.cs:60`, `ReportQualityService.cs:97,120,159`).
  Any viewer can create/delete/execute/share (integrity + stored-XSS-via-name/filters + expensive-execute DoS). Remediation:
  split to manage-level (no `reports.manage` exists — introduce or reuse schedule/export matrix consistently), change both
  layers + role updates. Tests: view-only → 403 on all four; manager → 200.

## MEDIUM (tracked, not blocking sign-off alone)
- M1 `platform.admin` owner-bypass at handler: currently SAFE (services re-check `SaasPlatformAccess.RequireOperator` /
  `RequireOperatorAsync`; owners without operator config get 403). Fragile: any new `/platform/*` forgetting the service
  check is instantly owner-reachable; no compiler guard. Action: integration test every `platform.admin` route
  (non-operator owner → 403; operator → 200).
- M2 `DevEmailDomain` operator backdoor has no prod guard: fail `ValidateOnStart` if set while `!IsDevelopment`.
- M3 anonymous `GET /deliveries/{id}` capability URL: acceptable iff 128-bit random + PII-free (verified: ids/state only)
  + rate-limited; keep entropy + no-PII contract + log hygiene.
- M4 `Otp:NationalCodePepper` empty default: 10-digit space is rainbow-table-trivial if DB leaks; fail-fast ≥32 chars in
  prod or salted hashing.
- M5–M12 (backend register): PortalCollab validator-as-DTO (validation likely skipped); outbox dispatch-without-claim
  (duplicate handler fire on multi-replica); full-mesh buffering ≤200MB/req (LOH/OOM under concurrency); 500-mapping gaps
  (provider/config errors → 500 not 503/422); EquipmentCenter in-memory Take after load; chatty workspace fan-outs (40+);
  branch service-only (no global filter); manual validator registration drift; two-commit history gaps; poller indexes to verify.

## LOW / INFO (verified good, kept)
- L1 Notification.SetRead RowVersion: keep (single-field idempotent toggle; rowversion guards races; 409 path correct).
- L2 IgnoreQueryFilters + explicit OrgId: correct pattern (no FromSqlRaw; sort allowlisted; paging clamped); add semgrep test.
- L3 CSP/HSTS deferred (documented, same-origin SPA, no iframes) — add per-env CSP + proxy HSTS before external pentest.
- L4 Upload DisableAntiforgery correct (bearer-authenticated; cookie never an auth credential for these routes).
- INFO verified: tenant isolation (global filters + double 403 + blind 404); branch via service + DB re-read (JWT branch
  informational); portal ceiling (3 perms + clinic re-check + PortalVisible + redaction); file allowlist+sniff+tenant keys;
  session (15m JWT + HttpOnly Strict refresh + reuse revocation + TokenVersion per-request + lockout + rate limits);
  no secrets in storage (memory-only bearer; metadata-only persistence); XSS/SQLi/CORS posture; audit append-only + index;
  no frontend telemetry; dev inbox/endpoints double-gated (Development + flag + per-handler 404).

## Remediation status
H2 done + compiled. H1/H3 + M-items: open, each with file:line, repro, fix, and test criteria above/in backend register.
No secrets/tokens/PII in this report.
