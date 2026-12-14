# Security & Privacy Requirements — Morvariz

Thin map over normative sources (no duplication): rules → `../domain/invariants.md`,
catalog → `../domain/roles-and-permissions.md`, mechanics → `../architecture/ADR-0004/0005/0014/0017`.
IDs below are for traceability (acceptance-matrix links them).

| ID | Requirement (observable) | Source |
|---|---|---|
| SEC-01 | Tenant data reachable only via own membership scope across API/file/report/export/job/cache/event | INV-001, REQ-SEC-01 |
| SEC-02 | Unknown-tenant/foreign ids answer 404-blind (no existence oracle) | INV-001 |
| SEC-03 | Every sensitive transition checks permission server-side; UI hiding ≠ authZ | INV-003 |
| SEC-04 | SoD pairs enforced (inspect≠override, record≠refund-approve, manage≠publish) | roles §3, M04 |
| SEC-05 | Portal partition: own-clinic data only; internal notes/files unreachable | portal rule |
| SEC-06 | Financial/issued docs immutable; corrections via credit/refund workflows | INV-014 |
| SEC-07 | Optimistic concurrency on roots; races → 409 + fresh state | INV-011 |
| SEC-08 | Secrets/connection-passwords never in repo/logs; rotation + revocation for keys | A5, INV-004 |
| SEC-09 | Audit append-only with redaction; tamper-evident reads; scoped `audit.read` | INV-004 |
| SEC-10 | Uploads: allowlist+size+sniff+quarantine; downloads: scan-pass + short grants + access log | INV-008/018 |
| SEC-11 | Exports licensed per `*.export` + audited + formula-safe; large = async job | INV-022 |
| SEC-12 | Retention purge gated (auth+audit+ref-check+holds) with dry-run first | INV-019 |
| SEC-13 | Platform blindness default; support access granted + audited only | INV-023 |
| SEC-14 | AI: scoped retrieval, redaction pre-provider, proposal-only writes, budgets, evals | INV-025 |
| SEC-15 | Webhooks signed + idempotent + replay-guarded; unsigned/replayed → rejected+logged | C14/C20 |

Threat coverage (regression tests, M23 threat model): forged transitions, escalation-by-rename,
traversal/polyglot upload, replayed webhooks, cross-tenant guessing (S10), injection via files/messages,
secret leakage into logs/errors. No compliance marks without formal assessment. **[R]**.
