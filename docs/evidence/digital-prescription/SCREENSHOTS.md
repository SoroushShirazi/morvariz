# Feature 38 — SCREENSHOTS.md

All captures are genuine screenshots from the running stack (Kestrel API
`http://127.0.0.1:5299`, Vite web `http://127.0.0.1:5290`, database
`DentalLabOs_Test_Mp33_E2E`, Chrome). Synthetic `F38-*` data only; no real
patient data. Spec: `frontend/e2e/mp38-evidence.spec.ts` (2 tests, passed).

| File | Route | Viewport | User / scope | Locale | What it proves |
| --- | --- | --- | --- | --- | --- |
| `prescription-unit-en.png` | `/portal/order` step 2 | 1280×800 | F38 portal dentist | en | Restoration unit with catalog item, FDI tooth chart (21 selected), shade + system, material, conditional implant toggle, unit instructions |
| `prescription-review-en.png` | `/portal/order` step 4 | 1280×800 | F38 portal dentist | en | Final review shows order notes, per-unit config **including unit instructions**, attached file name, duplicates area, Submit |
| `prescription-submitted-en.png` | `/portal/order` (submitted) | 1280×800 | F38 portal dentist | en | Server-confirmed submission state with case reference |
| `prescription-history-en.png` | `/portal/cases/{id}` | 1280×800 | F38 portal dentist | en | Case detail with unit notes, files, **prescription history** (lifecycle events + revision list) |
| `prescription-revision-en.png` | `/portal/cases/{id}` | 1280×800 | F38 portal dentist | en | Submitted revision acknowledged; new revision visible, prior history intact |
| `prescription-validation-en.png` | `/portal/order` step 2 | 1280×800 | F38 portal dentist | en | Invalid FDI blocked with per-unit error; entered unit data preserved |
| `prescription-mobile-fa.png` | `/portal/cases/{id}` | 390×844 | F38 portal dentist | fa | Persian RTL tracking + milestones, Jalali dates, no horizontal overflow |
