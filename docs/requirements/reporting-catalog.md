# Reporting Catalog — Morvariz (KPI dictionary)

Every KPI: formula + source tables + time window + scope + limits. No naked percentages: small
samples are qualified, not hidden. All queries permission-aware (reader sees own scope only).
Formulas **[K]** (standard ops definitions) — sign off per customer in M19; fiscal ones need OQ-S5.

| KPI | Formula | Source | Window/scope | Limits |
|---|---|---|---|---|
| On-time delivery % | Delivered≤Due / Delivered ×100 | Case, Order | month/branch/clinic | excludes cancelled; n shown |
| Avg turnaround (days) | mean(Accepted→Delivered, biz days, org calendar) | Case history | month/work-type | rush split out |
| Stage dwell (per stage) | mean(exit−enter) + p90 | StageHistory | month/stage/dept | pauses excluded w/ stamp |
| Remake rate % | RemakeLinks / Delivered units ×100 | RemakeLink, Case | month/work-type | n shown; cost split separate |
| Rework rate % | units with ≥1 rework / completed ×100 | ReworkRecord | month/dept | multi-rework histogram |
| First-pass yield % | 100 − rework − remake | above | month/work-type | definitional |
| QC override rate | overrides / inspections | Inspection | month/inspector | reason-coded |
| Intake completeness | accepted-without-P2 / submitted | Case revisions | month/clinic | per work-type |
| Clinic response time | median(request→new-data) | P2 rounds | month/clinic | business hours |
| Estimation error | (actual−est)/est distribution | estimate basis + actuals | quarter/work-type | improves std durations |
| Tech utilization | logged minutes / available minutes | TimeEntry, calendar | month/tech | available = shift−leave |
| Capacity load | reserved units / capacity units | CapacityPlan, assignments | week/workcenter | over-100 flagged |
| Material waste % | scrap qty / consumed qty | ledger by material | month/material | reason-coded |
| Stockout incidents | below-min events + blocked consumes | ledger, reservations | month/material | — |
| Expiry exposure | lots expiring ≤30d, value at cost | Lot | snapshot | method-cited (REQ-INV-07) |
| Gross margin % | (invoiced − material − recorded remake cost) / invoiced | Invoice, ledger, remake | month/clinic/work-type | labor excluded until defined **[A]** |
| Receivables aging | open balance buckets 0/30/60/90+ | Invoice/Payment/Allocation | snapshot/clinic | — |
| Quote conversion % | accepted / sent (unexpired) | Quote | month | expired excluded |
| Complaint rate | tickets / delivered | Ticket, Case | month/clinic/severity | SLA-breach split |
| Approval cycles | mean decisions-to-approve | Approval | month | rework signal |
| Notification delivery | delivered / sent by channel | DeliveryAttempt | day/channel | honest states only |
| Automation effect | executions, gate waits, loop-pauses | RuleExecution | month/rule | — |
| Halted cases | OnHold/Blocked + reason + age | Case, instance | snapshot | reason-coded, owner-named |

Access: `reports.view` per scope; `reports.export` separate + audited; formula-injection-safe;
over-budget → async job; timezone = org settings. **[R]**.
