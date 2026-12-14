# Technical Debt Register — Morvariz

Living register. Every item has an owner, impact, acceptance reason, review
condition, and suggested resolution. Statuses: `FIX_NOW` / `SCHEDULED_REMEDIATION` /
`ACCEPTED_TRADE_OFF` / `NOT_A_VALID_FINDING`.

| ID | Item | Severity | Status | Owner | Impact | Accepted because | Review when | Suggested resolution |
|----|------|----------|--------|-------|--------|------------------|-------------|----------------------|
| TD-01 | No automated CI (gates are script-based: `scripts/run-e2e.ps1`, `setup-*.ps1`) | MEDIUM | ACCEPTED_TRADE_OFF | Release Eng. | Gates depend on manual execution | Scripts exist, are executable, and were verified green | A hosted runner is approved | Add minimal workflow running `verify`+`build`+unit tests |
| TD-02 | E2E specs with static org suffixes collide with 409 without `E2E_RUN_TAG` | LOW | ACCEPTED_TRADE_OFF | QA | Re-runs in one DB need the runner tag | `run-e2e.ps1 -Tag` namespaces fixtures; new specs use `Date.now()` | Flakes appear in tagged runs | Migrate remaining static suffixes to unique suffixes |
| TD-03 | `src/bin` locked by the dev API (PID lock breaks in-place rebuilds) | LOW | ACCEPTED_TRADE_OFF | Backend | Local rebuilds must use isolated `-o` dirs | Documented workaround works; production unaffected | Dev-loop changes | Documented in Phase 9 report; use `-o` output dirs |
| TD-04 | Compiler warnings (nullable annotations, ~150–180) | LOW | ACCEPTED_TRADE_OFF | Backend | Noise only; 0 errors | No behavior risk; bulk fixes risk regressions | A file is touched for a real fix | Fix warnings file-by-file alongside real changes |
| TD-05 | External delivery honest stubs (email/SMS `delivery=manual`, no SMTP/SSO/ERP/cloud) | MEDIUM | ACCEPTED_TRADE_OFF | Product | No external notifications/SSO/ERP until needed | Faking them would be worse; UI/docs state the truth | A real customer requires one | Implement one provider at a time with contract tests |
| TD-06 | Audit P0 "partner approve silently widens scopes" | — | NOT_A_VALID_FINDING | Integration | None (register stale) | Verified 2026-11-16: registration has a scope picker; approval choices derive from `requestedScopes`; empty approval blocked client- and server-side; see ADR-003 | If `Partners.tsx`/`PartnerService.cs` change | Correct the audit register, not the product |
| TD-07 | Audit P0 "schedule automations can never validate" | — | FIXED (Phase 7) | Automation | Was load-bearing | Time/timezone/weekday inputs added; E2E green | — | Correct the audit register, not the product |

Rules: fix by risk, never for line-count; every fix preserves observable
behavior and ships with regression coverage; no test is weakened to pass.
