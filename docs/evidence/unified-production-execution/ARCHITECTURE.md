# Phase 34 — Architecture

## Ownership boundary

Phase 34 is an **orchestration layer**; its readiness and workbench paths are
read-only. It owns:

- readiness decisions and explanations,
- cross-domain source attribution,
- workbench/queue projections,
- a bounded execution timeline,
- the production-planning material requirement source (planned quantity/unit/lot
  policy), which is not an inventory reservation or stock ledger.

It does **not** own or copy:

- Case/ProductionTask/ProductionOperation state,
- schedule plans or allocations,
- equipment status, eligibility, calibration or restrictions,
- inventory quantities, lots, reservations or movements,
- quality holds or inspection outcomes,
- operator grants or qualifications.

Every source fact is read through its Application-layer store/service. The only
new persistence is the production-owned `ProductionMaterialRequirement` table
(M111) plus a read method on the scheduling store. No inventory, equipment,
quality, scheduling or execution-attempt table was duplicated.

## Source-of-truth flow

```
ProductionTask/Case ────────┐
TaskDependency ─────────────┤
Checklist/Operation ────────┤
ProductionMaterialRequirement┤
SchedulingStore ────────────┼──► ProductionExecutionService ──► readiness dimensions
EquipmentCenterSvc ─────────┤                                  queue / workspace / timeline
QualityHoldStore ───────────┤
Inventory stock/lot/reserve ┤
Inventory issue/consumption ┤
Membership/Skill ───────────┘
```

The service evaluates live facts at request time. It does not claim a cached
readiness result is current. `evaluatedAtUtc` is the point-in-time boundary.

## Process-manager decision

No durable process manager or readiness snapshot was introduced. The current
workflow has no multi-step cross-domain transaction requiring one; all
readiness questions can be answered from current source records. A snapshot
would immediately become a second, stale source of truth. If future execution
commands require coordination, the prompt's durable process fields can be
added with explicit revalidation and outbox semantics.

## Failure behavior

| Source | Behavior |
|---|---|
| Task/Case missing or foreign | blind not-found |
| Caller lacks `tasks.read` | forbidden |
| Equipment read permission absent | equipment dimension Unknown |
| Equipment lookup fails | dimension Unknown |
| Scheduling allocation absent | Warning (Preparation) / Blocked (Execution) |
| Traveler absent | NotApplicable (Preparation) / Unknown (Execution) |
| No material requirement recorded | NotApplicable (Preparation) / Unknown (Execution) |
| Material requirement shortage/ineligible lot | Blocked with requirement detail |
| Inventory read permission missing | Materials Unknown |
| Quality hold active | Blocked |
| Source record archived/missing dependency | Blocked or Unknown with explanation |

Unknown is never converted to Ready. Multiple blockers are returned together.

## Security

- Route `orgId` must equal the server-side membership context.
- Task and case are rechecked for tenant ownership.
- Branch context is enforced when both the caller and case have a branch.
- Equipment evaluation runs through Phase 32 authorization.
- Quality holds are read through Quality authority; Phase 34 has no release path.
- No client-supplied actor identity is trusted.

## Consistency and concurrency

Readiness is not a transaction that mutates source domains. It can be stale
between evaluation and any later execution command; therefore every execution
command remains responsible for source-domain revalidation. Phase 34 exposes
`POST /readiness/tasks/{id}/revalidate` for an explicit refresh, but no command
in this slice starts, pauses or completes production.

## UI

`/org/{orgId}/execution-center` provides Overview, My work, All work and
Blockers plus a task workspace with readiness dimensions, schedule, operations,
checklist, dependencies, quality, actual linked material movements and timeline.
It is responsive, localized fa/en/ar/de, and uses existing design primitives.
