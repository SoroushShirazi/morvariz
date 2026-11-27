# Historical Data Trustworthiness

Classification: VERIFIED (append-only sources) | DECISION REQUIRED (retention/purge)

Trustworthy: `CaseEvent`/`CaseRevision`/`CaseNote` (immutable rows, no edit/delete paths), task history (status notes + events), inspection records (append-only verdicts; fail preserved), approvals + pins + revision lifecycle (terminal states, no reopen), asset versions (chain, no mutation), audit events (UQ EventId, no update/delete API), outbox/job history (terminal dead-letter rows retained). Timestamps are UTC `DateTimeOffset` at write time; no `UpdatedAt`-as-history anywhere in read models (server-recomputed or event-sourced).

Incomplete by design (not defects): no pre-M59 terminal-classification backfill exists or is proposed (`UpdatedAt` never reinterpreted); no SLA/business-hour derivations; audit retention windows open (ADR-0013/0018 Proposed); no purge jobs (decision open — `DEL: never physical` stands). No guessed timestamps, no reconstructed transitions, no unapproved lifecycle-history migration (none performed).
