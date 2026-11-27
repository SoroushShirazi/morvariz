# Phase 34 — Readiness model

## Decision model

| Decision | Meaning |
|---|---|
| `Ready` | Every evaluated dimension passed. |
| `ReadyWithWarnings` | No blockers and no Unknown; warning/not-applicable dimensions exist. |
| `Blocked` | At least one blocking source fact. |
| `Unknown` | No current blocker, but at least one required source cannot answer. |

`Blocked` outranks `Unknown`; `Unknown` outranks warnings.

## Stages

### Preparation

Evaluates production identity, dependencies, schedule, materials, operator,
workcell, quality and equipment. Traveler is `NotApplicable` because no source
exists, with an explicit warning. Material requirements are evaluated when
recorded; if none are recorded, materials are `NotApplicable` with a warning.
It does not assert execution release.

### Execution

Re-evaluates the same dimensions and additionally requires Traveler release and
a recorded material requirement set. Traveler remains `Unknown` (Phase 31 is
absent). Materials with no recorded requirement stay `Unknown`; recorded
requirements are evaluated against authoritative Inventory stock, lots,
reservations and issued material. Execution readiness cannot become Ready while
Traveler is missing. This is intentional.

## Dimensions and authority

| Key | Pass | Warning | Blocked | Unknown | Source |
|---|---|---|---|---|---|
| production | accepted case + non-terminal task | — | non-accepted case, blocked/terminal task | — | Case / ProductionTask |
| dependencies | no predecessor or all Completed | — | predecessor not completed/missing | — | TaskDependency |
| schedule | current published allocation matches case | allocation window elapsed; no allocation in Preparation | no allocation in Execution; case mismatch | — | Scheduling |
| traveler | — | — | — | no Traveler domain in Execution | Phase 31 (absent) |
| materials | all active requirements covered by eligible stock, task reservations or issued material | — | shortage, missing item, unit mismatch, no eligible lot | no requirement recorded in Execution; Inventory unavailable/missing read | ProductionMaterialRequirement (planned quantity) + Inventory stock/lots/reservations/issues |
| equipment | Phase 32 Eligible | RequiresReview | Ineligible/Restricted | lookup failed or equipment.read missing | Phase 32 |
| operator | assigned active member; skill held when required | unassigned; actor lacks tasks.update in Preparation | inactive/foreign assignee; missing required skill; actor lacks tasks.update in Execution | — | Identity |
| qualification | required skill verified | — | required skill but no assigned operator | — | Identity |
| workcell | allocation workcell active and branch-compatible | — | missing/inactive or branch mismatch | — | Enterprise |
| quality | no active case/task hold | — | active hold | — | Quality |
| data-integrity | references resolved | — | — | — | Orchestration |

## Material coverage policy

`MaterialReadinessPolicy` classifies each requirement from source facts:

- `Covered`: stock + task reservation remaining + open issue remaining meets the
  required quantity.
- `Shortage`: coverage is below the requirement.
- `NoEligibleLot`: `EligibleLot` policy is required and no accepted, unexpired,
  unblocked lot is available (unless reservations/issues already cover it).
- `MissingItem` / `UnitMismatch`: the Inventory item or unit cannot satisfy the
  requirement; no conversion is invented.

Stock availability for lot-tracked or expiry-controlled items is computed only
from accepted, non-expired, non-quarantined lots in the case branch (or all
locations when the case has no branch). Quarantine locations are excluded.

## Source attribution

Every dimension returns `SourceDomain`, optional `SourceReference`,
`RequiredAction` and detail lines. The UI displays all of them. A blocker without
a source reference is still a blocker, not a resolved item.

## Revalidation points

- Every readiness request re-reads source records.
- The workbench has an explicit `Re-evaluate` action.
- Source-domain execution commands (task start/complete, issue, equipment,
  quality) remain responsible for their own revalidation. Phase 34 does not
  bypass them.
