# Database Target Verification Design (Critical Safety Design — Unbuilt)

Status: DESIGN ONLY. No code, no scripts, no DB writes in this phase. Existing guards (`Restore-Verify` target refusal, `--migrate` explicit flag, install-time connection-string parameter) are reused as patterns, not modified.

## A. Verification requirements (every future write path must establish ALL of these)

1. Actual SQL Server instance (`@@SERVERNAME` + version, not the connection-string hostname alone). 2. Actual database name via server metadata (`SELECT DB_NAME()` in target context + `sys.databases` listing). 3. Expected environment label (dev/test/staging/scratch/prod — from an explicit operator declaration, cross-checked, never inferred from the name alone). 4. Expected database identity (declared name must equal metadata name, byte-for-byte, case-insensitive compare with explicit collation note). 5. Connection-string source (which file/env var supplied each part; secrets redacted in all records). 6. Effective application configuration (resolved `ConnectionStrings:Default` value as seen by the host, logged redacted). 7. Migration target (pending list from `dotnet ef migrations script` vs `__EFMigrationsHistory` count+latest on the TARGET). 8. Explicit permit for the operation type on that target (migration/backup/restore/seed each carry their own allow rule — a backup permit is not a migrate permit).

## B. Fail-closed rules (refuse = hard error + nonzero exit; warnings never suffice for these)

Missing identity; name mismatch (declared vs metadata); ambiguous environment (conflicting labels/sources); config-source conflict (two sources disagree); resolved instance ≠ expected instance; target IS Development (absolute ban on writes/migrations); target not on the explicit allow-list for THIS operation type; verification itself cannot complete (unreachable server, insufficient `VIEW` metadata permission). No silent fallback, no "closest match", no interactive default-accept.

## C. Dev protection (defense in depth — none claimed as already implemented beyond what exists)

Layer 1 (verified existing): Dev is never a default anywhere (all tooling requires explicit names). Layer 2 (design): pre-write identity gate (Section A) in every future write path, Dev name on a hard block-list. Layer 3 (design): environment allow-lists per operation (`--migrate` only on allow-listed names; everything else refuses). Layer 4 (design): separate credentials with `db_datawriter`-scoped logins for staging (least privilege; today's Windows-integrated admin access is broader than needed — recorded, not changed). Layer 5 (design): deployment-stage authorization (migration step needs explicit human approval per release). Layer 6 (design): migration-command guards (refuse `--migrate` without a verified pre-migration backup artifact on record). Layer 7 (design): audit logging of every gate decision (allow AND deny) with timestamp, actor, target identity, and operation. Layer 8 (existing, keep): Test-harness isolation (connection-string env override + Respawn reset) stays the ONLY automated writer — its Dev-blindness comes from never defaulting to Dev, preserved as-is.

## D. Test strategy (synthetic, isolated — specified here, NOT executed in this phase)

Positive: correct Scratch target (declared==metadata, on allow-list → proceed); correct isolated Test target via harness (existing behavior, keep covered). Negative: unexpected DB name; unexpected SQL instance; missing identity; conflicting env config; Dev target (must refuse); connection failure; unavailable metadata; unauthorized operation type (backup permit ≠ migrate permit). Each future test asserts: nonzero exit / thrown guard, zero writes (pre/post row-count + schema-version probes), no secret leakage in output, audit record written. Execution environment: isolated scratch instance + synthetic DBs only; the Batch 58 scripts' own guard tests are the pattern (they were executed there; this design generalizes it).

## E. Future implementation boundary

Later phase may implement: a `Confirm-DatabaseTarget` PowerShell function (read-only probes + allow-list + explicit refuse paths) shared by backup/restore/migrate wrappers; negative/positive Pester-style tests against scratch; audit-log sink (file JSONL beside artifacts). Explicitly NOT in scope of any near-term phase: automatic credential rotation, per-tenant connection multiplexing, online re-seeding, production guardrails (those need the staging host + ownership decisions first).
