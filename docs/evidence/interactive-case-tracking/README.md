# Feature 37 — Interactive Case Tracking

Feature 37 implements the eleven mandatory roadmap capabilities of **Interactive
Case Tracking** on top of the actual Morvariz domains:

1. Case Timeline
2. Actual Production Status
3. Status History
4. Estimated Completion
5. Delay Notifications
6. Milestone Tracking
7. Attachments
8. Comments
9. Clinic Visibility Rules
10. Real-Time Updates
11. Status Transition Validation

The tracking layer is a **read projection** over the authoritative sources —
`Case`/`CaseEvent`, `ProductionTask`, `ProductionOperation` events,
`QualityInspection`/`QualityHold`, published `ScheduleAllocation` rows,
`Shipment`, `DigitalAsset`/`CaseAssetLink`, `CaseNote` and intake
clarifications. It owns no production, quality, shipment or Case state, and no
clinic user can mutate any source state through it.

## Documents

| Document | Content |
| --- | --- |
| [DISCOVERY.md](DISCOVERY.md) | Repository baseline, sources of truth, Feature 36 status |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Projection, event flow, ownership map |
| [STATUS-MAPPING.md](STATUS-MAPPING.md) | Internal → customer status matrix |
| [TIMELINE-EVENT-CATALOG.md](TIMELINE-EVENT-CATALOG.md) | Every customer-visible timeline event |
| [MILESTONES.md](MILESTONES.md) | Milestone definitions and states |
| [ETA-AND-DELAY.md](ETA-AND-DELAY.md) | Planned completion, delay rules, notifications |
| [VISIBILITY-AND-SECURITY.md](VISIBILITY-AND-SECURITY.md) | Tenant/clinic/child-resource authorization |
| [ATTACHMENTS-AND-COMMENTS.md](ATTACHMENTS-AND-COMMENTS.md) | Asset visibility, comments |
| [REALTIME-AND-NOTIFICATIONS.md](REALTIME-AND-NOTIFICATIONS.md) | SSE transport, in-app notifications |
| [API.md](API.md) | Exact routes and contracts |
| [DATABASE.md](DATABASE.md) | Migration M115 and reused tables |
| [TEST-REPORT.md](TEST-REPORT.md) | Executed commands and counts |
| [LIMITATIONS.md](LIMITATIONS.md) | Honest gaps |
| [REQUIREMENT-MATRIX.md](REQUIREMENT-MATRIX.md) | Requirement → code → test → evidence |
| [FINAL-REPORT.md](FINAL-REPORT.md) | Full implementation report |
| [SCREENSHOTS.md](SCREENSHOTS.md) | Captured browser evidence |

## Key entry points

- Backend: `src/DentalLab.Application/Portal/CaseTrackingService.cs` +
  `CaseTrackingProjection.cs` (pure status/milestone rules).
- API: `src/DentalLab.Api/Endpoints/PortalTrackingEndpoints.cs`
  (`/api/v1/portal/cases/{id}/tracking`, `/tracking/stream`, `/updates`).
- Realtime: `src/DentalLab.Api/Realtime/CaseTrackingBroker.cs`
  (authorized per-case SSE fan-out, revalidated before every delivery).
- Frontend: `frontend/src/pages/PortalTracking.tsx`,
  `PortalUpdates.tsx`, `CaseTrackingPreview.tsx`,
  `frontend/src/components/useCaseTrackingStream.ts`.
- Delay monitor: `src/DentalLab.Infrastructure/Processing/CaseTrackingMonitor.cs`.
