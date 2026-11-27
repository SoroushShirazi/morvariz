# Batch84 — Manufacturing Execution Architecture

`ProductionOperation` (new `cases` table): TaskId (same-org, same-case,
non-terminal parent enforced), free-text Type (1–64), Status
Pending→InProgress→Done / Pending→Skipped (terminal states frozen),
optional EquipmentId (same-org existence), OperatorMembershipId (active
member), Started/CompletedAt (recorded, never planned), Outcome
(≤1000), MovementId (existing movement ref, never implied usage),
RowVersion. History events `case.operation-*` + audit
`operation.*`. Endpoints nested under the case+task path so forged
relationships 404. No toolpath generation, no machine state changes,
no scheduling — recording only.
