# Workflow Stabilization (Case-to-Delivery)

Classification: FIXED (P1-01) | VERIFIED (all other stages)

## Root cause (P1-01)

`OrganizationService.EnsureWritableAsync` + 15 guarded services implemented REQ-ORG-01, but five business-data services never received the guard: `ProductionService` (~20 mutating methods: tasks, subtasks, dependencies, checklist, comments, inspections, rework), `SupportDeskService` (8 ticket transitions), `StudioService` (measurement create/rename/delete), `TaskSavedViewService` (view create/update/delete), `PortalService.PostMyNoteAsync` (clinic notes; portal orders were already covered via `CaseService`). Suspended orgs therefore accepted task/QC/support/studio/portal writes — a suspension-policy bypass with data-integrity impact (QC verdicts recordable while contained).

## Correction (smallest effective, pattern-consistent)

Injected the already-registered `IOrganizationStore` + private `EnsureWritableAsync` (identical to `CaseService`) into the 5 services; guard placed perm → writable → rest in every mutating method; reads untouched (verified: search/list probes pass while suspended). No transaction, concurrency, idempotency, or API-shape changes. Identity/HR services (Membership/Role/Leave/Skill/HomeLayout) deliberately unguarded: access administration must survive suspension or recovery is impossible (no unsuspend API exists) — documented, not an oversight.

## Regression protection

`StabilizationRegressionTests` 3/3: production task+QC block with reads preserved; support+studio+view block with reads preserved; portal-note block (real clinic-scopedCtx via `IDentistPortalScopeStore`) with reads preserved. Before: 3 failing (writes succeeded). After: 3 passing. Full suite 361/361 — no workflow regressions across submission→intake→assign→upload→design→approval→manufacturing→QC→rework→delivery. No duplicate workflow systems created; no business rules invented.
