# Product Issue Register (Batches 36–52 Consolidated)

Severity: P0 Critical | P1 High | P2 Medium | P3 Low | ENHANCEMENT | DECISION REQUIRED | EXTERNAL BLOCKER. No severity upgraded without evidence.

## P1 — High (fixed in-batch)

| ID | Source | Evidence | Module / role | Repro | Expected / actual | Impact | Fix + regression test |
|---|---|---|---|---|---|---|---|
| P1-01 | Batch 52 internal validation (new) | REPRODUCED DEFECT: 3 failing tests pre-fix, 3 passing post-fix | ProductionService, SupportDeskService, StudioService, TaskSavedViewService, PortalService.PostMyNoteAsync; all roles with write perms | Suspend org → CreateTask/RecordInspection/CreateTicket/CreateMeasurement/CreateView/PostMyNote → **succeeded** pre-fix | REQ-ORG-01: suspended org blocks writes / actual: writes succeeded (policy bypass; QC verdicts recordable in suspended org) | Data-integrity + policy: suspended-org containment broken for task/QC/support/studio/portal surfaces | `EnsureWritableAsync` guards (perm → writable → rest) in 5 services; `StabilizationRegressionTests` 3/3 (reads preserved). Full suite 361/361 |

## P2 — Medium (carried, documented; no new evidence)

| ID | Source batch | Status in Batch 52 |
|---|---|---|
| P2-01 AV scanner absent | 49 | Unchanged; decision-gated, no code |
| P2-02 Monitoring ownership/alerting | 49–51 | Unchanged; operator decision |
| P2-03 SaaS billing absent | 45/50 | Unchanged; manual A/R shippable |
| P2-04 Existing-data upgrade path unproven | 50 | Unchanged; staged procedure documented |
| P2-05 Per-org quotas/fairness | 48 | Unchanged; pilot-scale accepted |

## P3 — Low (carried)

Portal write-under-read (gated perm decision); CSP/HSTS (deferred); theme-count copy (docs-only, no UI overclaim found in strings — Batch 52 grep verified); chunk-size warning; receipts client-OpKey (guard exists + rematch covered); `UserManager` ct forwarding (appearance-only); `ShutdownTimeout` (host defaults).

## ENHANCEMENT / DECISION REQUIRED / EXTERNAL

Notifications UI, SaaS entitlements, automation engine, external providers, AI UI, SSO/SCIM, residency, retention/purge, WCAG audit — all NOT IMPLEMENTED by scope; tracked in Batch 50/51 registers, not re-listed as defects. Backup drill P1-01 (Batch 50 register) is infrastructure proof, unchanged, owned by platform.

## Explicit non-issues (verified, closed without code)

- Receipt double-match: already idempotent (`FindByMovement` + UQ; covered `Order_Flow_Lines_Receipt_Matching_Without_Double_Count`).
- Outbox audit loss: disproved — `OutboxWriter.EnqueueAsync` saves immediately; audit rows proven by relay-drain tests.
- `UserAccounts` ct: appearance-only (Identity internals, no hang evidence) — not changed per safe-implementation policy.
- Leave/Membership/Role/Skill/HomeLayout unguarded by suspension: intentional (access administration must survive suspension or recovery is impossible); documented in `workflow-stabilization.md`.
- Frontend type errors: `tsc --noEmit` clean (Batch 52 run).
