# Morvariz — Product Inventory (Evidence-Based)

**Date:** 2026-12-13  
**App version:** `1.1.5+af05433c2c83e06be47fa870601a3c7402d0b227` (the version reported by the running Demo API)  
**Frontend:** React 19, Vite 7, TypeScript, Tailwind 4, React Router 7  
**Backend:** ASP.NET Core (net10), EF Core, SQL Server, clean architecture  
**Package manager:** npm (frontend), NuGet/.NET (backend)  
**i18n:** Persian (`fa`), English (`en`), Arabic (`ar`), German (`de`); `fa`/`ar` are RTL  
**Demo stack:** API `http://127.0.0.1:5399`, web `http://127.0.0.1:5390`, database `DentalLabOs_Demo`  
**Demo org:** `Demo Dental Lab` (`bc574c18-db70-4bda-c037-08df593bf5a8`)  
**Demo data:** synthetic; cases `DEMO-1001 … DEMO-1008`; no patient or customer data.

## Status key

- **A — Verified and operational** in the live Demo stack during this audit.
- **B — Implemented but incomplete / limited** in the live Demo stack.
- **C — Demonstration-only** (sample/demo state, not production-complete).
- **D — Planned / not implemented.**
- **E — Blocked / inaccessible** in this environment.

| ID | Module | Status | Evidence | Notes |
|---|---|---|---|---|
| F01 | Public landing and brand stage | **A** | `raw/desktop-01-landing-hero.png`, `raw/desktop-02-landing-studio-stage.png`, `raw/desktop-21-landing-english.png`, `raw/mobile-01-landing-hero.png` | Live 3D tooth stage, Persian and English; real CTAs. Product gallery is stale (see F01-gallery). |
| F01-g | Landing product gallery | **B** | `raw/mobile-02-landing-studio.png` | The gallery image shows the old **DentalLab OS** wordmark and an older English UI. Current screenshots must replace it. |
| F02 | Authentication / sign-in | **A** | `raw/desktop-03-login.png`, `raw/mobile-03-login.png` | Real login against the Demo API; session redirects to the org workspace. Mobile form sits below the decorative hero. |
| F03 | Home operations dashboard | **A** | `raw/desktop-04-home-top.png`, `raw/desktop-05-home-operations.png`, `raw/desktop-06-home-full.png`, `raw/desktop-22-home-english.png` | Live counts and drill-downs; “needs action 0 / everything up to date” contradicts the pending-approval and pending-inspection cards. |
| F04 | Cases list | **A** | `raw/desktop-07-cases-top.png`, `raw/desktop-08-cases-table.png`, `raw/mobile-06-cases.png` | Real case table, statuses, filters, CSV, saved views. The new-case wizard is always open and dominates the page. |
| F05 | Case detail and lifecycle | **A** | `raw/desktop-09-case-detail-top.png`, `raw/mobile-08-case-detail.png` | Header, status, case number, clinic, lifecycle strip, next action, history. English action strings remain in the Persian UI. |
| F06 | FDI dental chart | **A** | `raw/desktop-10-case-dental-chart.png`, `raw/mobile-09-case-dental-chart.png` | Desktop is strong and domain-specific. Mobile clips half the mouth; no visible pan affordance. |
| F07 | Quality center / traceability | **B** | Browser inspection; no dedicated screenshot used | Traceability search works, but five empty sections expose English implementation sentences. |
| F08 | Quality release readiness | **A** | `raw/desktop-11-quality-release.png`, `raw/mobile-10-quality-release.png` | Real 7/8 release, `ReadyWithWarnings`, one retained production warning. Table keys/details are English; mobile tabs clip. |
| F09 | Quality inspection review / NCR / CAPA / holds / templates | **B** | Backend and routes inspected; not all exercised visually | Routes and services exist. This pass only exercised the release and inspection-review path. Do not claim full quality-module coverage. |
| F10 | Finance / invoice register | **A** | `raw/desktop-12-finance-top.png`, `raw/desktop-13-finance-invoices.png`, `raw/mobile-11-finance.png` | Issued invoice `INV-2026-0001` for `C-2026-0006`, PDF route present. Mobile date range truncates. |
| F11 | Production control tower | **A** | `raw/desktop-14-control-tower.png` | Live-source counters, flow bars, data-quality caveats. Technical metadata and ISO dates are exposed. |
| F12 | Production board | **B** | `raw/desktop-15-production-board.png` | Real board; only two cards and three empty columns in Demo. Forecast says “insufficient history.” Not demo-ready visually. |
| F13 | Shipments / dispatch | **A** | `raw/desktop-16-shipments.png`, `raw/mobile-12-shipments.png` | `SHP-2026-0001` for `C-2026-0005`, manual courier, `TRK-DEMO-1`, explicit stepper. Mobile status chips clip. |
| F14 | Inventory | **A** | `raw/desktop-17-inventory-top.png`, `raw/desktop-18-inventory-balances.png` | Location `Demo Main Stock`, items `DEMO-ZIR-BLK` / `DEMO-GLZ-PST`, receipt/balance 20 pc. Visually thin. |
| F15 | Clinics | **A** | `raw/desktop-19-clinics-top.png`, `raw/desktop-20-clinics-list.png` | Three demo clinics, onboarding progress, contact data. New-clinic form dominates. |
| F16 | Members / roles / branches / invitations | **B** | Seeded and exercised by the Demo seed; not visually captured | Owner + technician, Technician role with real permissions, branch created. UI not captured in this pass. |
| F17 | Digital Studio / 3D viewport | **E** | `raw/audit-studio-model-load-failure.png` | Loading the case STL or the sample throws `RangeError: Maximum call stack size exceeded` at `ModelViewport.tsx:248`. The route boundary shows the raw error. **Blocked.** |
| F18 | Design workspace / mesh intelligence / precision measurement | **B / E** | Routes exist; not exercised | Depends on the same Studio/three.js viewport; cannot be certified while F17 is blocked. Do not claim in marketing. |
| F19 | Dentist / clinic portal | **B** | Routes and backend exist; not captured | No clinic/dentist demo account was exercised in this pass. The marketing copy must not imply a fully verified portal experience. |
| F20 | Reports / analytics / forecasting | **B** | Routes and backend exist; not fully captured | Finance and control tower were verified; other reports were not. Forecast explicitly says history is insufficient. |
| F21 | SaaS subscription / billing | **B** | Route and services exist; no billing provider | Do not claim payment processing. |
| F22 | Integrations / partners | **B** | Routes exist; no external connectors | Do not claim live external integrations. |
| F23 | Knowledge / academy | **B** | Routes and content exist; thin demo content | Not used in the Instagram package. |
| F24 | Email / SMS delivery | **E** | Dev inbox/file sender only | No production provider. Do not claim real email/SMS delivery. |
| F25 | Four-locale UI | **B** | Persian and English captured; Arabic/German dictionaries exist | English is polished on landing/home, but Persian operational screens leak English. Not yet a clean four-locale product. |
| F26 | Accessibility | **B** | `axe-run.json` | Automated scan found color-contrast and accessible-name mismatches. Keyboard and screen-reader verification is not complete. |

## What is intentionally not claimed

- Full CAD design authoring.
- A working 3D measurement/studio workflow in this build.
- AI/model-backed intelligence. The product has deterministic rules and a “Copilot” surface; do not present it as an AI platform.
- Certifications, compliance, customer counts, ROI, or production-scale performance.
- Real email/SMS delivery.
- A fully verified dentist portal.

## Verified route map used in this audit

Public:
- `/welcome`
- `/login`

Authenticated (Demo org):
- `/org/{org}` — home
- `/org/{org}/cases`
- `/org/{org}/cases/{caseId}`
- `/org/{org}/quality-center?tab=release`
- `/org/{org}/finance`
- `/org/{org}/control-tower`
- `/org/{org}/production`
- `/org/{org}/shipments`
- `/org/{org}/inventory`
- `/org/{org}/clinics`
- `/org/{org}/studio?caseId={caseId}` — blocked

## Environment caveat

The Demo database was provisioned and seeded during this audit. The documented seed script has ordering/encoding defects; a temporary patched copy outside the repository was used to complete the seed. No application source was changed. See `UX-AUDIT.md` §10.
