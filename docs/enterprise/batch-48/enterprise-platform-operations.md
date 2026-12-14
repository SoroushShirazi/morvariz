# Enterprise Platform Operations

Classification: VERIFIED | PROPOSED

## Operable today without a second portal (VERIFIED)

Org discovery (per-org `GET /orgs/{id}`, audit reads), health (`OpsService.HealthAsync`: DB/queues/storage/service/deployment/backup + 20 recent failures, `audit.read`), subscription/entitlement state (nothing to show — SaaS absent), failed processing (per-org outbox/job depths + dead-letters + `GetRecentFailures`), provider outages (fail-closed senders + `dependency-unavailable`), suspension (`EnsureWritableAsync` blocks writes; reads+audit continue), recovery (retry is explicit operator action in queue workspace; relay/runner dispatch with exp backoff), investigation (`IAuditReader` + CSV export with injection guard).

## Operating rules (IMPLEMENTED policy)

No unrestricted platform admin (no `platform.admin` capability). No second administration portal. No customer-data exposure for operations beyond the org-scoped, permission-gated reads above. Every support action is authorized, tenant-scoped, auditable. Backup remains `unverified` (phase 509) — verify with isolated scratch-restore, never Dev/prod.

## Proposed (needs approval)

Per-org ops rollup view reusing existing `OpsService` per org (iteration, not aggregation), dead-letter triage runbook, cross-org incident view ONLY under an approved group model with explicit grant.
