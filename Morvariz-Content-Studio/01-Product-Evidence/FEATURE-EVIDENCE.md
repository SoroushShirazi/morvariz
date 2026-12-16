# Feature Evidence Register

Every marketing claim must point to one of these evidence rows. “Verified” means the feature was exercised against the live Demo API/UI during this audit; it does not mean the feature is production-certified.

| Feature ID | Feature | Route / entry point | What was actually exercised | Evidence | Status | Honest limitation |
|---|---|---|---|---|---|---|
| F01 | Landing hero and brand stage | `/welcome` | Loaded the real page, real 3D tooth stage, Persian and English locales, captured at 1440×1000 and 390×844. | `raw/desktop-01-landing-hero.png`, `raw/desktop-02-landing-studio-stage.png`, `raw/desktop-21-landing-english.png`, `raw/mobile-01-landing-hero.png`, `raw/mobile-02-landing-studio.png` | **A** | The product-gallery images below the hero are stale (old “DentalLab OS” UI). |
| F02 | Sign-in | `/login` | Filled the real form, submitted, landed on the Demo org workspace. | `raw/desktop-03-login.png`, `raw/mobile-03-login.png` | **A** | Mobile form is below the 844px fold. |
| F03 | Home dashboard | `/org/{org}` | Loaded live counts, needs-action region, shortcuts, quick actions, operational cards, quality panel, full-page capture. | `raw/desktop-04-home-top.png`, `raw/desktop-05-home-operations.png`, `raw/desktop-06-home-full.png`, `raw/desktop-22-home-english.png` | **A** | “Needs action 0 / everything is up to date” contradicts pending approvals/inspections on the same page. |
| F04 | Cases list | `/org/{org}/cases` | Loaded 6 open cases (8 total with closed), status filters, CSV, saved views; mobile version. | `raw/desktop-07-cases-top.png`, `raw/desktop-08-cases-table.png`, `raw/mobile-06-cases.png` | **A** | The always-open new-case wizard pushes the table below the fold. |
| F05 | Case detail / lifecycle | `/org/{org}/cases/{caseId}` | Opened C-2026-0004 (`DEMO-1004`), inspected status strip, case number, clinic, lifecycle, next action, history, tabs. | `raw/desktop-09-case-detail-top.png`, `raw/mobile-08-case-detail.png` | **A** | English action strings remain in the Persian UI; next-actions section is not localized. |
| F06 | FDI dental chart | `/org/{org}/cases/{caseId}` | Scrolled to the chart; inspected FDI numbering, arches, patient sides, active/cancelled legend, selected tooth, case file. | `raw/desktop-10-case-dental-chart.png`, `raw/mobile-09-case-dental-chart.png`, `derived/crop-chart.png`, `derived/crop-chart-tight.png` | **A / B mobile** | Desktop is strong. At 390px the chart clips half the mouth; horizontal scroll is required without a clear affordance. |
| F07 | Quality traceability | `/org/{org}/quality-center` | Searched C-2026-0005; observed version, inspection, shipment and empty-source sections. | Browser inspection; no dedicated raw screenshot in the final package | **B** | Five empty sections use English implementation sentences. Not used in social assets. |
| F08 | Quality release readiness | `/org/{org}/quality-center?tab=release` | Filled the case ID, evaluated C-2026-0005, observed 7/8, `ReadyWithWarnings`, Pass/Warning rows, release history. | `raw/desktop-11-quality-release.png`, `raw/mobile-10-quality-release.png`, `derived/crop-quality-release-2.png`, `derived/crop-mobile-quality-summary.png` | **A** | Table keys/detail sentences are English; input requires a raw UUID; mobile tab row clips. |
| F09 | Inspection review / NCR / CAPA / holds | Quality center tabs | Routes and services inspected; inspection-review and release path exercised. | `axe-run.json`, `raw/desktop-11-quality-release.png` | **B** | Not every quality tab was visually exercised. Do not claim full module coverage. |
| F10 | Finance / invoice | `/org/{org}/finance` | Loaded the finance overview, created and issued `INV-2026-0001` for C-2026-0006, observed the invoice row and PDF action. | `raw/desktop-12-finance-top.png`, `raw/desktop-13-finance-invoices.png`, `raw/mobile-11-finance.png` | **A** | Mobile date range truncates; no payment provider is claimed. |
| F11 | Production control tower | `/org/{org}/control-tower` | Loaded live-source counters, queue by owner, data quality, flow bars. | `raw/desktop-14-control-tower.png`, `derived/crop-control-tower-tall.png` | **A** | Technical metadata and ISO dates are exposed; production volume is low. |
| F12 | Production board | `/org/{org}/production` | Loaded board with two open cards and three empty columns; forecast says history is insufficient. | `raw/desktop-15-production-board.png` | **B** | Not visually demo-ready; do not use in social content. |
| F13 | Shipment / dispatch | `/org/{org}/shipments` | Created shipment for C-2026-0005, marked ready, recorded handover with `CourierManual` / `TRK-DEMO-1`. | `raw/desktop-16-shipments.png`, `raw/mobile-12-shipments.png`, `derived/crop-shipments-tall.png` | **A** | One shipment only; mobile status chips clip. |
| F14 | Inventory | `/org/{org}/inventory` | Loaded location `Demo Main Stock`, items `DEMO-ZIR-BLK` / `DEMO-GLZ-PST`, receipt of 20 pc, balances. | `raw/desktop-17-inventory-top.png`, `raw/desktop-18-inventory-balances.png` | **A** | Visually thin; not a top-five social asset. |
| F15 | Clinics | `/org/{org}/clinics` | Loaded three demo clinics, connection progress 1/5 and 2/5, contact details. | `raw/desktop-19-clinics-top.png`, `raw/desktop-20-clinics-list.png` | **A** | New-clinic form dominates; not a top-five asset. |
| F16 | Members / roles / branches / invitations | Organization routes | Seeded owner + technician, created Technician role with real permissions, invited/accepted technician, created branch. | Demo seed log; API responses during setup | **B** | Organization UI was not visually captured in this pass. |
| F17 | Digital Studio 3D viewport | `/org/{org}/studio?caseId={caseId}` | Clicked the case STL and the sample model; both crashed the route. | `raw/audit-studio-model-load-failure.png`, `capture-run.json` console errors | **E** | `RangeError: Maximum call stack size exceeded` at `ModelViewport.tsx:248`. No 3D screenshot can be used. |
| F18 | Design workspace / mesh intelligence / measurement | Digital routes | Routes exist; not exercised because the shared 3D viewport is blocked. | Route map only | **B / E** | Do not claim these features in marketing until the Studio crash is fixed and the flows are captured. |
| F19 | Dentist / clinic portal | `/portal/*` | Route exists; no dentist/clinic account was exercised in this pass. | Route map only | **B** | Do not imply a verified external portal experience. |
| F20 | Reports / analytics / forecasting | `/reports`, `/analytics`, `/forecasting` | Finance and control tower verified; other reports not fully captured. | `raw/desktop-12-finance-top.png`, `raw/desktop-14-control-tower.png` | **B** | Forecast is explicitly “insufficient history”; no targets or benchmarks are claimed. |
| F21 | SaaS subscription / billing | `/subscription` | Route exists; no billing provider is present. | Route map; product inventory | **B** | Never claim payment processing. |
| F22 | Integrations / partners | `/integrations`, `/partners` | Routes exist; no external connector was exercised. | Route map | **B** | Never claim live external integrations. |
| F23 | Knowledge / academy | `/knowledge`, `/academy` | Routes and seed content exist; thin demo content. | Route map | **B** | Not used in the initial content package. |
| F24 | Email / SMS delivery | API delivery layer | Development file inbox only; no real provider. | `capture-run.json`; setup notes | **E** | No production email/SMS claim. |
| F25 | Four locales | `fa`, `en`, `ar`, `de` | Persian and English landing/home captured; dictionaries exist for all four. | `raw/desktop-21-landing-english.png`, `raw/desktop-22-home-english.png` | **B** | Persian operational screens still leak English; Arabic/German not visually verified. |
| F26 | Accessibility | All scanned screens | axe-core scan of 8 screens. | `axe-run.json` | **B** | Automated scan only; keyboard/screen-reader testing incomplete. |

## Evidence integrity

- All screenshots are direct captures of `http://127.0.0.1:5390`; no mock HTML or recreated UI.
- Screenshot dimensions are recorded in `ASSET-MANIFEST.json` and were read from the PNG headers.
- Hashes (SHA-256) of every raw, derived, composed, and video asset are recorded in `ASSET-MANIFEST.json`.
- The composed assets contain the screenshot as an `<img>` inside an editorial frame; the UI itself is not redrawn or altered. Crops are documented per asset in the manifest.
- No patient data, customer data, passwords, API keys, or private names appear in the captures. The demo clinics use clearly synthetic names and `.lab` / `.demo` addresses.

## Claims that are explicitly unsupported

The following must not appear in copy based on this build:

- “AI-powered” or “autonomous” dental design.
- “Full CAD” or “CAD/CAM design suite.”
- “Certified,” “HIPAA-compliant,” “ISO-certified,” or similar.
- “Used by N labs” or any customer count.
- “Reduces turnaround by X%” or any ROI figure.
- “Real-time” beyond the actual server counts shown.
- “3D studio” as a working capability (blocked).
- “Email/SMS delivery” as a production feature.
