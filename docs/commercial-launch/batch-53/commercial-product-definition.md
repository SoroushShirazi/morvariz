# Commercial Product Definition (Initial Release)

Classification: VERIFIED | MANUALLY ADMINISTERED | UNSUPPORTED | NOT INCLUDED | DECISION REQUIRED

Only implemented, suite-green capabilities are listed. Nothing proposed is advertised.

| Module | Status | What customers can use (permissions in parentheses) | Limits / support |
|---|---|---|---|
| Organization management | AVAILABLE | Create org (memberless first), owner admin, branches, ownership transfer (`organization.manage`, `branches.manage`) | No closure path; suspend/reactivate via controlled ops only |
| Clinic portal | AVAILABLE WITH LIMITATIONS | Own-clinic cases/orders/files/notes/approvals (`portal.read`, `portal.orders.create`) | Note-post under `portal.read` (P3 gated); no clinic-to-clinic sharing |
| Case management | AVAILABLE | Intake→accept→revision→complete/cancel, blind-404 isolation (`cases.*`, `orders.approve`) | Post-accept edits via immutable revisions (by design) |
| ProductionTask | AVAILABLE | Lifecycle, dependencies, checklist, comments, saved views (`tasks.*`) | Suspension-guarded (Batch 52) |
| Digital assets | AVAILABLE | Upload (9 types, 200MB, sniffed), versions, attach, download (`assets.*`) | No AV scan (P2 gated); no server mesh parsing |
| 3D Studio | AVAILABLE WITH LIMITATIONS | Point measurements, explicit mm assertion, version-pinned links (`design.*`) | Client-side rendering; no server analysis |
| Design collaboration | AVAILABLE | Threads, revision requests, approval pinning exact versions (`cases.update`) | No annotation overlay entity |
| Approvals | AVAILABLE | Approve/reject with reasons, pinning (`orders.approve`, `cases.update`) | — |
| Manufacturing | AVAILABLE WITH LIMITATIONS | Status tracking, handover/delivery/fail/return | Manual status only; no telemetry/devices |
| Inventory/procurement | AVAILABLE | Stock, reservations (OpKey), receipts, PO lifecycle (`inventory.*`, `procurement.*`) | No per-site stock; no valuation policy |
| QC and rework | AVAILABLE | Inspections (fail-needs-reason), idempotent rework (`quality.*`) | Suspension-guarded (Batch 52) |
| Notifications | NOT AVAILABLE | — | Do not promise; workspace lists are the channel |
| Analytics | AVAILABLE WITH LIMITATIONS | Counts, demand outlook, supplier intel, charts (read perms) | Counted-facts only; no cross-org rollup |
| Automation | NOT INCLUDED | Advisor-only (`CanActivate=false`) | No engine; never auto-acts |
| AI assistance | NOT INCLUDED as product | Backend local-only summaries (unadvertised operator aid) | No external provider; no UI surface |
| External integrations | NOT INCLUDED | CSV import, local PDF render only | No webhooks/providers/devices |

Support expectation: operator-assisted onboarding + documented runbooks; no SLA invented. Every "AVAILABLE" row is suite-green on the current tree (361/361).
