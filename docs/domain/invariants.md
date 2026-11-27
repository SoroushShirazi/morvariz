# Domain Invariants — Morvariz

**Authority:** this file owns *non-violable rules*. Every INV has an ID; code, tests, and reviews
cite the ID. Enforcement column = where it MUST be enforced (App/Domain service + tests).
`[C]` confirmed · `[P]` proposal. Severity: **BLOCKER** (must hold from first slice) or **GUARD**
(phase-gated, noted per INV).

## I. Isolation, authorization, audit
- **INV-001 Tenant scope is total [C, BLOCKER].** Every query/command/job/cache key/file/event/report/export
  carries the tenant from authenticated membership — never from request body alone. Enforcement: membership
  resolution at API boundary + mandatory `tenantId` predicate + cross-tenant IDOR tests (API, file, report,
  export, job). *Ex. fail:* user of tenant A GETs case of B → 404 (not 403, no existence leak), audited.
- **INV-002 No cross-context table access [C, BLOCKER].** A context reads another's data only through that
  owner's query/service contract, referencing opaque IDs. Enforcement: architecture tests (M03) + review.
  *Ex. fail:* report joins stock tables directly → rejected in review even if it "works".
- **INV-003 Default-deny + server-side guards [C, BLOCKER].** UI hiding is not authorization. Every state
  transition, file grant, export, override, and external send checks permission server-side. *Ex. fail:*
  forged `ReadyForDispatch` call without `quality.inspect` → 403 + audit, no state change.
- **INV-004 Sensitive operations are audited with reason [C, BLOCKER].** Role changes, tenant changes,
  transitions, price/finance changes, stock adjustments, QC overrides, workflow publish, file access/export/
  deletion, AI actions, credential and subscription changes → Audit (21) with actor/scope/action/resource/
  time/correlation/outcome. *Ex. edge:* bulk import of 500 lines → one audited batch + per-row error report,
  not 500 silent writes.

## II. Case / Order / Catalog integrity
- **INV-005 Snapshots freeze history [C, BLOCKER].** At order confirmation: price, spec, tooth selection,
  clinic, and catalog-version refs are copied onto Order/OrderLine. Later catalog/price edits never mutate
  confirmed lines or issued invoices. *Ex:* price list v3 activates; order confirmed under v2 still invoices v2.
- **INV-006 Single active price window [C, GUARD→M05].** One active price per (product, clinic-scope, date).
  Overlapping effective dates rejected. *Ex. concurrency:* two managers activate overlapping lists → one wins, other 409.
- **INV-007 Critical QC fail blocks [C, GUARD→M12].** A failed critical criterion blocks stage/instance advance;
  only `quality.override` + reason + audit unblocks. *Ex:* margin fail → dispatch impossible until pass/override.
- **INV-008 No download before scan-pass [C, GUARD→M07].** Asset bytes downloadable only in `Available`
  via short-lived authorized grant. *Ex:* dentist link clicked during `Scanning` → 403 + retry-after-scan notice.
- **INV-009 Approvals bind exact versions [C, GUARD→M10].** Approve/Reject/ChangesRequested reference
  `designRevision + assetVersion`; vague approvals rejected. *Ex:* approval of "latest" without version → 422.
- **INV-010 No real-patient identity in v1 [C, BLOCKER].** Patient Reference is opaque; national IDs, full names,
  medical records rejected at validation. Tests/seeds use synthetic data only. **[S]** any clinical-data
  expansion needs expert + legal review first.

## III. Concurrency, idempotency, versioning
- **INV-011 Optimistic concurrency on roots [C, BLOCKER].** Aggregate roots carry `rowversion`; concurrent
  writers → one 409 with fresh state, no lost update. Applies to: ownership transfer, case accept, stage
  transition, stock consume, payment allocation, subscription change. *Ex:* double Accept → single Order.
- **INV-012 At-least-once + idempotent consumers [C, BLOCKER].** Events/webhooks/jobs may redeliver; consumers
  dedupe by event ID / provider event ID / idempotency key. Duplicate payment webhook ⇒ ONE allocation;
  duplicate stage event ⇒ NO double transition. *Ex:* carrier webhook ×3 → single POD + 2 deduped receipts.
- **INV-013 Ledger truth for stock [C, GUARD→M13].** Balance is derived from append-only transactions; no
  direct balance edits. Reserve→consume/release transitions keep consistency; negative stock follows policy
  (default **[P]**: reject unless explicit backorder policy per material). *Ex:* race on last lot → ledger
  serializes; loser gets `stock.insufficient`.
- **INV-014 Financial documents immutable once issued [C, GUARD→M15].** No in-place edits of issued
  invoices/credit notes/payments; corrections via credit-note/refund workflows. Duplicate financial effect
  from retries is forbidden (ties INV-012).

## IV. Money, time, data
- **INV-015 Decimal money [C, BLOCKER].** `decimal` only (SQL `decimal(19,4)` **[P]** precision → M02 lock);
  `float/double` banned for money; rounding policy documented per currency. *Ex:* 3 × 19.99 splits allocate
  to the minor unit with remainder rule — never 0.01 drift.
- **INV-016 UTC + org timezone separated [C, BLOCKER].** Stored timestamps UTC (`datetime2`); business dates
  and SLA use organization timezone + calendar. Daily KPIs without timezone are invalid designs.
- **INV-017 Published versions immutable [C, BLOCKER].** Workflow versions, checklist versions, option schemas,
  price-list versions: once published/active, never edited in place — new version only. Old instances keep
  their bound version. *Ex:* editing live checklist mid-production → rejected; v4 created instead.
- **INV-018 Filenames are hostile [C, GUARD→M07].** Filename never treated as path; content-type sniffed,
  not trusted from extension; CAD/3D bytes untrusted. Traversal/polyglot probes → quarantined + logged.
- **INV-019 Retention honors references [C, GUARD→M23].** Delete/purge requires authorization + audit +
  reference check (cases, files, finance, audit). Legal holds block purge. *Ex:* purge asset linked to open
  NCR → blocked with blocker list.
- **INV-020 Honest delivery states [C, BLOCKER].** `sent ≠ delivered ≠ read`; provider outage yields
  `failed`, never fake success. Applies to notifications, webhooks, carrier tracking, AI tool calls.

## V. People, ownership, automation/AI
- **INV-021 Last-owner + suspension invariants [C, GUARD→M04].** Removing the last active owner rejected;
  suspended/removed membership loses access per policy (incl. tokens/jobs re-scoped). Concurrent ownership
  transfers serialize (INV-011).
- **INV-022 Exports are scoped + licensed [C, BLOCKER].** Every export checks `*.export` permission + tenant
  scope; formula-injection-safe; large = async job with authorized download. *Ex:* accountant exports another
  clinic's ledger → denied + audited.
- **INV-023 Platform blindness by default [C, BLOCKER].** Platform operators see health/subscriptions, NOT
  case file contents, unless a granted, audited support path allows it.
- **INV-024 Automation least-privilege + gates [C, GUARD→M18].** Rules run with explicit permission context;
  finance/sensitive/external actions need approval gates; loops auto-pause; secrets never in rule config.
- **INV-025 AI proposals, not silent writes [C, GUARD→M20].** AI retrieval permission-scoped + redacted;
  write/tool actions are proposals; sensitive execution needs `ai.approve-actions`; injection screened;
  budget/quota enforced; outage ⇒ degraded/fallback, never fabricated facts. No clinical auto-advice **[S]**.

## VI. SQL Server 2019 compatibility note [C constraint]
Persistence designs MUST use only features available in SQL Server 2019 (15.x): `datetime2`, `decimal`,
`rowversion`, `uniqueidentifier` + `NEWSEQUENTIALID`, system-versioned temporal tables (2016+, candidate),
JSON functions (2016+), filtered/covering indexes. **Forbidden without explicit M02 ADR:** 2022+ features
(e.g., `DATETRUNC`, `GENERATE_SERIES`, ledger tables, `JSON_OBJECT` strict-mode dependencies, T-SQL novelties
past 2019). Compatibility level and EF Core provider choice are locked in M02.

## Enforcement matrix (first slices)
| INV | Unit test target | Integration/API target |
|---|---|---|
| 001 | scope-resolution logic | cross-tenant IDOR matrix (20 acceptance scenarios §16) |
| 003,007,009 | guards, transition table | 403/409/422 contract tests per machine |
| 005,006,014,015 | snapshot/pricing/allocation math | history-stability tests after catalog change |
| 011,012,013 | concurrency/idempotency handlers | parallel Accept/consume/duplicate-webhook tests |
| 008,018 | filename/scan policy | upload-attack + premature-download tests |
| 004,022,023 | audit/redaction helpers | tamper/export/operator-blindness tests |
