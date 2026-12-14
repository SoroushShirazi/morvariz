# Architecture Improvement Roadmap (Prioritized, No Numeric Scores)

## P0 — Critical
None. No data-integrity, cross-tenant, auth-bypass, or unrecoverable defect found. (The last candidate, `AddNoteAsync` suspension bypass, was FIXED in Batch 57 with regression test.)

## P1 — High value
None outstanding. Conditional items (require a decision or trigger first): Test-DB orphan-table cleanup (needs DBA approval — currently harmless); Kestrel standalone authed-401 follow-up (needs hosted-debug session; ApiFactory wire coverage contradicts a product defect).

## P2 — Medium
1. `ProductionService` breadth watch — split reads from writes ONLY if it grows past current scope. 2. Concrete service deps → ports IF a second implementation ever appears (not before). 3. `UserManager` ct forwarding on next touch of `Stores.cs`.

## P3 — Low
OutboxWriter header comment accuracy; covering indexes only with profiler evidence; `UX_Organization_Name` global scope only on user pain; read-model duplication watch (none observed).

## STRATEGIC (Product/architecture approval required — NOT scheduled)
Parent organization hierarchy; SaaS billing/entitlements; automation engine; server-side geometry analysis; notification system; cross-org analytics; SSO/SCIM; data residency; retention/purge execution; backup scheduler + RPO/RTO; WCAG formal audit; Test-DB rebuild; multi-instance live validation; staging topology + load driver.

Rule: no item moves up without new evidence (reproduced defect, measured bottleneck, or approved requirement). The empty P0/P1 is a finding, not an oversight — it follows from 366 green tests + this audit.
