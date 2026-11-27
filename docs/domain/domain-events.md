# Domain & Integration Events — Morvariz

**Authority:** this file owns the *event contract catalogue*. Distinction **[C]**: **Domain events**
(in-process, past-tense facts, e.g. `case.accepted`) vs **Integration events** (durable, versioned,
outbox-published for cross-context/external delivery, e.g. `CaseAccepted.v1`). A domain event becomes
an integration event only after the producing transaction commits (outbox pattern **[P]** → M02 lock).
Ordering is NOT guaranteed unless a consumer group explicitly provides it — consumers must be order-
tolerant + idempotent (INV-012). No sensitive content beyond need-to-know; payloads carry IDs + minimal
claims (INV-004/023).

## Envelope (all integration events, [P] → M02 locks names)
`{ eventId(UQ, dedupe key), eventName, eventVersion, tenantId, correlationId, causationId, occurredAtUtc,
actor{kind,id}, producer(context, aggregate, aggregateId, version/rowversion), payload{minimal}, meta{traceId} }`.
Consumers store handled `eventId`s per consumer group (at-least-once safe). Retries: bounded exponential
backoff → dead-letter + alert (visible, never silent). Webhooks add signature + replay window (M22).

## Catalogue (producer → consumers; I = idempotency key)

| Event | Producer | Consumers | Key payload | I-rule | Failure behavior |
|---|---|---|---|---|---|
| `case.submitted/accepted/rejected` | C4 | 7(instance), 15(notify), 18 | caseId, revision, clinicId | eventId | 7 missing workflow version → instance Blocked + alert |
| `order.confirmed` | C4 | 13(draft invoice data), 15, 18 | orderId, snapshotHash | eventId | 13 builds from snapshots only, never live catalog |
| `intake.information-requested` | C4 | 15, 9(portal msg) | caseId, missing[] | eventId | clinic notified once; re-request bumps version |
| `workflow.published` | C7 | 4, 10 | definitionId, version | eventId | existing instances unaffected (bound version) |
| `instance.stage-entered/exited/blocked/completed` | C7 | 4(case mirror), 8(auto-tasks), 15, 16, 18 | instanceId, stage, actor | eventId+transition key | duplicate delivery → no double transition |
| `sla.breached` | C7 | 8(escalation task), 15 | instanceId, stage, overdueMin | eventId | escalation exactly-once per breach window |
| `task.completed/reassigned`, `meeting.held`, `actionitem.overdue` | C8 | 15, 16, 7(unblock hints) | task/meeting/action ids | eventId | overdue re-fires only on new window |
| `design.approved/rejected/changes-requested` | C9 | 4, 7(resume/hold), 15, 8(auto rework task) | approvalId, bound versions | eventId | rejection without rework intent → no task |
| `asset.uploaded/scan-passed/scan-failed/version-added` | C6 | 4, 9, 15 | assetId, version, hash | eventId | scan-failed → quarantine; grants impossible |
| `inspection.passed/failed`, `qc.overridden` | C10 | 7(block/unblock), 4, 15, 18 | inspectionId, criteria[] | eventId | override requires reason present in payload |
| `ncr.opened/closed`, `rework/remake.created` | C10 | 8(tasks), 13(cost), 18 | ncr/remake ids, links | eventId | cost split recorded, fault never inferred |
| `stock.reserved/consumed/released/adjusted/below-minimum` | C11 | 7(availability), 16(reorder rule), 15, 18 | material+lot, qty, ref | ref+kind UQ | race → single winner, loser event carries `insufficient` |
| `po.issued`, `goods.received` | C11 | 13(matching boundary), 18 | poId, lines, variance | eventId | over-receipt → discrepancy, not silent accept |
| `equipment.down/up`, `maintenance.due/overdue` | C12 | 7(reroute), 8(tasks), 15 | equipmentId, window | eventId | reroute proposal, instances never force-moved |
| `invoice.issued`, `creditnote.issued` | C13 | 15, 18, 14(release-to-ship check) | invoiceId, total, clinicId | eventId | issued payload immutable; corrections = new events |
| `payment.received/confirmed/allocated` | C13 | 4(financial mirror), 15, 16(auto-allocate rule), 18 | paymentId, providerEventId, lines[] | providerEventId UQ | duplicate provider event → dedupe receipt, one allocation |
| `shipment.dispatched/delivered`, `pod.recorded` | C14 | 4, 13(due clock), 15 | shipmentId, pod | eventId / providerEventId | 3× carrier webhook → 1 POD + 2 dedupes |
| `clinic.created/suspended`, `ticket.resolved` | C3 | 4(gating), 15 | clinicId | eventId | suspended clinic → new intake blocked, history kept |
| `membership.suspended/removed`, `role.changed` | C1 | all (re-scope), 21 | membership ids | eventId | in-flight jobs re-validate scope before next step |
| `ownership.transferred` | C2 (C1 consumes for membership re-scope) | all (re-scope), 21 | org + membership ids | eventId | concurrent transfers serialize; losers get 409 |
| `organization.suspended/reactivated` | C2 | all (write-gate), 15 | orgId | eventId | writes blocked per policy; reads scoped allowed |
| `notification.sent/delivered/failed` | C15 | 18, 21 | notificationId, channel | idempotencyKey | `failed` honest; retry bounded → dead-letter |
| `automation.executed/failed/blocked-awaiting-approval` | C16 | 21, 15 | ruleId+version, executionId | executionId | loop → auto-pause + alert; gate waits, never auto-approves |
| `ai.executed/proposal-created/approved` | C17 | 21, 8(proposal→task only after approval) | executionId, model/prompt versions, cost | executionId | injection suspicion → quarantine + audit, no tool run |
| `export.completed/failed` | C18/C20 | 15, 21 | jobId, scope hash | jobId | download re-checks permission at fetch time |
| `subscription.*`, `quota.exceeded` | C19 | 2, 15, enforcement points | orgId, plan version | eventId | quota block is server-side, not UI |
| `webhook.delivered/failed`, `import.completed-with-report` | C20 | 21, 15 | endpointId/jobId, attempts | deliveryId / jobId | unsigned/replayed inbound → rejected+logged |

## Examples
- **Success:** `payment.confirmed` (providerEvt `pay_9X2`) → `payment.allocated` splits 100.00 across INV-2024-104 (60.00) + INV-2024-105 (40.00); redelivery of `pay_9X2` → dedupe receipt, balances unchanged.
- **Failure:** `instance.stage-exited` delivered twice during deploy → second handling finds transition key already applied → ack + audit note, no double exit.
- **Edge:** `qc.overridden` arrives while instance was cancelled → consumer validates current state, rejects application, raises `automation.failed`-style anomaly to audit (no zombie unblock).
- **Concurrency:** `stock.consumed` for last lot from two cases → ledger serializes; winner's event `ok`, loser's `insufficient`; both cases get deterministic, different paths.
