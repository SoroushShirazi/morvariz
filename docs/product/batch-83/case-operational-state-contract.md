# Batch83 — Case Operational State Contract

Read-only derivation rules for `CaseOperationsService.GetOverviewAsync`.
Every field names its source; missing data renders as missing, never guessed.

## Identity (source: `CaseDetails`)

caseId, caseNumber, status, priority, clinicId, assignedMembershipId,
dueDate, createdAtUtc — verbatim. `writesBlocked` = org missing or
Suspended (from `IOrganizationStore`, not a permission).

## Stage (derived label, precedence order)

1. case Draft/Submitted → `Intake`
2. case Cancelled/Rejected → `Closed`
3. case Completed → `Done`
4. any open task Kind=Rework → `Rework`
5. Fail inspection without rework → `QualityAttention`
6. any open task → `Production`
7. any Active handoff → `ReadyForProduction`
8. live shipment Ready/HandedOver → `Logistics`
9. else → `Design`

A stage is presentation only; subsystems keep their own states.

## Sections (each independently permission-gated; denied → `unavailable`)

| Section | Source | Cap |
|---|---|---|
| assets | `ICaseAssetLinkStore.ListAssetsForCase` | 25 newest |
| handoffs | `DesignHandoffService.List` | 10 newest |
| production | `ProductionService.SearchTasks` (open + completed + rework) | 25 / 5 / 25 |
| quality | `ProductionService.ListInspections` (last 3 + all fails w/o rework) | unbounded case list, take 3 |
| reviews | approvals list + revision list (open count, latest decision) | full case lists |
| tickets | `SupportDeskService.Search` (open statuses) | 25/10 |
| shipments | `ShipmentService.ListByCase` | 10 |
| finance | `FinanceService.Search` (per-currency outstanding, never mixed) | 25/10 |
| inventory | movements total + active reservations (pageSize=1 counts) | counts only |

## Blockers (deterministic, from domain guards)

- `task-blocked` (blocking): task Status=Blocked. Resolvable: tasks.update.
- `rework-missing` (blocking): Fail inspection with no rework row.
  Resolvable: tasks.create. Mirrors the domain's idempotent rework rule.
- `shipment-failed` (blocking): live shipment Status=Failed.
- `review-open` (attention): open revision requests > 0. Not blocking —
  the domain never gates production on reviews.
- `no-source-asset` (attention): Accepted case, zero linked assets.
- `production-without-handoff` (attention): open tasks but zero Active
  handoffs. Informational — production does not require handoffs.
- `newer-version` (attention): latest asset version exceeds every Active
  handoff version.
- `tickets-open` (attention): open support tickets > 0.

Severity rule: only conditions that stop an authorized domain transition
are `blocking`; everything else is `attention`. Permission failures are
never blockers — they produce `unavailable` sections instead.

## Next actions (permission ∩ state ∩ writable)

Each action: key, label, allowed, reason (missing perm / suspend /
state), required perm, href to the owning UI. Actions NAVIGATE; the
owning section executes (no duplicate transition paths). Start/complete
suggest per open task (≤5); start notes the assignee/dependency
requirement in its reason when state-gated.
