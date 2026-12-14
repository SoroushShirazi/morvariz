# Feature 37 — DISCOVERY.md

## Repository baseline (at implementation start)

- Branch `master`, HEAD `0fc46e3ff2780470659eda814420f5b75d702f28`.
- Solution `DentalLab.sln` (project layout unchanged by this feature).
- Feature 36 (Premium Clinic Portal) is implemented as real functionality:
  portal shell (`frontend/src/pages/Portal.tsx`), portal account governance
  (Phase 36), server-forced clinic scope (`MembershipScopeMiddleware`,
  `DentistPortalScope`), case/files/notes/shipments routes
  (`PortalEndpoints.cs`), intake clarification portal routes.
- Verification baseline: Unit 458, Integration 730, Architecture 10,
  browser E2E 16 (Phase 36 records).

## Sources of truth (verified in code, not assumed)

| Concern | Authoritative source | Evidence |
| --- | --- | --- |
| Case/order | `Domain.Cases.Case` (`CaseStatus`: Draft/Submitted/Accepted/Rejected/Cancelled/Completed), `CaseService` | `src/DentalLab.Domain/Cases/Case.cs`, `src/DentalLab.Application/Cases/CaseService.cs` |
| Case history | append-only `CaseEvent` (`Action`, `ActorMembershipId`, `Detail`, `CreatedAtUtc`) via `ICaseHistoryStore` | `Case.cs:121`, `CaseService.AddEventAsync` |
| Case notes/comments | append-only `CaseNote` (`Kind` Message/Decision/Approval) | `CaseNote.cs`, `CaseService.AddNoteAsync`, `PortalService.PostMyNoteAsync` |
| Production | `ProductionTask` (Open/InProgress/Blocked/Completed/Cancelled, Kind Standard/Rework, real `StartedAtUtc`/`CompletedAtUtc`), `ProductionOperation` (recorded steps) | `Production.cs`, `ProductionOperation.cs`, `ProductionService` |
| Scheduling | `SchedulePlan`/`ScheduleVersion`/`ScheduleAllocation` (Published plan + version; `StartUtc`/`EndUtc`) | `Domain/Scheduling/*`, `EfSchedulingStore`, `SchedulingService.PublishAsync` |
| Quality | `QualityInspection` (Verdict, `ReviewStatus` PendingReview/Approved/Rejected/ChangesRequested), `QualityHold` (Active/Released, scope Case/Task/Asset/Shipment/InventoryLot) | `Production.cs`, `Domain/Quality/Nonconformance.cs`, `QualityHoldService` |
| Shipment | `Shipment` (Draft/Ready/HandedOver/Delivered/Failed/Returned, `HandedOverAtUtc`/`DeliveredAtUtc`; TrackingRef is operator-entered manual tracking, never carrier state) | `Domain/Dispatch/Shipment.cs`, `ShipmentService` |
| Files | `DigitalAsset` + `CaseAssetLink` (SHA-256, version chains, soft delete); portal delivery through `DigitalAssetService` | `Domain/Files/DigitalAsset.cs`, `DigitalAssetService` |
| Intake clarifications | `CaseIntakeClarification` (Open/Answered/Resolved) | `Domain/Intake/CaseIntake.cs`, `PortalIntakeService` |
| Notifications | in-app `Notification` rows, idempotent per `DedupeKey`, recipient = `UserId` | `NotificationService`, `NotificationStore` |
| Identity/membership | `MembershipContext` rebuilt per request from DB (`MembershipStatus.Active`, `TokenVersion`) + `DentistPortalScope` per membership | `MembershipScopeMiddleware`, `PermissionCatalog` |

## Realtime infrastructure found

- **None pre-existing.** No SignalR/WebSocket/SSE/hub code exists in the
  repository (searched `SignalR|WebSocket|ServerSentEvents|text/event-stream|Hub<|AddSignalR|UseWebSockets`).
- The transactional outbox (`OutboxRelay`, `IOutboxWriter`) dispatches
  `IIntegrationEvent`s in-process, but no Case/production/scheduling flow
  enqueues such events today; Case events are written directly to `CaseEvent`.
- Decision: implement an **authorized per-case SSE endpoint** with an
  in-process broker (`CaseTrackingBroker`) fed by explicit publish calls in
  the owner services after a committed transaction. Single-instance transport;
  reconciliation is always the REST snapshot. Documented, not claimed as a
  multi-node bus.

## Key contracts added (Application seams)

- `ICaseTrackingRealtimePublisher.Publish(orgId, clinicId, caseId, kind, sourceId)`.
- `ICaseTrackingNotifier` (case event / lab reply / customer comment).
- `ISchedulingStore.ListPublishedAllocationsForCaseAsync` + `PublishedCaseAllocation`.
- `ICaseAssetLinkStore.ListPortalAssetsForCaseAsync`.
- `INotificationStore.ListForRecipientTypesAsync` / `ListForCaseTypesAsync` /
  `CountUnreadForRecipientTypesAsync`.
- `IDentistPortalScopeStore.ListByClinicAsync`.
- `ICaseTrackingMonitorStore.ListActiveWithDueDateAsync` (bounded cross-tenant
  read used only by the delay monitor).

## Feature 36 reuse (host portal)

Reused as-is: portal authentication/membership, `PortalShell`, account
governance gating (`CustomerAccountPolicy`), case-scoped files/notes/shipments
routes, intake clarification portal routes, design tokens/i18n/RTL,
`RequireSession`/route protection. No second portal or login was created.
