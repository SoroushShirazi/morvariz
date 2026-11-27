# Phase 32 — Equipment Intelligence Center: evidence

Status: **implemented and verified** on an isolated test database. Not committed.

## What is implemented

- Extended the existing `Equipment` and `MaintenanceOrder` aggregates; no
  parallel equipment registry.
- Additive migration `M107_EquipmentIntelligence`.
- Single availability calculator with structured reasons and data completeness.
- Equipment lifecycle, commissioning, Workcell assignment, relocation,
  retirement.
- Capability records with source/approval/effective dates and typed eligibility.
- Incident, downtime and downtime-adjustment workflows.
- Corrective/preventive maintenance work orders, assignment, blocking,
  checklists, stock-movement part references, completion and explicit
  return-to-service.
- Calibration records, review/approval, failed-result restriction history.
- Equipment restrictions with separate quality authority.
- Equipment Center UI: overview, registry, registration wizard, detail
  workspace, Workcells, maintenance queue, incident inbox, calibration queue,
  usage and analytics; Persian/English/Arabic/German strings, RTL layout,
  tablet layout, availability calendar and textual interval list.
- Real browser evidence for registration, commissioning, downtime, incident,
  maintenance, return-to-service, capability/eligibility, calibration and
  failed-result restriction.

## Verification

| Check | Result |
|---|---|
| Backend build | `dotnet build src/DentalLab.Api/DentalLab.Api.csproj` — succeeded, 0 errors |
| Frontend build | `npm run build` — TypeScript check + Vite build succeeded |
| Unit tests | 412 passed, 0 failed, 0 skipped |
| Integration tests | 696 passed, 0 failed, 0 skipped (isolated `DentalLabOs_Test_Mp26`) |
| Architecture tests | 10 passed, 0 failed |
| Browser E2E | 2/2 Phase 32 scenarios passed on isolated `DentalLabOs_Test_Mp32_E2E` |
| Migration upgrade | `M106 → M107` applied to `DentalLabOs_Test_Mp26` |
| Migration fresh | Empty `DentalLabOs_Test_Mp32_E2E` migrated to `M107` |

## Screenshots (real browser)

All screenshots were captured from the running application against the isolated
test database with synthetic data. No mock API responses.

| File | Proves |
|---|---|
| `equipment-overview-empty-en.png` | Empty Equipment Center initial state |
| `equipment-overview-en.png` | Overview metrics from persisted data |
| `equipment-registry-en.png` | Registry with lifecycle/status/availability |
| `equipment-registry-filter-en.png` | Server-side search/filter result |
| `equipment-registration-en.png` | Guided registration workflow |
| `equipment-detail-en.png` | Equipment detail workspace |
| `equipment-capabilities-en.png` | Capability source/approval/effective dates |
| `equipment-calendar-en.png` | Derived availability calendar + legend |
| `equipment-incident-en.png` | Incident + open downtime + blocking availability reason |
| `equipment-maintenance-en.png` | Awaiting return-to-service separation |
| `equipment-workcells-en.png` | Workcell assignment counts, no capacity claim |
| `equipment-maintenance-queue-en.png` | Org-wide maintenance queue |
| `equipment-incidents-queue-en.png` | Incident inbox |
| `equipment-usage-en.png` | Explicit actual-usage-not-recorded state |
| `equipment-analytics-en.png` | Persisted-data analytics and non-claims |
| `equipment-eligibility-en.png` | Eligible decision with capability source |
| `equipment-tablet-en.png` | Tablet detail layout |
| `equipment-tablet-technician-en.png` | Tablet maintenance queue |
| `equipment-registry-fa.png` | Persian RTL registry |
| `equipment-detail-fa.png` | Persian RTL equipment detail |
| `equipment-restricted-en.png` | Explicit calibration-missing restriction |
| `equipment-calibration-en.png` | Approved passing calibration, available |
| `equipment-calibration-failure-en.png` | Approved failed calibration, unavailable |
| `equipment-calibration-center-en.png` | Calibration review queue |

## Reproduction commands

```powershell
# Backend
dotnet build src/DentalLab.Api/DentalLab.Api.csproj
$env:DentalLab_TestConnection='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj

# Migration on isolated test DB
$env:ConnectionStrings__Default='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet ef database update --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api

# Frontend
cd frontend
npm run build
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5173'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp32_E2E'
npx playwright test e2e/mp32-evidence.spec.ts --project=desktop-1280
```

## Honest boundaries

See `LIMITATIONS.md`. In particular: Phase 31 actual usage is absent, Phase 30
scheduling engine remains Workcell-based, no capacity/utilization/telemetry or
predictive claims exist, and vendor/certificate/qualification policies were not
invented.
