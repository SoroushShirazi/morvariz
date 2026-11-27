# ADR-0010 — Domain Events, Integration Events, Outbox & Inbox

- **Status:** Accepted (mechanics; external broker excluded unless a new ADR with measured justification) · **Date:** 2026-10-19 · **Approved:** owner A7 (M03 gate).
- **Context/Problem:** Cross-context reactions (QC block, auto-tasks, allocations, notifications) must survive
  crashes without distributed transactions, and duplicates must be harmless (INV-012). No Kafka (master prompt).

## Options
1. Transactional outbox in the same SQL DB + in-process dispatcher + relay worker for integration events;
   inbox/dedupe store for inbound webhooks (proposal). 2. Direct in-process calls only. 3. External broker now.

## Pros/Cons
- Opt1: + exactly-once effect via idempotent consumers, + crash-safe, + no new infra; − relay lag (ms-scale),
  − outbox table growth (retention job).
- Opt2: + simplest; − lost work on crash, no retry/dead-letter story.
- Opt3: − ops + cost before need; rejected (revisit only on measured M24 evidence).

## Decision (proposal)
Opt1. Same-transaction: AR change + outbox row(s). Relay worker publishes integration events (envelope per
`domain-events.md`) to in-process handlers now, transport-agnostic later. Consumers keep handled-`eventId`s
per group. Inbox: inbound carrier/payment webhooks recorded by provider-event-ID BEFORE processing (INV-012/014).
Completeness process: G-01 catalogue gaps filled by owning slices (each new event needs envelope + I-rule + test).

## Rationale
Only crash-safe design available on current infra; keeps "extract a module later" option (ADR-0001).

## Consequences
+ Reliable reactions; + visible dead-letter. − At-least-once everywhere: every consumer MUST be idempotent +
order-tolerant (review-enforced).

## Impact on contexts & M01
Implements envelope + catalogue mechanics; producer fix D-01 already applied. No M01 semantic change.

## Risks & mitigations
Poison messages → bounded retries + dead-letter + alert (never silent drop). Outbox bloat → partitioned
retention (ADR-0018). Ordering assumptions → banned by review except explicitly ordered groups.

## Validation
M08/M15: kill-mid-publish crash tests (effect applied once), duplicate-delivery tests, dead-letter visibility tests.

## Needs owner approval
Outbox/relay mechanics as specified; any future external broker (new ADR + measured justification).
