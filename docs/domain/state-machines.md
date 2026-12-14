# State Machines — Morvariz

**Authority:** this file owns *lifecycles and transition rules*. Code MUST NOT allow a transition
listed here as invalid, and MUST require the listed permission + preconditions server-side.
Statuses are NEVER merged: `CaseStatus ≠ OrderStatus ≠ FinancialStatus ≠ ShipmentStatus ≠
WorkflowStageState ≠ TaskStatus ≠ InspectionResult ≠ ApprovalDecision` **[C]** (Master Prompt §4.1).
`[C]` confirmed · `[P]` proposal · `[S]` needs specialist.

Conventions: **Actor** = role + required permission. **Pre** = precondition. **Fx** = side effects
(events in `domain-events.md`). **Fail** = rejection/failure behavior. All transitions append history
(actor, time UTC, reason, correlation ID) and are concurrency-guarded (rowversion — INV-011).

## SM-1 Case (owner: §4) [C states; guards P]
States: `Draft → Submitted → IntakeReview → {AwaitingInformation ⇄ IntakeReview} → Accepted → InProduction → QualityReview → ReadyForDispatch → Dispatched → Delivered → Closed`, plus `Rejected, Cancelled, OnHold, ReworkRequired, Archived`.

| From → To | Actor (permission) | Pre | Fx | Fail |
|---|---|---|---|---|
| Draft → Submitted | Reception (`cases.create`) | required fields + ≥1 line + tooth selection valid | `case.submitted` | incomplete → 422 + missing-field list |
| Submitted → IntakeReview | system/auto | — | assign reviewer, SLA start | — |
| IntakeReview → AwaitingInformation | Intake (`cases.update`) | missing-item list non-empty | `intake.information-requested`, notify clinic | empty list → reject |
| AwaitingInformation → IntakeReview | Clinic portal / Reception | new files/info attached | version +1 (minor), resume SLA | no new data → stay, warned |
| IntakeReview → Accepted | Intake lead (`cases.assign`+`orders.approve`) | complete + catalog items active + price snapshot taken | create/confirm Order, bind workflow version, `order.confirmed` | order in bad stage accepted → impossible by guard |
| IntakeReview → Rejected | Intake lead (`orders.approve`) | reason required | `case.rejected`, notify | no reason → reject |
| Accepted → InProduction | system (instance started) | workflow instance created | `instance.stage-entered` | no published workflow version → Blocked, alert |
| InProduction ⇄ OnHold | Production mgr (`production.assign`) | reason required | SLA paused with resume stamp | silent hold → rejected |
| InProduction → QualityReview | system (final stage done) | all stages exited | route to QC | open NCR critical → stays blocked |
| QualityReview → ReworkRequired | Inspector (`quality.inspect`) | failed criteria recorded | `rework.created`, `ncr.opened` | fail without evidence → rejected |
| ReworkRequired → QualityReview | Technician (task done) | rework task completed | re-inspection (new Inspection row) | overwrite old result → impossible (append-only) |
| QualityReview → ReadyForDispatch | Inspector (`quality.inspect`) | pass OR permitted override w/ reason | `inspection.passed` / `qc.overridden` (audited) | critical fail w/o override → blocked (INV-007) |
| ReadyForDispatch → Dispatched | Shipping (`shipping.dispatch`) | shipment created | `shipment.dispatched` | dispatch rejected case → guard |
| Dispatched → Delivered | carrier POD / Shipping (`shipping.confirm`) | POD recorded | `pod.recorded`, invoice due-date clock | POD missing → stays Dispatched |
| Delivered → Closed | Finance+CS (`finance.payment.record` view) | delivered + (paid OR terms allow close) | `case.closed` | unpaid against policy → stays Delivered |
| any → Cancelled | Lab mgr (`cases.update` + reason) | reason + financial guard (see SM-7) | compensations (release reservations, credit path) | cancel after dispatch → claim path, not silent |
| any → Archived | system policy | retention age + no open refs (21/6/13 checks) | `retention.executed` | open refs → stays, listed |

## SM-2 Order (commercial; mirrors but never merges with Case) [P]
States: `Draft → PendingApproval → Confirmed → PartiallyFulfilled → Fulfilled → Closed`, plus `ChangeRequested, Cancelled`.
- `PendingApproval → Confirmed` requires `orders.approve` + price/spec snapshot hash stored; post-confirm changes need `ChangeRequested → (new CaseRevision + re-approval)`. Catalog edits never touch confirmed lines (INV-005).
- `Confirmed → Cancelled` past production start triggers finance guard: consumed material/labor → credit-note path, never silent delete.

## SM-3 Workflow Instance & Stage occupancy (owner: §7) [C principles; stage names P]
- Instance: `Created → Running → {Paused ⇄ Running} → {Completed | Blocked | Cancelled}`. Duplicate `stage-entered` events are idempotent (event ID dedup, INV-012).
- Stage occupancy per instance: `Queued → Active → {Blocked ⇄ Active} → Exited{to next}` with entry/exit timestamps. Drag&drop-style jumps are just transition requests: guard + permission evaluated identically.
- Reference stage list (configurable per definition; defaults **[S]**): `Model → DiePrep → WaxUp → Casting/Milling → Sintering → Ceramic/Finishing → Glazing → QC-Gate → Packing`.
- SLA: per-stage target durations + org calendar/timezone; breach → `sla.breached`, escalation task. Pause stops the clock with reason.

## SM-4 Task (owner: §8) [P]
`Open → InProgress → {Blocked ⇄ InProgress} → SubmittedForReview → {Done | Reopened}`, plus `Cancelled`.
- `→ Done` requires completion criteria met (checklist 100% or reviewer sign-off where configured).
- Dependencies: only `Done` predecessors allow start; cycle creation rejected at write.
- Reassign/deadline change appends history; assign to inactive/out-of-tenant member rejected.

## SM-5 Design Approval, version-bound (owner: §9) [C]
`Requested → {Approved | Rejected | ChangesRequested} → (on ChangesRequested: new version → Requested again)`, plus `Expired/Superseded`.
- Binding: every decision references exact `designRevision + assetVersion`; vague approval rejected (INV-009).
- `Rejected` with rework intent auto-creates a rework Task (link preserved).
- Dentist `portal.approve` valid only for own clinic's visible versions; internal-only versions invisible.

## SM-6 QC Inspection + NCR/CAPA (owner: §10) [C]
- Inspection: `Planned → InProgress → {Passed | Failed} → (Failed: NCR opened)`. Rows immutable once decided.
- NCR: `Open → Contained → RootCaused → CorrectiveActive → Verified → Closed`. Severity/category required at Open.
- Critical-criterion fail ⇒ linked instance/stage stays blocked; only `quality.override` + reason + audit unblocks (INV-007).
- Remake: `Requested → Costed(liability per policy) → Approved → LinkedNewCase → Closed`. Fault NEVER auto-assigned; cost split recorded explicitly.

## SM-7 Invoice / Payment / Refund (owner: §13) [C]
- Invoice: `Draft → Issued → {PartiallyPaid → Paid} → Closed`, plus `Overdue, Credited, Voided(pre-issue only)`. Issued rows immutable; corrections = CreditNote (`Draft → Issued → Applied`).
- Payment: `Initiated → Confirmed → Allocated → (PartiallyAllocated → FullyAllocated)`. Duplicate provider events deduped by provider event ID (INV-014).
- Refund: `Requested → Approved(separate perm) → Executed`. Overpayment follows policy: auto-allocate vs hold-as-credit (policy configured, **[P]** default = hold-as-credit with notice).

## SM-8 Purchase Order & Goods Receipt (owner: §11) [P]
`Draft → PendingApproval → Ordered → {PartiallyReceived → FullyReceived} → Closed`, plus `Rejected, Cancelled`.
- Receive beyond ordered qty → discrepancy record (accept-with-variance perm or return).
- QC-flagged goods (where configured) hold lot from consumption until cleared.

## SM-9 Asset & Scan (owner: §6) [C]
- AssetVersion: `Uploading → Stored → {ScanQueued → Scanning → ScanPassed | ScanFailed → Quarantined} → Available`, plus `Superseded, Purged`.
- Download allowed ONLY from `Available` (scan-passed) via short-lived grant (INV-008). New upload = new version row; no in-place overwrite.

## SM-10 Shipment & Delivery (owner: §14) [P]
`Packed → Dispatched → InTransit → {Delivered(POD) | Exception} → Closed`, plus `Claimed → {Resolved}`.
- Partial shipment allowed only if order policy permits (configured per product type).
- `sent ≠ delivered`: carrier "in transit" never recorded as Delivered without POD.

## SM-11 Subscription (owner: §19) [P]
`Trial → Active → {PastDue ⇄ Active} → {Suspended ⇄ Active} → Cancelled`, plus `GracePeriod` sub-state of PastDue.
- Independent of Organization status: suspended subscription ≠ suspended org (different guards, different actors).

## Example traces
1. **Happy path:** `Case.Draft →Submitted →IntakeReview →Accepted` (snapshots taken) → instance runs stages → `QualityReview →(pass) ReadyForDispatch →Dispatched →Delivered →Closed`; invoice `Issued →Paid`; each step emits its event with one correlation ID.
2. **Failure contained:** final-stage unit fails critical margin check → `QualityReview →ReworkRequired`, NCR opened, stage blocked; dentist portal shows "in quality review" (no internal defect detail); rework task → re-inspection row → pass → dispatch.
3. **Edge:** dentist rejects design v3 (`ChangesRequested`) while v4 upload races in → approval binds v3; v4 creates a NEW approval request; v3 decision stands as history (no silent supersede).
4. **Concurrency:** two intake leads Accept the same case simultaneously → one wins (rowversion), loser gets 409 + fresh state; no duplicate Order (idempotency key on Accept).
5. **Abuse attempt:** shipping tries `QualityReview → ReadyForDispatch` via forged call → 403 (missing `quality.inspect`), audited; transition not applied.
