# Feature 37 — TEST-REPORT.md

Environment: Windows, SQL Server LocalDB-less `localhost` instances, .NET 10,
isolated test databases (never production). Commands executed with
`DentalLab_TestConnection` pointing at the named Test DB.

## Executed commands and results

| Suite | Command | Result |
| --- | --- | --- |
| Unit | `dotnet test tests/DentalLab.UnitTests --nologo -v:q` | **468 passed**, 0 failed (458 prior + 10 new `CaseTrackingProjectionTests`) |
| Integration (full) | `dotnet test tests/DentalLab.IntegrationTests --nologo -v:q` (DB `DentalLabOs_Test_Mp26`) | **738 passed**, 0 failed (730 prior + 8 new `CaseTrackingTests`; 1 presentation fixture updated for the new explicit asset-sharing semantics) |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests --nologo -v:q` | **10 passed**, 0 failed |
| Browser E2E | `node node_modules/@playwright/test/cli.js test e2e/mp37-evidence.spec.ts --project=desktop-1280` (API `:5299`, WEB `:5290`, DB `DentalLabOs_Test_Mp33_E2E`) | **2 passed** (real backend, real browser via Chrome channel) |
| Frontend | `npx tsc --noEmit` (filtered) | Feature 37 files clean; project-wide tsc still blocked only by pre-existing `Landing.tsx` errors |
| Frontend build | `node node_modules/vite/bin/vite.js build` | **passed** (590 modules) |

## Feature 37 integration tests (`tests/DentalLab.IntegrationTests/CaseTrackingTests.cs`)

1. `Tracking_Returns_Real_Production_State_Milestones_Timeline_And_Planned_Completion`
2. `Tracking_Without_A_Complete_Schedule_Shows_Unavailable_Not_An_Invented_Date`
3. `Tracking_Blinds_Other_Clinics_Staff_And_Anonymous_Callers`
4. `Delay_Notification_Is_Idempotent_Per_Recipient_And_Resolves_Only_After_Source_Change`
5. `Internal_Lab_File_Is_Hidden_Until_Explicitly_Shared_And_Revoked`
6. `Realtime_Stream_Delivers_Committed_Change_And_Reauthorizes_Before_Delivery`
7. `Internal_Preview_Shows_Source_Visibility_And_Portal_Timeline_Excludes_Internal_Notes`
8. `Clinic_Cannot_Mutate_Production_Or_Case_State_Through_Tracking`

## Unit tests (`tests/DentalLab.UnitTests/CaseTrackingProjectionTests.cs`)

10 pure mapping tests: no-task preparing, scheduled vs preparing, in-progress/
blocked, finishing without inspection, pending/approved review, failed
inspection + open rework, quality hold override, ready→dispatched→delivered,
unknown enum never success, milestone source-gating without percentages.

## Browser routes verified (real data, Test DB)

- `POST /portal/cases/{id}/tracking` page: production status → planned
  completion → comment → upload → lab reply (live SSE) → task complete →
  inspection → case complete → shipment handover → “Dispatched” live.
- Delay/unavailable ETA page; Persian RTL reload; 390 px mobile (no horizontal
  overflow); cross-clinic blind denial.

## Environment notes

- SSE/streaming verified both in `WebApplicationFactory` (revocation
  mid-stream) and in a real Kestrel + Chrome session (live update without
  reload).
- The delay monitor is disabled in focused test hosts
  (`Tracking:MonitorEnabled=false`); its evaluation path is covered directly.
