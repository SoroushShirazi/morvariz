# Screenshot Manifest

**Capture date:** 2026-12-13  
**App version:** `1.1.5+af05433c2c83e06be47fa870601a3c7402d0b227` (the version reported by the running Demo API)  
**Environment:** isolated Demo (`DentalLabOs_Demo`)  
**Data:** synthetic only  
**Machine-readable manifest:** `ASSET-MANIFEST.json` / `ASSET-MANIFEST.csv` (includes SHA-256, bytes, source screenshot, crop, approval/publication status)

## 1. Counts

| Layer | Count |
|---|---:|
| Raw screenshots | 39 |
| Derived crops | 16 |
| Instagram posts (EN + FA) | 10 |
| Instagram stories (EN + FA) | 6 |
| Raw workflow videos | 3 |
| **Total tracked assets** | **74** |

## 2. Best five for Instagram

| Rank | File | Page | Why |
|---|---|---|---|
| 1 | `raw/desktop-01-landing-hero.png` | `/welcome` | Strongest brand image; real 3D tooth stage |
| 2 | `raw/desktop-10-case-dental-chart.png` | Case C-2026-0004 | Distinctive clinical proof; FDI chart |
| 3 | `raw/desktop-11-quality-release.png` | Quality release | Trust story; 7/8 with a visible warning |
| 4 | `raw/desktop-14-control-tower.png` | Control tower | Operational breadth in one frame |
| 5 | `raw/desktop-16-shipments.png` | Shipments | Case-to-delivery promise with a real stepper |

## 3. Raw desktop captures (1440 × 1000 unless noted)

| File | Route | What it shows | Status |
|---|---|---|---|
| `desktop-01-landing-hero.png` | `/welcome` | Landing hero, 3D tooth stage | Verified |
| `desktop-02-landing-studio-stage.png` | `/welcome` | Hero lower stage + product-gallery heading | Verified |
| `desktop-03-login.png` | `/login` | Sign-in, Persian RTL, split stage | Verified |
| `desktop-04-home-top.png` | `/org/{org}` | Home top: needs-action + onboarding | Verified |
| `desktop-05-home-operations.png` | `/org/{org}` | Home operational cards | Verified |
| `desktop-06-home-full.png` | `/org/{org}` | Full page, 1440 × **4858** | Verified |
| `desktop-07-cases-top.png` | `/org/{org}/cases` | Cases page top; new-case wizard | Verified |
| `desktop-08-cases-table.png` | `/org/{org}/cases` | Cases table and status filters | Verified |
| `desktop-09-case-detail-top.png` | `/org/{org}/cases/703f…` | C-2026-0004 header and lifecycle | Verified |
| `desktop-10-case-dental-chart.png` | same | FDI chart, tooth 14 active | Verified |
| `desktop-11-quality-release.png` | `/org/{org}/quality-center?tab=release` | C-2026-0005, 7/8, ReadyWithWarnings | Verified |
| `desktop-12-finance-top.png` | `/org/{org}/finance` | Finance overview | Verified |
| `desktop-13-finance-invoices.png` | `/org/{org}/finance` | Invoice register / INV-2026-0001 | Verified |
| `desktop-14-control-tower.png` | `/org/{org}/control-tower` | Live-source metrics and flow | Verified |
| `desktop-15-production-board.png` | `/org/{org}/production` | Sparse board, 3 empty columns | Limit |
| `desktop-16-shipments.png` | `/org/{org}/shipments` | SHP-2026-0001, TRK-DEMO-1 | Verified |
| `desktop-17-inventory-top.png` | `/org/{org}/inventory` | Inventory command center | Verified |
| `desktop-18-inventory-balances.png` | `/org/{org}/inventory` | 20 pc on hand / 0 reserved | Verified |
| `desktop-19-clinics-top.png` | `/org/{org}/clinics` | New-clinic form, onboarding | Verified |
| `desktop-20-clinics-list.png` | `/org/{org}/clinics` | Clinic progress 1/5, 2/5 | Verified |
| `desktop-21-landing-english.png` | `/welcome` (en) | English landing, LTR | Verified |
| `desktop-22-home-english.png` | `/org/{org}` (en) | English home, LTR | Verified |
| `audit-studio-model-load-failure.png` | `/org/{org}/studio?caseId=703f…` | Studio crash after model load | **Blocked** |

## 4. Raw mobile captures (390 × 844 CSS; 780 × 1688 PNG)

| File | Route | What it shows | Status |
|---|---|---|---|
| `mobile-01-landing-hero.png` | `/welcome` | Mobile hero | Verified |
| `mobile-02-landing-studio.png` | `/welcome` | Mobile 3D stage + stale gallery | Limit |
| `mobile-03-login.png` | `/login` | Mobile sign-in; form below fold | Limit |
| `mobile-04-home.png` | `/org/{org}` | Mobile home | Verified |
| `mobile-05-home-stats.png` | `/org/{org}` | Mobile operational cards | Verified |
| `mobile-06-cases.png` | `/org/{org}/cases` | Mobile cases; wizard dominates | Limit |
| `mobile-08-case-detail.png` | Case detail | Mobile case header | Verified |
| `mobile-09-case-dental-chart.png` | Case detail | Chart clipped horizontally | Limit |
| `mobile-10-quality-release.png` | Quality release | Mobile 7/8 summary; tabs clipped | Limit |
| `mobile-11-finance.png` | Finance | Mobile finance; date truncated | Limit |
| `mobile-12-shipments.png` | Shipments | Mobile card; chips clipped | Limit |

## 5. Wide captures (1920 × 1080)

| File | Route | What it shows | Status |
|---|---|---|---|
| `wide-01-landing-hero.png` | `/welcome` | Wide landing hero | Verified |
| `wide-02-home.png` | `/org/{org}` | Wide home | Verified |
| `wide-03-case-dental-chart.png` | Case C-2026-0004 | Wide FDI chart | Verified |
| `wide-04-quality-release.png` | Quality release | Wide 7/8 readiness | Verified |
| `wide-05-control-tower.png` | Control tower | Wide live-source metrics | Verified |

## 6. Derived crops

| File | Source | Crop | Use |
|---|---|---|---|
| `derived/crop-landing-hero.png` | `desktop-01` | `x=0 y=0 w=1440 h=745` | Brand post |
| `derived/crop-chart.png` | `desktop-10` | `x=350 y=415 w=770 h=505` | Story |
| `derived/crop-chart-tight.png` | `desktop-10` | `x=350 y=440 w=770 h=480` | Post |
| `derived/crop-quality-release-2.png` | `desktop-11` | `x=35 y=430 w=1085 h=360` | EN post |
| `derived/crop-mobile-quality-summary.png` | `mobile-10` | `x=0 y=1160 w=780 h=340` | FA post / story |
| `derived/crop-control-tower-tall.png` | `desktop-14` | `x=35 y=205 w=1085 h=635` | Operations post |
| `derived/crop-control-tower.png` | `desktop-14` | `x=35 y=300 w=1085 h=350` | Superseded reference |
| `derived/crop-shipments-tall.png` | `desktop-16` | `x=35 y=190 w=1085 h=530` | Delivery post |
| `derived/crop-mobile-landing-hero.png` | `mobile-02` | `x=0 y=110 w=780 h=770` | Brand story |
| `derived/crop-finance.png` | `desktop-12` | `x=35 y=300 w=1085 h=340` | Reference |
| `derived/crop-case-header.png` | `desktop-09` | `x=35 y=100 w=1085 h=410` | Reference |
| `derived/crop-mobile-home.png` | `mobile-04` | `x=0 y=0 w=780 h=1050` | Reference |
| `derived/crop-mobile-quality.png` | `mobile-10` | `x=0 y=650 w=780 h=780` | Superseded |

## 7. Composed Instagram assets

### Posts (1080 × 1350)

| English | Persian | Source | Status |
|---|---|---|---|
| `posts/post-01-one-record.png` | `posts/fa/post-01-one-record.png` | `desktop-01` | Pending approval |
| `posts/post-02-tooth-truth.png` | `posts/fa/post-02-tooth-truth.png` | `desktop-10` | Pending approval |
| `posts/post-03-release-decision.png` | `posts/fa/post-03-release-decision.png` | `desktop-11` / `mobile-10` (FA) | Pending approval |
| `posts/post-04-whole-lab.png` | `posts/fa/post-04-whole-lab.png` | `desktop-14` | Pending approval |
| `posts/post-05-until-delivered.png` | `posts/fa/post-05-until-delivered.png` | `desktop-16` | Pending approval |

### Stories (1080 × 1920)

| English | Persian | Source | Status |
|---|---|---|---|
| `stories/story-01-operating-system.png` | `stories/fa/story-01-operating-system.png` | `mobile-02` | Pending approval |
| `stories/story-02-seven-checks.png` | `stories/fa/story-02-seven-checks.png` | `mobile-10` | Pending approval |
| `stories/story-03-tooth.png` | `stories/fa/story-03-tooth.png` | `desktop-10` | Pending approval |

## 8. Videos

| File | Scenario | Duration | Status |
|---|---|---|---|
| `report/videos/WF-01.webm` | Cases → case detail → chart | ~14 s | Raw, pending edit |
| `report/videos/WF-02.webm` | Quality release evaluation | ~12 s | Raw, pending edit |
| `report/videos/WF-03.webm` | Home → control tower | ~13 s | Raw, pending edit |

## 9. Authenticity rules applied

- All raw screenshots came from the running app at `http://127.0.0.1:5390`.
- No screenshot was reconstructed from source code.
- Composed assets place the screenshot as an image; UI elements are not redrawn.
- Crops are documented and traceable.
- Synthetic data only; no patient/customer data.
- Approval and publication are both “pending” for every asset.
