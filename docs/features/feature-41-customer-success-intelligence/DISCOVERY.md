# Feature 41 — DISCOVERY.md (Customer Success Intelligence)

Verified against the actual repository (branch `master`, HEAD `f856007`;
Features 36–40 work present in the working tree, uncommitted, all suites
green at last run: full integration 767/767).

## Repository baseline

- Solution `DentalLab.slnx`; .NET 10 / EF Core SQL Server; React 19 + Vite;
  xunit + Playwright; test DBs `DentalLabOs_Test_Mp26` (integration),
  `DentalLabOs_Test_E2E` (browser). Migration head M117.

## Existing foundations (all reused — no duplicates created)

| Need | Existing system (verified) |
|---|---|
| Metric definitions | `Application/Analytics/MetricCatalog` (v1; key/meaning/unit/sources/exclusions/permissions/sinceVersion) — extend, bump `MetricVersions` |
| Dashboard shell | `AnalyticsEndpoints` (`/orgs/{orgId}/analytics/...`), `ExecutiveService` + per-section services, `frontend/src/pages/Analytics.tsx` with tabs incl. a minimal `customers` tab |
| Cases/orders | `Case` (CreatedAtUtc/SubmittedAtUtc/DecidedAtUtc/DueDate/Status/ClinicId), `CaseEvent` (Action/Actor/CreatedAtUtc), `CaseNote` (Kind/Author/ReplyTo), `CaseRevision`, `CaseLine`; `ICaseHistoryStore.ListByOrgActionsSinceAsync` |
| Interactions | CaseNote threads, `SupportTicket` (ClinicId/Category/Status/CreatedByMembershipId/FirstResponseAtUtc/ResolvedAtUtc), Feature 39 collaboration (`ReviewSession`/items/comments), `DigitalAsset.UploadedByMembershipId` |
| Satisfaction | `cases.CaseFeedbacks` (OrgId/CaseId/ShipmentId/Score 1–5/Comment, append-only) + `FeedbackService` (staff submit, `cases.update`) |
| Complaints | `SupportTicket` with `Category=Complaint` + lifecycle (Open→InProgress→WaitingOnClinic→Resolved→Closed→Cancelled) — reused as-is |
| Delays | Feature 37 `CaseTrackingService` delay semantics (target-date-exceeded / schedule-later-than-target / delivery-issue) — same definitions reused for analytics |
| Service quality | `ProductionTask.Kind=Rework`, `QualityInspection`, `Shipment` (DeliveredAtUtc), `DesignApproval` |
| Retention/segmentation base | `CustomerAccount` (Onboarding/PendingVerification/Active/Restricted/Dormant/Closed) over `Clinic` master; `DentistPortalScope` (membership→clinic) |
| Permissions | `PermissionCatalog` (add `customer-success.read`), `MembershipContext.Has` (owner implicit), portal ceiling untouched |
| i18n | Dict-based fa/en/ar/de + `check-i18n`; RTL via `document.dir` |
| CSV export | `frontend/src/utils/csv` (injection guard) — client-side from fetched data (existing convention) |

## Verified facts (not assumptions)

- No charting library exists; analytics visuals are typed lists/counts.
  Feature 41 uses hand-rolled accessible SVG bars/trends (no new dependency).
- No per-clinic "activity log" table exists; activity is derived from Case
  event/note/ticket/feedback timestamps (bounded projections).
- No escalation state on SupportTicket; complaint escalation is expressed
  as priority/age (documented, not invented).
- No SLA/business-hours policy exists; response times are calendar elapsed
  (same rule as Feature 37's cycle-time metrics).
- Feedback submission today is staff-only (`cases.update`); the clinic
  portal has no feedback UI — Feature 41 adds the portal-scoped submit
  (own clinic, completed/delivered case).

## New pieces (smallest coherent additions)

1. `Domain/Analytics/CustomerSuccess.cs` — pure segment/retention/delay rule
   constants + `CustomerSegmentAssignment` (append-only history row).
2. `Application/Analytics/Ports/CustomerSuccessStores.cs` +
   `Infrastructure/Analytics/CustomerSuccessStore.cs` — bounded projection
   queries (case points, event points, note points, ticket points, feedback
   points, rework counts, shipment points, clinic roster).
3. `Application/Analytics/CustomerSuccessService.cs` — centralized
   calculator (one overview payload + per-clinic drill-down + segments +
   data-quality), org-scoped, caps disclosed.
4. `MetricCatalog` +2 new entries + `MetricVersions.Current = 2`.
5. `CustomerSuccessEndpoints.cs` (staff analytics, `customer-success.read`)
   + portal feedback submit (`portal.read`, own clinic).
6. Frontend `CustomerSuccess.tsx` workspace mounted in the existing
   `customers` analytics tab; `customerSuccessStrings.ts`.
7. Migration `M118_CustomerSegmentAssignments` (additive, one table).

## Assumptions requiring verification (all verified above)

- Portal scope store maps membership→clinic (yes — used for interaction
  side attribution of note authors).
- `DecidedAtUtc` is the completion timestamp for Accepted/Completed cases
  (yes — same field Feature 37/Batch94 metrics use).
