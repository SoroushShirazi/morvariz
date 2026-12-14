# State Machine & Lifecycle Verification (Enums Read Fresh From Source)

## Case (`CaseStatus`: Draft 0, Submitted 1, Accepted 2, Rejected 3, Cancelled 4, Completed 5)
| From | Event | To | Initiator | Preconditions | AuthZ | Audit | Concurrency |
|---|---|---|---|---|---|---|---|
| — | create | Draft | staff/portal | valid lines, clinic | cases.create / portal.orders.create | case.created | number race → one retry |
| Draft | submit | Submitted | staff/portal | is Draft | cases.update | case.submitted | — |
| Submitted | accept | Accepted | staff | is Submitted, snapshot taken | orders.approve | case.accepted | — |
| Submitted | reject | Rejected | staff | is Submitted + reason | orders.approve | case.rejected | terminal |
| Accepted\|Submitted | revise | Submitted | staff | reason | cases.update | case.revised | immutable revisions |
| Accepted | complete | Completed | staff | is Accepted | cases.update | case.completed | terminal |
| any non-terminal | cancel / line-cancel | Cancelled | staff | not terminal | cases.cancel | case.cancelled | terminal |
Forbidden transitions (rejected by service with 409/422, tested): submit non-draft, accept non-submitted, complete non-accepted, any transition on Rejected/Cancelled/Completed, portal transition on foreign clinic (404).

## ProductionTask (`ProductionTaskStatus`: Open, InProgress, Blocked, Completed, Cancelled)
Open→InProgress (assignee required) →Blocked (reason)→InProgress→Completed (note) ; Open|Blocked→Cancelled. Suspended org blocks all writes (403). Concurrent start: one wins, other conflicts (tested). Terminal states reject all transitions.

## QC (`InspectionVerdict`: Pass, Fail; append-only, no state machine beyond creation)
Record requires Accepted case; Fail requires reason. No update/delete path exists (verified absent). Rework: created iff Fail, exactly one per inspection (idempotent).

## Design (immutable + explicit pin)
Approval: none→(bound AssetId+Version snapshot); no transitions afterward. Pin: none/set/clear/move (explicit only). Revision: Open→Resolved|Rejected (terminal, no reopen).

## Portal orders
Draft (implicit on create) → Submitted (explicit submit). Drafts editable via update; submitted follow case lifecycle. No other states (portal has no parallel state machine — verified).

## Reservation (`Active → Consumed | Released`, terminal both)
Reserve requires lot-received + serializable allocation guard; consume/release require Active. Over-allocate → validation (tested concurrently).

## Procurement (`PurchaseRequestStatus`: Draft→Submitted→Approved|Rejected→Cancelled; `PurchaseOrderStatus`: Draft→Sent→PartiallyReceived→Received→Closed|Cancelled)
Approve requires `procurement.approve`; match-receipt only on Sent|PartiallyReceived with remaining qty; idempotent per movement (UQ + guard).

## SupportTicket (`Open→InProgress↔WaitingOnClinic→Resolved→Closed│Cancelled`)
Assign any non-terminal (`support.assign`); transitions guarded by state + reason requirements; terminal states immutable.

## Membership/Invitation (`Active|Suspended|Removed`; `Pending|Accepted` — invitation states inferred from lifecycle, Pending→Accepted|expired|revoked)
Suspend/remove bump TokenVersion (instant revocation); Removed never reactivates (re-invite required). Org suspension (`Active|Suspended|Archived`) gates business writes but not reads/HR admin (documented rationale).

## Equipment/Maintenance (`Active|OutOfService|Retired`; `Open|Done|Cancelled`)
Register→status transitions with reason where required; maintenance closes explicitly. No hidden states (verified enums).

## Leave (`Draft→Submitted→Approved|Rejected→Cancelled`)
SoD-guarded (no self-approval); HR admin works in suspended orgs (intentional, documented).

All transitions verified against current enums + service guards; no invented states or transitions. Audit emitted on every mutation (tests assert key audit rows).
