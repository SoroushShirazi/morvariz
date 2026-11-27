# Phase 35 — Architecture

## Ownership boundary

Phase 35 owns quality decisions and quality records:

- inspection review state and reviewer attribution;
- product quality release requests, decisions and restrictions;
- existing templates, NCRs, investigations, corrective actions and holds.

It does not own Case, ProductionTask, Inventory stock/lots, Equipment status,
Shipment dispatch or customer delivery. Those remain source domains.

## Inspection review architecture

```
Production/Quality inspector
  → QualityInspection (recorded verdict, template/revision pinned)
  → InspectionObservation (optional measured evidence)
  → InspectionReviewService (quality.override, independent reviewer)
  → ReviewStatus Approved/Rejected/ChangesRequested
```

Approval confirms the result. It does not release the product.

For a pinned template, approval checks every checklist item marked
`requiresEvidence` has a matching observation with an evidence asset. A missing
template revision blocks approval rather than silently passing.

## Product release architecture

```
Case ───────────────┐
ProductionTasks ────┤
QualityInspections ─┼──► QualityReleaseService.EvaluateAsync
Nonconformances ────┤       → ReleaseCheckView[]
QualityHolds ───────┤       → Ready / ReadyWithWarnings / Blocked / Unknown
CorrectiveActions ──┘
                    ↓
             QualityRelease (Pending)
                    ↓ quality.override + re-evaluation
             Approved / Rejected
                    ↓ authorized restriction
                Restricted
```

Release checks read live source records. `RequestSnapshotJson` records the
checks at request time; `DecisionSnapshotJson` records the checks re-evaluated
at approval time. Original decisions are never overwritten.

## Source-of-truth map

| Fact | Owner | Phase 35 usage |
|---|---|---|
| Case identity/status | Case domain | release prerequisite |
| Production task completion | Production domain | release prerequisite |
| Inspection result/observations | Quality/Cases | final inspection and evidence |
| NCR lifecycle | Quality | open NCR blocks release |
| Investigation/action verification | Quality | unverified action blocks release |
| Quality hold | Quality | active Case/Task hold blocks release |
| Template/revision | Quality templates | pinned checklist evidence check |
| Shipment/dispatch | Shipment domain | not changed or implied by release |

## Security

- Route `orgId` must equal the caller's membership context.
- Case/task/inspection/release ownership is rechecked server-side.
- Branch context is enforced when both case and caller have a branch.
- Inspection review and release decision/restriction require `quality.override`.
- Release request requires `quality.inspect`; reads require `quality.read`.
- Non-owner inspectors cannot approve their own result. Non-owner requesters
  cannot approve their own release.
- No client-supplied actor identity is accepted.

## Concurrency and history

- `QualityInspection.RowVersion` and `QualityRelease.RowVersion` provide
  optimistic concurrency.
- Review accepts only PendingReview/ChangesRequested.
- Release decision accepts only Pending; restriction accepts only Approved.
- A failed concurrent update returns conflict and preserves the first decision.
- Release records are additive; restrictions do not delete the prior approval.

## Event/outbox status

No Phase 35 event or outbox publication was added. State changes are audited via
the existing `IAuditWriter` and Case history. This is a documented limitation.
