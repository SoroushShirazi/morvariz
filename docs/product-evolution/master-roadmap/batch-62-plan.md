# Batch 62 Plan — Notification & Automation Engine

Objective: tenant-aware notifications + deterministic automation with explicit boundaries — ONLY on Batch 61-verified workflows. Starts from the Batch 57 finding (no engine exists; strings only) and Batch 62 program phases.

Scope: audit existing outbox/event/relay/consumer behavior (already green) → design notification architecture (in-app records first; NO external channels without provider + approval) → design automation (trigger/condition/action/rule/execution/result/retry/idempotency/audit/tenant/perm/enable-disable; loop/duplicate/cross-tenant/unauthorized-action/unbounded-retry guards) → small internal non-destructive use cases only (no financial/clinical/irreversible/external actions without explicit authZ + safeguards) → tests (duplicates, retry, dead-letter, invalid/disabled rules, cross-tenant, unauthorized, suspension, loop prevention, concurrency, recovery).

Constraints: no second queue/event bus/notification system (extend `IOutboxWriter`/relay/registries); no duplicate business workflows; automation drafts stay advisory until the engine + gates exist. Effort: design M (2–4 day range); implementation M–L per use case (only approved ones); tests M. Dependencies: 61-verified workflows (hard gate). Decisions: provider for any external channel; loop-bounds policy; action allowlist approval.
