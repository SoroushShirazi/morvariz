# UAT-07 Rework (actor: prod/QC, `quality.inspect` + task create)

Steps: failed inspection preserved → NCR linked → rework task via existing workflow → original design/handoff unchanged → revised asset identifiable → new handoff where required → reinspection references correct revision → history intact.
Expected: nothing overwritten; lineage queryable.
Actual: TRACED (NonconformanceTransition units + integration). HUMAN: rework approval judgment.
