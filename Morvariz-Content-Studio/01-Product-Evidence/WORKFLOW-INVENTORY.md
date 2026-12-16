# Workflow Inventory — Verified on the Live Demo

**Role used:** `demo.owner` (owner / Administrator, full demo access)  
**Environment:** `DentalLabOs_Demo`, synthetic records only  
**Web:** `http://127.0.0.1:5390`  
**API:** `http://127.0.0.1:5399`

| ID | Workflow | Start | Steps actually performed | Final state | Evidence | Status |
|---|---|---|---|---|---|---|
| WF-01 | Cases → case detail → FDI chart | `/org/{org}/cases` | Scrolled past the new-case wizard to the table; opened C-2026-0004 (`DEMO-1004`); scrolled to the dental chart. | Case detail with the FDI chart visible and tooth 14 active. | `raw/desktop-08-cases-table.png`, `raw/desktop-09-case-detail-top.png`, `raw/desktop-10-case-dental-chart.png`, `report/videos/WF-01.webm` | **Verified** |
| WF-02 | Quality release readiness | `/org/{org}/quality-center` → release tab | Opened the release tab; entered C-2026-0005; evaluated readiness. | `ReadyWithWarnings`, 7/8 checks, one production warning, approved release history. | `raw/desktop-11-quality-release.png`, `report/videos/WF-02.webm` | **Verified** |
| WF-03 | Home operations → control tower | `/org/{org}` | Scrolled to the live operational cards; opened the control tower. | Control tower with live-source counters and flow. | `raw/desktop-04-home-top.png`, `raw/desktop-05-home-operations.png`, `raw/desktop-14-control-tower.png`, `report/videos/WF-03.webm` | **Verified** |
| WF-04 | Case → quality inspection → review → release → completion | `/org/{org}/cases` + quality API | Created a final inspection on C-2026-0005; approved the inspection review; requested and approved the quality release; completed the case. | C-2026-0005 completed with an approved release. | API responses; `raw/desktop-11-quality-release.png`; `report/videos/WF-02.webm` | **Verified via API + UI evidence** |
| WF-05 | Shipment → ready → handover | `/org/{org}/shipments` | Created a shipment for C-2026-0005; marked ready; recorded handover with `CourierManual` and `TRK-DEMO-1`. | `SHP-2026-0001` in transit, tracking reference recorded. | `raw/desktop-16-shipments.png`, `raw/mobile-12-shipments.png` | **Verified via API + UI evidence** |
| WF-06 | Inventory location → item → receipt → balance | `/org/{org}/inventory` | Created location `Demo Main Stock`; created items `DEMO-ZIR-BLK` and `DEMO-GLZ-PST`; received 20 pc of `DEMO-ZIR-BLK`; observed the balance. | 20 pc on hand, 0 reserved, 20 available. | `raw/desktop-17-inventory-top.png`, `raw/desktop-18-inventory-balances.png` | **Verified via API + UI evidence** |
| WF-07 | Invoice → issue | `/org/{org}/finance` | Created an invoice for C-2026-0006; issued it; observed `INV-2026-0001`, total 80 USD, balance 80 USD. | Issued invoice with PDF action. | `raw/desktop-12-finance-top.png`, `raw/desktop-13-finance-invoices.png` | **Verified via API + UI evidence** |
| WF-08 | Login → home | `/login` | Filled the real form with the demo owner; submitted; landed on the org home. | Authenticated workspace. | `raw/desktop-03-login.png`, `raw/desktop-04-home-top.png` | **Verified** |
| WF-09 | Desktop → mobile responsive check | Multiple app routes | Loaded home, cases, case detail, dental chart, quality release, finance, shipments at 390×844. | All load; several responsive failures recorded. | `raw/mobile-*.png` | **Verified with defects** |
| WF-10 | Studio model load | `/org/{org}/studio?caseId={caseId}` | Opened the studio; clicked the case STL; retried with the sample model. | `RangeError: Maximum call stack size exceeded`; error boundary. | `raw/audit-studio-model-load-failure.png`, `capture-run.json` | **Blocked** |
| WF-11 | Mobile login | `/login` at 390×844 | Loaded the page; observed the form below the decorative stage. | Form fields below the fold; requires scroll. | `raw/mobile-03-login.png` | **Verified with defect** |
| WF-12 | Mobile dental chart | Case detail at 390×844 | Scrolled to the chart. | Only half the mouth visible; horizontal scroll required. | `raw/mobile-09-case-dental-chart.png` | **Verified with defect** |

## What “verified” means here

- The workflow was performed on the running Demo stack, not on a mock.
- The final state is visible in a screenshot or a real API response.
- “Verified via API + UI evidence” means the write was performed through the product's own HTTP API (no direct SQL writes) and the resulting state was observed in the UI.
- No workflow was performed on Dev, Test, E2E, or production data.
- No destructive database operation was used.

## What was not verified

- Dentist/clinic portal end-to-end (no clinic account exercised).
- Full quality-module tabs (NCR, CAPA, holds, templates) beyond the release/inspection path.
- Digital Studio measurement, comparison, review-room, and export flows (blocked by the viewport crash).
- Production board with a representative volume.
- Real email/SMS delivery.
- Arabic and German UI at runtime.
- Keyboard-only traversal and screen-reader behavior.
