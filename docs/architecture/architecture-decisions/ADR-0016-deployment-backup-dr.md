# ADR-0016 — Deployment, Backup, Restore, DR & Environments

- **Status:** Proposed · **Date:** 2026-10-19.
- **Context/Problem:** No remote/CI is known (Q8 open); the only proven target is this Windows + SQL 2019 host.
  Yet slices must be deployable, and backup/restore must be drilled (M23/M25), including the file store (ADR-0009).

## Options
1. Single-host ASP.NET Core deployment (Windows Service/IIS) + SQL Agent full+log backups + file-store snapshots;
   Dev/Test/Prod as separate DBs (+store roots) on the same engine first; runbooks + restore drills (proposal).
2. Container/K8s platform now. 3. Backups "later".

## Pros/Cons
- Opt1: + matches existing infra, + one proven backup chain, + drills possible immediately; − single-host SPOF
  (documented, RPO/RTO set with owner), − per-tenant restore = tenant-scoped export, not engine PITR per tenant.
- Opt2: − no host/expertise evidence, fashion-tech; rejected until need.
- Opt3: − data-loss roulette; rejected.

## Decision (proposal)
Opt1. Environments: `Development` (local, Windows Auth, seeded synthetic data), `Test` (dedicated DB, clean
seeds, mirrors prod settings), `Production` (hardened config, vault/env secrets, no seeds). Deploy = versioned
artifact + migration plan (apply on deploy with backup first; destructive = backfill + rollback script reviewed).
Backup: DB full + transaction-log (PITR), file-store versioned snapshots, outbox/audit included. Restore drill in
M23 (timed, documented) and M25 (release gate). RPO/RTO proposed after first drill, approved by owner.

## Rationale
Only plan executable on proven infra; makes M25 "backup restore tested" literally true.

## Consequences
+ Recoverable from day one. − Host SPOF stays until owner funds redundancy (explicit risk, not hidden).

## Impact on contexts & M01
All (migrations per ADR-0007, retention per ADR-0018, health per ADR-0013).

## Risks & mitigations
Migration-on-deploy failure → backup-first + tested rollback. Store/DB skew → reconcile job (ADR-0009).

## Validation
M23: timed restore to an isolated DB + file root, checksums vs manifest; M25: gate sign-off.

## Needs owner approval
Deploy target + hosting account; RPO/RTO; backup schedule/retention; CI/remote story (Q8); redundancy roadmap.
