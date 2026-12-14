# ADR-0014 — Secrets, Environment Config & File Security

- **Status:** Accepted (scoped: Options+ValidateOnStart, env + user-secrets for local dev, zero secrets in repo) · **Date:** 2026-10-19 · **Approved:** owner A5 (M03 gate). Still open: vault product, rotation cadence, production secret story.
- **Context/Problem:** Connection strings, signing keys, provider credentials, and webhook secrets must never
  reach git/logs (M00-A6), must differ per environment, and file handling must stay hostile-input-safe (INV-018).

## Options
1. Options-pattern + validation at startup; dev = user-secrets/local env; prod = vault (product to be chosen; see approval item) with env
   fallback documented; file security baked into `IFileStore` (proposal). 2. Secrets in appsettings committed
   "temporarily". 3. One config for all environments.

## Pros/Cons
- Opt1: + fail-fast misconfig, + no secret in repo, + per-env clarity; − vault choice still open.
- Opt2/3: − leak/breach-by-default; rejected.

## Decision (proposal)
Opt1. Rules: `IOptions<T>` + `ValidateOnStart`; every secret from vault/env only; connection strings via
Windows Auth locally, vault-held where passwords exist; webhook/API keys rotatable + revocable (C20);
signed URLs/grants short-lived; storage keys random + tenant-prefixed; filename never a path; sniffed
MIME gates processing; quarantine on scan-fail; redaction before any AI/provider call (with ADR-0020).

## Rationale
Only posture compatible with INV-004/018/023/024 on the current host, without assuming a vault product.

## Consequences
+ Safe defaults everywhere. − Local dev needs user-secrets setup (documented M03); − vault integration is
an explicit later task, not magic.

## Impact on contexts & M01
Cross-cutting (C6/C9/C16/C17/C20 most affected); M01 secret-in-config bans (automation rules) enforceable.

## Risks & mitigations
Secret in logs → key-name denylist in logging pipeline + tests. Missing vault → env-backed path documented,
rotation runbook covers both.

## Validation
M03: startup-validation tests, secret-scan ( committed-tree grep + CI secret scan when remote exists), traversal/MIME tests (M07).

## Needs owner approval
Vault product (or env-only with signed risk acceptance); key-rotation cadence; scanner endpoint (with ADR-0009).
