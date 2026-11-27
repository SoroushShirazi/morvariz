# QC & Rework Improvements (3 Items, `CaseDetail.tsx` Production Section)

Verified service contract first (`ProductionService.CreateReworkAsync:853-855`): rework is idempotent — an existing rework for the inspection is returned (`Ok`), never duplicated.

1. Fail-inspection rework linkage: each Fail row looks up `tasks` (in scope) for `kind==='Rework' && sourceInspectionId===inspectionId`. When linked, the row shows "Rework: <title>" + live status pill + `#task-<id>` anchor instead of the create button — the operator navigates instead of re-creating.
2. Inspection → inspected task link: `inspection.taskId` resolves against `tasks.data` to a title link (`#task-<id>`); absent silently when the task is out of view.
3. Rework → inspection reverse link: Rework task cards with `sourceInspectionId` show an inspections link targeting the new `#inspection-<id>` anchors on inspection rows. Both directions of the fail→rework→inspect chain are now one click.

No verdicts modified, no history rewritten, no state machine touched. All data was already fetched in the section (`tasks`, `inspections`); zero new queries.
