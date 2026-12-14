# Capture Plan and Execution Record

**Date:** 2026-12-13  
**Application:** Morvariz Demo, `http://127.0.0.1:5390`  
**Data:** synthetic Demo org `Demo Dental Lab`  
**Role:** `demo.owner` (owner)

## 1. Capture profiles

| Profile | Viewport | Device scale | Use |
|---|---|---|---|
| Desktop | 1440 × 1000 | 1 | Primary product evidence and Instagram crops |
| Wide | 1920 × 1080 | 1 | Wide-shell evidence for landing, home, chart, release, control tower |
| Mobile | 390 × 844 | 2 (780 × 1688 output) | Responsive evidence and story source |
| Full page | 1440 wide | 1 | Home dashboard only; fixed header may repeat |
| Video | 1440 × 1000 | 1 | Raw workflow recordings |

The wide profile was captured for the five highest-value surfaces (`wide-01…05`) to satisfy the required profile without duplicating the full 1440 set.

## 2. Planned screens and outcome

| # | Screen | Route | Planned | Captured | File | Status |
|---|---|---|---|---|---|---|
| 1 | Landing hero | `/welcome` | Desktop + mobile + English | Yes | `desktop-01`, `mobile-01`, `desktop-21` | Captured |
| 2 | Landing 3D stage | `/welcome` | Desktop + mobile | Yes | `desktop-02`, `mobile-02` | Captured; mobile reveals stale product gallery |
| 3 | Login | `/login` | Desktop + mobile | Yes | `desktop-03`, `mobile-03` | Captured; mobile form below fold |
| 4 | Home | `/org/{org}` | Desktop top + operations + full + English | Yes | `desktop-04/05/06/22`, `mobile-04/05` | Captured |
| 5 | Cases list | `/org/{org}/cases` | Desktop + mobile | Yes | `desktop-07/08`, `mobile-06` | Captured; new-case wizard dominates |
| 6 | Case detail | `/org/{org}/cases/{id}` | Desktop + mobile | Yes | `desktop-09`, `mobile-08` | Captured |
| 7 | FDI chart | same case detail | Desktop + mobile | Yes | `desktop-10`, `mobile-09` | Captured; mobile clips |
| 8 | Quality release | `/org/{org}/quality-center?tab=release` | Desktop + mobile + evaluated state | Yes | `desktop-11`, `mobile-10` | Captured |
| 9 | Finance | `/org/{org}/finance` | Desktop + mobile + invoice table | Yes | `desktop-12/13`, `mobile-11` | Captured; mobile truncates |
| 10 | Control tower | `/org/{org}/control-tower` | Desktop | Yes | `desktop-14` | Captured |
| 11 | Production board | `/org/{org}/production` | Desktop | Yes | `desktop-15` | Captured; visually sparse |
| 12 | Shipments | `/org/{org}/shipments` | Desktop + mobile | Yes | `desktop-16`, `mobile-12` | Captured |
| 13 | Inventory | `/org/{org}/inventory` | Desktop top + balances | Yes | `desktop-17/18` | Captured |
| 14 | Clinics | `/org/{org}/clinics` | Desktop top + list | Yes | `desktop-19/20` | Captured |
| 15 | Digital Studio | `/org/{org}/studio?caseId={id}` | Desktop model loaded | No (blocked) | `audit-studio-model-load-failure` | **Blocked**; crash |
| 16 | Quality traceability | `/org/{org}/quality-center` | Desktop result | Browser only | n/a | Not included as an asset; empty English sections |
| 17 | Members / roles | `/org/{org}/members`, `/roles` | Desktop | No | n/a | Out of scope for the Instagram set; seed evidence exists |
| 18 | Portal | `/portal` | Desktop | No | n/a | No clinic account exercised |
| 19 | Reports / analytics | `/reports`, `/analytics` | Desktop | No | n/a | Out of scope; finance/control tower used instead |
| 20 | Arabic / German UI | `/welcome` | Runtime check | No | n/a | Dictionaries exist; not visually verified |
| 21 | Wide evidence | Landing, home, chart, release, control tower | 1920 × 1080 | Yes | `wide-01…05` | Captured |

## 3. What was intentionally skipped

- **Production board close-up:** three empty columns and two cards; not representative.
- **Quality traceability result:** five empty sections with English implementation sentences; not usable.
- **Full cases page:** the new-case wizard occupies the valuable area; only the table region is useful.
- **Full clinics page:** the new-clinic form dominates.
- **Mobile chart as a marketing asset:** it is a defect, not a feature.
- **Marketing product-gallery images:** they contain the old “DentalLab OS” brand; not current product evidence.
- **1920 × 1080:** no additional product state; avoided an unnecessary capture pass.
- **Patient or customer data:** none exists in this Demo, and none was created.

## 4. Capture procedure

1. Provision the isolated Demo database with the repository's `scripts/demo/setup-demo-db.ps1` and explicit Demo migration target. No Dev/Test/production database touched.
2. Start the Demo API and web with `scripts/demo/start-demo.ps1` (`:5399` / `:5390`).
3. Seed synthetic demo data through the product's API (owner, technician, branches, clinics, catalog, cases, tasks, file, QC, shipment, inventory, invoice).
4. Open the app with Playwright + system Chrome.
5. Log in through the real sign-in form.
6. Capture desktop and mobile with `reducedMotion: 'reduce'`; wait for fonts, network idle, and image decode.
7. Record console errors and failed requests.
8. Crop only from the captured screenshots; no UI redraw.
9. Compose Instagram posts/stories in HTML with the screenshot as an `<img>`; record the source and crop in the manifest.
10. Record three raw workflows with Playwright video.

## 5. Reproducibility commands

```powershell
# Isolated Demo database (create-if-missing + migrations)
powershell -ExecutionPolicy Bypass -File scripts/demo/setup-demo-db.ps1

# If the script's design-time connection is not honored, target the Demo DB explicitly:
$env:DENTALLAB_DESIGN_CONNECTION='Server=localhost;Database=DentalLabOs_Demo;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet ef database update --project src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj `
  --startup-project src/DentalLab.Api/DentalLab.Api.csproj --context OperationsDbContext

# Start the isolated Demo stack
powershell -ExecutionPolicy Bypass -File scripts/demo/start-demo.ps1

# Seed synthetic demo data (see UX-AUDIT.md §10 for the script workaround)
powershell -ExecutionPolicy Bypass -File scripts/demo/seed-demo-data.ps1 -ApiUrl http://127.0.0.1:5399

# Capture screenshots (Playwright + Chrome)
node artifacts/instagram/scripts/capture.cjs

# Optional wide profile (1920x1080)
node artifacts/instagram/scripts/capture-wide.cjs

# Compose Instagram assets
node artifacts/instagram/scripts/compose.cjs

# Record raw workflows
node artifacts/instagram/scripts/record-videos.cjs

# Build the manifest
node artifacts/instagram/scripts/manifest.cjs
```

## 6. Known capture constraints

- The Studio model load crashes; no genuine 3D asset can be produced.
- The mobile chart and chip rows overflow horizontally.
- The landing product gallery is stale.
- The Demo has only 8 cases and 1 shipment; social assets are deliberately framed as a demo, not as customer volume.
- Full-page home is 1440 × 4858 and includes many empty/limited panels; it is evidence, not a social asset.
