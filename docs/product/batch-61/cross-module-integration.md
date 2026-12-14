# Cross-Module Integration (Trigger → Contract → Failure → Tests)

1. Case creation → production planning: trigger = Accept (snapshot). Contract: `CaseId` + `Accepted` status. Failure: task creation on non-Accepted → 409. No duplicates (tasks explicit, not auto-created). Tx: per-call UoW. Tested.
2. Task → assignment: trigger = assign action. Contract: `MembershipId` validated active same-org + skill check. Failure: 409/404. Tested incl. bulk partial-failure.
3. Task completion → QC: completion is terminal counter, not a trigger; QC reads case state (Accepted-only) + inspections independently. No hidden coupling (verified: no auto-inspection on complete).
4. QC fail → rework: trigger = Fail verdict. Contract: `SourceInspectionId`. Duplicate: idempotent per inspection. Failure: non-Fail → 409. Tested.
5. Design approval → production: approval binds asset version; production reads attachments — no automatic gating (verified absence, not a gap: approval never changes case state by design).
6. Inventory reservation → procurement/stock: reservation writes `Reserve` trace movement; match-receipt matches against posted `Receipt` movements only; no auto-purchase (verified absent — manual procurement).
7. Portal submission → internal case: `CreateMyOrderAsync` → `CaseService.CreateAsync` (full validation + events + audit inherited). Duplicate: duplicate-suspicion warnings. Tested.
8. Suspension → all business writes: `EnsureWritableAsync` in Case/Production/Support/Studio/TaskView/Portal-note/Asset/Catalog/Finance/Inventory/etc. services; reads preserved; HR admin exempted by design. Tested (4 Stabilization tests + Crm suspension test, re-run green).
9. Outbox → background processing: `audit.recorded` (only production event) → relay → `AuditLogHandler` insert-only. Unknown types → dead-letter, never silent. Tested.
10. Permissions → all UI/API: endpoint `perm:*` + service `ctx.Has()`; portal ceiling; UI hides gated actions but server enforces (verified: direct API tests, not UI reliance).

No missing contracts found. No duplicate handling errors. No transaction-boundary violations (single-UoW per op; serializable only for receipt-match).
