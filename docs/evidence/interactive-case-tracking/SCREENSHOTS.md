# Feature 37 — SCREENSHOTS.md

Captured from the running application (Kestrel API `http://127.0.0.1:5299`,
Vite web `http://127.0.0.1:5290`, database `DentalLabOs_Test_Mp33_E2E`,
Chrome, desktop 1280×800 and a 390×844 mobile viewport). All data is
synthetic Test-DB data created through the real APIs.

| File | Route | Viewport | User / scope | Locale | Scenario |
| --- | --- | --- | --- | --- | --- |
| `tracking-in-production-en.png` | `/portal/cases/{id}` | 1280×800 | F37 portal dentist | en | Accepted case with started production task + published schedule: “In production”, planned completion, real milestones and timeline |
| `tracking-comments-files-live-en.png` | `/portal/cases/{id}` | 1280×800 | F37 portal dentist | en | Customer comment, portal PNG upload, laboratory reply received live (SSE) and visible in the Updates panel |
| `tracking-dispatched-en.png` | `/portal/cases/{id}` | 1280×800 | F37 portal dentist | en | Live journey to shipment handover: “Dispatched”, completed milestones, delivery timeline |
| `tracking-delay-unavailable-en.png` | `/portal/cases/{id}` | 1280×800 | F37 portal dentist | en | Open task without schedule (honest unavailable) + verified past-due delay banner |
| `tracking-delay-fa.png` | `/portal/cases/{id}` | 1280×800 | F37 portal dentist | fa | Same case in Persian RTL |
| `tracking-mobile-fa.png` | `/portal/cases/{id}` | 390×844 | F37 portal dentist | fa | Mobile RTL, no horizontal overflow |
| `tracking-cross-clinic-denied-en.png` | `/portal/cases/{otherCaseId}` | 1280×800 | F37 portal dentist | en | Another clinic's case is a blind denial (no tracking content) |

Browser E2E: `frontend/e2e/mp37-evidence.spec.ts` (2 tests, passed).
