# MP26 — AI Quality Pattern Detection evidence

Runtime evidence was captured against an isolated API built from this worktree and
the dedicated database `DentalLabOs_Test_Mp26`. The fixture creates a new
organization and 12 accepted cases through the real
API, with 12 inspections, 7 failed inspections, 7 NCRs, 7 rework tasks, 7
observations, a released quality template, a workcell/equipment link, a material
lot movement, an active hold, and a corrective-action workflow. Inspections were
backdated across 12 UTC weeks in the isolated database for trend evidence.

## Screenshots

15 genuine runtime screenshots are stored in this directory.

| File | Shows |
| --- | --- |
| `qi-overview-en.png` | Quality overview, period comparison, top patterns, evidence |
| `qi-nav-en.png` | Digital Lab navigation entry |
| `qi-patterns-en.png` | Recurring criterion, workcell, NCR and rework patterns |
| `qi-inspections-en.png` | Observation-item denominator/rate and revision comparison |
| `qi-ncrs-en.png` | NCR recurrence, cases, open count, equipment/material linkage |
| `qi-rework-en.png` | Explicit rework patterns and NCR linkage |
| `qi-workcells-en.png` | Workcell association with explicit equipment chain |
| `qi-equipment-en.png` | Equipment NCR count and operation exposure |
| `qi-materials-en.png` | Material-lot association via explicit movement link |
| `qi-trends-en.png` | Weekly trend and explicit P-chart ineligibility |
| `qi-insight-en.png` | Investigation detail and evidence list |
| `qi-insight-review-en.png` | Human review state/note saved; no source mutation |
| `qi-dataquality-en.png` | Coverage, missing links, limitations and metric definitions |
| `qi-mobile-en.png` | Mobile overview at 390×844 |
| `qi-rtl-fa.png` | Persian RTL overview |

## Commands and results

| Command | Result |
| --- | --- |
| `dotnet build DentalLab.slnx --nologo -v q` | Build succeeded, 0 errors |
| Unit tests | **378 passed**, 0 failed, 0 skipped |
| Architecture tests | **10 passed**, 0 failed |
| Full integration suite | **667 passed**, 0 failed, 0 skipped |
| MP26 integration tests | **3 passed** |
| `npx tsc --noEmit` | No errors |
| `node scripts/check-i18n.mjs` | 4,329 keys × 4 locales, 0 problems |
| Frontend unit tests | **27 passed** |
| Frontend production build | Success (pre-existing chunk-size warning only) |
| MP26 Playwright E2E | **1 passed**, 0 failed, 15.5s |

### Database isolation

The earlier full integration run against `DentalLabOs_Test` failed 88/667 because
an unrelated API process from another checkout (`127.0.0.1:5299`) was using that
shared database concurrently. That process was left running. Final verification
therefore used a dedicated database:

```powershell
$env:DentalLab_TestConnection='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build --nologo -v q
```

The Development database (`DentalLabOs_Dev`) was not written to; its
`quality.QualityInsights` table remains empty.

MP26 integration tests verify:

1. explicit numerators/denominators, distinct-case counts, equipment/material
   links, recurrence insights and non-causal limitations;
2. human review persistence, dismissal-note validation, tenant isolation and
   no mutation of inspections, holds, NCRs or rework;
3. cross-tenant report/review isolation.

Unit tests cover Wilson intervals, zero denominators, rate ratios, UTC week
boundaries and key normalization.

## Isolated E2E

```powershell
$env:E2E_API_URL='http://127.0.0.1:5311/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5312'
$env:E2E_WEB_PORT='5312'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp26'
npx playwright test e2e/mp26-evidence.spec.ts --project=desktop-1280
```

Both servers must be started from this worktree: the API with
`ConnectionStrings__Default` pointing at `DentalLabOs_Test_Mp26`, and Vite with
`E2E_API_URL`/`E2E_WEB_PORT` set (the dev proxy targets the API). Running the
spec against the installed Dev application or another checkout's API is not a
valid isolated run.

The spec verifies the overview, patterns, inspections, NCRs, rework,
workcell/equipment/material relationships, P-chart ineligibility, insight review,
data quality, evidence navigation, cross-tenant review denial, mobile and Persian
RTL. It also asserts that a failed inspection remains failed and an active hold
remains active after insight review.

## Observed performance

From isolated-host HTTP telemetry:

| Operation | Observed range |
| --- | --- |
| Full quality report (`days=90`) | 10–348 ms |
| Metric catalog | 3–44 ms |
| Insight review write | 26–146 ms |

These are local SQL Server measurements with a small synthetic organization;
they are not latency guarantees.

## Honest limitations

- No trained model or generative provider exists.
- Observation items are free text, not template criterion identifiers.
- NCR categories/rework reasons are free text with no synonym merging.
- NCR severity is absent and is not invented.
- Material-lot exposure denominators are unavailable.
- Equipment NCR/operation units differ.
- P-chart is ineligible with the 12-week, one-inspection-per-week fixture and is
  shown as unavailable rather than fabricated.
- No employee ranking, clinical threshold, root cause or causal claim is made.
- Historical missing events are not reconstructed.

Full design: `docs/architecture/AI_QUALITY_PATTERN_DETECTION.md`.
