# 07 — Photography Direction (Agent 09 / Photographer & Image Art Director)

Repo: `C:\Users\sydev01\source\repos\DentalLab Git` · Scope: read-only inventory of real
photography / product imagery already in repo, classified per episode CR-001…CR-018 for the
MORVARIZ CASE ROOM redesign (`docs/creative-redesign/EXECUTION-PLAN.md`). This file is the
only output of this agent. No source image was edited, moved, renamed or downloaded.

## Verdict in one paragraph

**The repo contains zero real photographs of a dental laboratory.** No people, hands,
benches, milling machines, scanners, shade guides, crowns, shelves, parcels or clinic
interiors were found anywhere in the inventoried trees. Everything usable is one of:
(A) real screenshots of the Morvariz/DentalLab OS app running on **synthetic demo data**,
(B) 3D/mesh renders and flat graphics, or (C) the already-typeset case-room carousel
JPEGs (typography + vector motif, sampled: `cr-004-shade/01.jpg`). Therefore every
episode below is classified as screenshot-usable-with-demo-label, illustrative-only,
and/or **GAP — needs a new shoot**. Nothing in the repo may be captioned as a photograph
of Morvariz operations, a real case, a real clinic, or a real facility. All episode
stories are synthetic demo scenarios by design (`case-room-data*.cjs` header:
“Every episode is a synthetic demo case; no real patient or clinic data”), so even a
future real-lab shoot must be captioned as a staged recreation of a fictional case —
real bench, real process, fictional paperwork.

---

## 1. Method — what was inventoried and opened

Inventoried (file listings + previews + dimensions):

| Tree | Count found | Nature |
|---|---|---|
| `Morvariz-Content-Studio/02-Raw-Captures/raw/*.png` | 39 (22 desktop, 11 mobile, 5 wide, 1 audit) | Persian RTL app captures, 1440×1000 desktop verified, “Demo Dental Lab / Administrator” workspace |
| `Morvariz-Content-Studio/02-Raw-Captures/raw/derived/*.png` | 16 crops | Tight crops of the captures above (chart, quality, control tower, shipments, finance, heroes) |
| `deploy/windows/stage/frontend/landing/*.png` | 9, each 1280×720 | English “DentalLab OS Workspace” product shots, demo clinics/cases |
| `docs/engineering/batch-106/evidence/studio-*.png` | 3, each 1280×800 | English Digital Studio E2E captures, sample STL |
| `docs/evidence/**` | 241 PNGs / 20+ feature folders | English (+ some fa) QA/evidence screenshots: `case-presentation/` 18, `equipment-intelligence-center/` 24, `smart-inventory-material-traceability/screenshots/` 26, `intake/` 18, `documents/` 19, `copilot/` 16, `forecasting/` 21, `workflow/` 14, `customer-clinic-experience/`, `digital-prescription/`, `interactive-case-tracking/`, `quality-management-product-conformity/`, `unified-production-execution/`, `screenshots/` 62, etc. |
| `frontend/public/og-cover.png` | 1, 1200×630 | Flat graphic (wordmark + white tooth pictogram), not a photo |
| `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/` | 18 episodes × 10 JPEG (360 JPGs studio-wide) | Current published carousel graphics — typography/vector, no photography |
| Episode source of truth | `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (CR-001…008) + `case-room-data-extra.cjs` (CR-009…018) | Titles, scenes, evidence rows quoted per episode below |

Opened with the read tool and eyeballed (30 images): landing hero + its derived crop;
`desktop-02-landing-studio-stage`; `desktop-10-case-dental-chart` + `crop-chart-tight`;
`desktop-11-quality-release`; `controls`: `desktop-14-control-tower`,
`desktop-15-production-board`; `desktop-12-finance-top`; `desktop-17-inventory-top`;
`desktop-16-shipments`; `mobile-10-quality-release`; `audit-studio-model-load-failure`;
landing `ops-overview`, `case-detail`, `production-board`, `digital-studio`,
`mesh-intelligence`, `precision-measurement`, `dentist-portal`, `analytics`;
`studio-model-loaded-en` (batch-106); `og-cover.png`; `cadcam/desktop-rtl`;
`equipment-registry-en`; `customer-portal-readonly-en`; `prescription-submitted-en`;
`inventory-count-variance-en`; `cp-models-desktop-en`; `cr-004-shade/01.jpg`.
Assets below marked “by filename” were inventoried but **not** opened — they are
candidates only and must be opened at selection time before any publication use.
No `.jpg/.jpeg` photography exists under `frontend/`, `deploy/` or `docs/` outside the
processed carousel graphics (searched; result empty).

---

## 2. Classification vocabulary (use verbatim in production)

| Code | Meaning | May be published as |
|---|---|---|
| **A — Usable real product asset** | A genuine screenshot/render of this product. Not a photograph. | “Product view — demo data / نمای محصول — دادهٔ نمایشی”. Never as a real case, clinic or metric. |
| **B — Illustrative-only** | 3D render, pictogram, vector motif, or screenshot whose content would mislead if read literally. | Labelled “Illustrative render / تصویر نمایشی — not a photograph”. Never as evidence of a physical object, machine, shade, or facility. |
| **C — GAP** | No usable image exists. Needs the new shoot specified, or a deliberate no-image typographic slide. | Nothing until shot. Stock photos and AI/fake facilities are **not** substitutes. |
| **R — Reject for publication** | Error screens, empty/zero states presented as heroes, raw UUID/demo strings, misleading sample metrics. | Internal QA only. |

Mandatory stamps on every published image (in-slide, legible at phone size, not only in caption):

- A: `نمای محصول Morvariz — دادهٔ نمایشی` / EN `Morvariz product view — demo data`
- B: `تصویر نمایشی — عکس نیست` / EN `Illustrative render — not a photograph`
- New real photos of recreated scenes: `عکس واقعی از میز کار — پرونده و برگه‌ها نمایشی‌اند`
  / EN `Real photograph of bench work — case and paperwork are staged demo props`

---

## 3. Inventory findings by collection

### 3.1 `02-Raw-Captures/raw/` (fa, RTL) — the strongest A-assets, with caveats

- **What it is:** real captures of the Persian app in a workspace footer-labelled
  “Demo Dental Lab — Administrator”. Verified visually: landing hero, case dental
  chart (FDI, tooth 14 selected), quality release **7/8 with 1 warning (production)**,
  production board (2 open demo jobs: “Stain and glaze implant cro… C-2026-0007”,
  “Mill zirconia coping C-2026-0003”, assignee `demo-tech`), control tower (mostly
  zeros), finance (USD $0.00 / $80.00 demo amounts), inventory (`DEMO-ZIR-BLK`
  Zirconia blank 98mm, 20 pc, “Demo Main Stock”), shipments
  (`SHP-2026-0001`, “Demo Kids Dentistry”, `TRK-DEMO-1`, “Demo St 1, Tehran”).
- **Demo caveat (visible in-frame, must stay until re-captured):** “Demo Dental Lab”,
  `demo-tech`, `DEMO-…` SKUs, case numbers `C-2026-000x`, and a raw UUID
  (`fde9adb7-532f-4707-a5bf-08df593c2193`) in quality-release/search fields.
  The word “Demo” in-frame is honest — keep it or re-capture with a clean labelled
  demo workspace; never crop it out to imply a real lab while keeping demo rows.
- **Usability limits:** full nav chrome + tiny table text; legible only as a cropped
  card at 4:5 carousel size, with the crop focused on the evidence region (the
  existing `derived/crop-*.png`, 22–71 KB, are the right instinct but several are
  low-resolution — re-export crops from the 1440px originals at 2×, do not upscale).
- **Empty-state problem:** operations/control-tower/production frames are mostly
  “0 / no tasks”. Honest, but weak and easily misread as a busy lab. Do not use as
  covers; usable only where the story *is* emptiness (CR-011/012 need care, §5).
- `audit-studio-model-load-failure.png` (1440×1000): app error screen
  (“Maximum call stack size exceeded”). **R — never publish.**

### 3.2 `deploy/windows/stage/frontend/landing/` (en, 1280×720 ×9)

- `ops-overview.png` — Operations dashboard, 2 open cases, rest zeros, empty chart.
  A for internal-product evidence; **R as hero** (a near-empty dashboard proves nothing).
- `case-detail.png` — `C-2026-0001`, “Type Clinic”, Rush/Accepted, “no assignee”,
  readiness warnings (no file, no due date). Excellent honest A-asset for CR-001/003
  *if* demo-labelled; the “Test · Type Clinic” strings mark it synthetic.
- `production-board.png` — English board, 1 “Mill job”, three empty columns. A (demo).
- `digital-studio.png` — grey upper-arch mesh (`bodyParts3D-teeth.stl · v1`,
  39,728 triangles). **B**: it is the provided **sample** STL, a complete generic
  arch — it does not show a missing corner, a patient scan, or shade. Framing here
  (whole arch, “Upper arch” label) is far better than batch-106’s close-up.
- `mesh-intelligence.png` / `precision-measurement.png` — analysis panels for the
  same sample file (“raw coordinate units, not millimetres” — honest caveat in-frame).
  A/B supporting detail for CR-002/017; text-heavy, crop to one stat card at most.
- `dentist-portal.png` — “Shot Clinic”, `SHOTr-…` IDs, Rush + Submitted/Completed.
  A for CR-003/014 with demo label; ID strings are synthetic and must not be
  presented as clinic identifiers.
- `analytics.png` — includes “Satisfaction 1.00, Low scores 1, small sample”.
  **R for any marketing claim**; A only as a demo-UI texture with the small-sample
  warning visible. Never crop the number without the warning.
- `cases.png` (not opened; by filename) — candidate A for case-list slides;
  verify content/IDs before use.

### 3.3 `docs/engineering/batch-106/evidence/studio-*.png` (1280×800)

- `studio-model-loaded-en.png` — Digital Studio on `arch-upper.stl` /
  “a labeled sample”, case `C-2026-0001 B106-73497`, E2E lab footer. The viewport
  is an **extreme close-up with teeth cropped at every edge** — visually confusing.
  **R as cover/art**; B only, heavily cropped to the model panel, and only with
  “sample model” labelling. Prefer `landing/digital-studio.png` for the arch.
- `studio-role-groups-en.png`, `studio-role-reassigned-en.png` (by filename) —
  role/permission evidence; candidates for CR-013/016 *after opening*. Likely
  text-heavy tables → typographic treatment usually better than a photo/screenshot.

### 3.4 `docs/evidence/**` (241 PNGs) — deep QA evidence, selective A-value

Verified strengths (opened): `cadcam/desktop-rtl.png` (fa CAD/CAM traceability:
Mill→Sinter, LOT-183614, “Awaiting clinical shade confirmation” — rich but tiny
full-page text; crop one card only), `equipment-registry-en.png` (E2E Milling Unit,
“Ceramill Motion 2” *named in text* — there is **no photograph of that or any
machine**, so CR-009 must never pair this screenshot with a stock mill photo and
imply identity), `inventory-count-variance-en.png` (cycle-count variance UI — strong
for CR-012 as evidence texture), `cp-models-desktop-en.png` (“preview is not clinical
validation” — in-frame honesty to preserve), `customer-portal-readonly-en.png` and
`prescription-submitted-en.png` (clean portal states for CR-014/017, demo clinics).
Filename-candidates worth opening at selection: `cp-timeline-…`, `cp-documents-…`,
`cp-media-…`, `intake-clinic-files/clarification-…`, `tracking-dispatched/in-production-…`,
`wf-rework-en.png`, `execution-material-shortage-en.png`, `quality-release-blocked-en.png`,
`inventory-lot-detail-…`, `doc-classification-…`. Rule: **unopened = unusable**;
open, check for real IDs/UUIDs/demo strings, then classify A/B/R in the asset manifest.

### 3.5 Renders & graphics (all B)

- `desktop-01-landing-hero.png` / `derived/crop-landing-hero.png`: glossy white
  single-tooth 3D render on dark navy (Persian hero copy). Attractive brand motif;
  **not** a photograph of a crown/restoration and its pure-white rendering must
  never illustrate shade (CR-004). B, brand/cover-backdrop use only.
- `frontend/public/og-cover.png` (1200×630): flat white tooth pictogram + EN claim.
  B/graphic. Fine as a closing/end-card system element; contains an English
  marketing claim — do not reuse as photographic evidence on any episode.
- Processed case-room JPEGs (sampled CR-004/01): zine typography + hand-drawn
  shade-card motif, footer “دادهٔ نمایشی · سناریوی ساختگی”. This is the correct
  honesty pattern to keep. These are *the thing being redesigned*, not source photos.

### 3.6 What does not exist (searched, absent)

People/faces/hands · lab benches · mills/sinters/printers/scanners (devices) ·
shade guides/tabs · physical crowns/bridges/models · zirconia discs/blocks ·
shelves/racks · parcels/couriers/signatures · phones-in-hand at a bench ·
clinic interiors · intraoral/patient imagery (must stay absent — see §4.4).
Also absent: any image release/consent paperwork, model releases, or location
permissions in the inventoried trees. A shoot must create them (§6).

---

## 4. Art-direction rules for all imagery

### 4.1 Truth rules (non-negotiable)
1. Never present B (render/graphic/stock/AI) as a photograph, and never present any
   image as “our lab / our clinic / our customer” unless it was actually shot there
   with written permission and the caption says so.
2. No random stock fills (generic smiling dentist, generic lab, random mill) to
   “add warmth”. A stock photo that cannot be proven to be Morvariz is a defect, not decoration.
3. No fake screenshots: do not mock up app UI, chats, timestamps, signatures or
   tracking numbers in the renderer. Screenshots must be real captures of the real
   app (re-captured demo workspace, §4.3), photos must be camera files.
4. Real photos of recreated scenes must say the *case/props* are staged demo props.
   Actors’ hands/gloves are fine; invented patient/clinic identity is not.
5. Metrics/amounts visible in any reused screenshot (finance $80.00, satisfaction
   1.00, 7/8, case counts) are demo values — label them, or re-capture without them.
   Never crop a number free of its warning context (“small sample”, “raw units”).

### 4.2 Reuse rules for existing A-assets
- Prefer re-capture (§4.3) over reuse. Reuse only `derived/`-style tight crops at
  native resolution, ≥1080px wide for a 4:5 slide, with demo stamp burned into the
  slide layout (not relied on from in-frame “Demo” text alone).
- Redact/avoid: raw UUIDs, `SHOTr/A-…` long IDs, personal-search strings. If a
  screenshot’s story needs the ID hidden, re-capture — blurring looks forensic and
  implies a real record exists.
- Language consistency: fa episodes use fa captures (02-Raw-Captures); en landing
  shots are secondary/texture only. Do not mix “DentalLab OS” EN chrome into a fa
  hero slide, and do not present the old EN brand chrome as the current fa product.
- One screenshot per episode maximum as evidence; the rest of the carousel stays
  typographic/vector. A screenshot wall reads as documentation, not a Case Room.

### 4.3 Re-capture protocol (before any A-asset is published at hero size)
Fresh demo workspace seeded for editorial use: one named demo case per story beat,
fa RTL, 2× DPR, hide UUID/search-field contents, populate only the exact card the
episode needs (no zeros where the story needs a row), footer/workspace visibly
demo-labelled, export PNG + keep the un-cropped frame in the asset manifest with
capture date/app version. Record: file, viewport, locale, seed ID, stamp text.

### 4.4 Privacy & clinical safety
- No patients, no intraoral photos, no faces required (hands/over-shoulder only),
  no real clinic names/logos/addresses, no real lot/serial numbers (props use
  fictional `DEMO-…` labels matching the screenshots), strip EXIF/GPS on export,
  no screens showing personal chats/photos — device screens show only the real
  Morvariz demo app or blank/backs (§5, PH-13).
- Dental accuracy (coordinates with Agent 05): shade tabs/crowns/models in photos
  must be physically correct specimens handled correctly (tweezers, tray, gloves
  as the real workflow requires), photographed colour-true where shade matters.
  A grey STL sample must never stand in for a shade or margin photo.

### 4.5 Look of the new shoot (single coherent set)
- **Palette/light:** bench photography in soft neutral daylight (window + large
  diffuser, ~5000–5600K) on the existing bench surfaces; no moody tungsten on
  shade-critical shots. Warm practicals allowed only on non-colour-critical mood
  details (handoff, parcel) and never mixed into CR-004 frames.
- **Angles:** 45° over-shoulder bench views and true top-down flat-lays (job card +
  tray + phone) as the reusable grammar; covers get copy-space on the lead side
  (check CR accent per episode). Avoid straight-on “facility hero” wide shots.
- **Delivery:** RAW + sRGB JPEG, ≥6000px long edge, colour-checker frame captured
  for PH-03/PH-02, 4:5-safe centre crop + landscape alt, file names `PH-##_…`.
  Keep one consistent bench/lighting across all episodes so the set reads as one lab.

---

## 5. Per-episode classification CR-001…CR-018

Verdicts are per episode: **Cover** (slide-1 image slot) and **Evidence** (the
“سند ۱” slot). “Usable now” always means with the §2 stamp and §4.2 cropping.

| CR | Episode (genre) | Verdict | Usable real asset now (path — shows — caveat) | Illustrative-only | GAP → shoot (see §6 IDs) |
|---|---|---|---|---|---|
| **CR-001** | version — versions & handoffs | Cover: **C**. Evidence: **A** | `landing/case-detail.png` — case C-2026-0001 v1, Rush, unassigned, readiness warnings — demo clinic “Type Clinic”; fa alt `raw/desktop-09-case-detail-top.png` (by filename). Shows a case header, **not** two versions. | Hero tooth render (brand only). | **PH-01** bench slip vs. screen (two job cards V1/V2, one crossed) + hands holding card. The V1/V2 *comparison* itself stays typographic — do not fake two app screens. |
| **CR-002** | impression — intake & scans | Cover: **B→C**. Evidence: **B** | `landing/digital-studio.png` — grey complete upper arch, sample STL v1 — demo/sample only. | Same arch + `batch-106/studio-model-loaded-en.png` (R as art, §3.3). Neither shows a missing corner. | **PH-02** scanner-workstation over-shoulder: real scanner/monitor with a visibly incomplete arch + technician hand pointing at the gap. Colour-true screen capture of the *real* app on the monitor; no invented “hole” graphic over a complete arch. |
| **CR-003** | urgent — urgent orders | Cover: **C**. Evidence: **A** | `landing/case-detail.png` (Rush badge, no due date) + `landing/dentist-portal.png` (Rush/Submitted demo rows) — both synthetic IDs/clinics. | — | **PH-10** reception desk: phone + paper diary + job card, clock showing evening; over-shoulder, no faces, no fake chat/call UI on screen. |
| **CR-004** | shade — shade & visual reference | Cover: **C (priority)**. Evidence: **C** | *None.* No shade-tab or crown photograph exists. Landing-hero white tooth render is **B and colour-misleading** for this episode. | Current vector shade cards (CR-004/01) — keep as motif, not evidence. | **PH-03 — hero shoot of the whole set.** Real shade guide open at A1/A2, physical crown/model beside it, neutral D65 light, colour checker, 45° + top-down. Never grade these frames warm. |
| **CR-005** | release — QC & release | Cover: **C**. Evidence: **A (best in repo)** | `raw/desktop-11-quality-release.png` + `derived/crop-quality-release*.png` + `mobile-10-quality-release.png` — 7/8 checks, 1 production Warning, “ready with warning” — this *is* the episode’s evidence. Caveat: raw UUID + demo case `C-2026-0005`; re-capture per §4.3 before hero use. | — | **PH-04** QC bench: hands with tweezers inspecting a restoration under magnification lamp, checklist on clipboard. Lamp light neutral; no stamp/signing staged here (that’s CR-016). |
| **CR-006** | delivery — dispatch & delivery | Cover: **C**. Evidence: **A** | `raw/desktop-16-shipments.png` + `derived/crop-shipments*.png` — `SHP-2026-0001`, in-transit, “Demo Kids Dentistry”, `TRK-DEMO-1` — honestly demo-labelled in-frame. | — | **PH-08** dispatch bench: taped parcel with fictional demo label, tracking card beside it; handover variant: two gloved/bare hands exchanging parcel at a counter (no faces, no courier branding). |
| **CR-007** | invoice — finance & invoices | Cover: **C/B**. Evidence: **A (weak)** | `raw/desktop-12-finance-top.png` + `desktop-13-finance-invoices.png` (by filename) — demo USD amounts ($0.00/$80.00), forecast-not-balance wording. Usable only as a cropped card with demo stamp; **never** quote its numbers. | — | **PH-09** finance desk flat-lay: printed invoice prop (fictional amounts, “نمونه” watermark) + calculator + ledger — paper props only, no real bank UI. Or stay typographic (acceptable; finance photos date quickly). |
| **CR-008** | stock — inventory & traceability | Cover: **C**. Evidence: **A** | `raw/desktop-17-inventory-top.png` — `DEMO-ZIR-BLK` 20 pc on hand, “Demo Main Stock” — demo-labelled, story-accurate. Plus `evidence/smart-inventory…/inventory-lot-detail-en.png` (by filename). | — | **PH-07** shelf: zirconia discs/blocks in labelled compartments (fictional DEMO lots), one empty slot, hand reaching. Top-down + 45° shelf view. |
| **CR-009** | equipment — equipment & calibration | Cover: **C**. Evidence: **A (text-only)** | `equipment-registry-en.png` — E2E Milling Unit row, “Ceramill Motion 2” in *text*, availability state. There is no machine photo; pairing with any stock mill would fabricate identity. `cadcam/desktop-rtl.png` corroborates Mill→Sinter flow (tiny text). | — | **PH-05** real milling machine, door closed, status light, job queue cards on the bench beside it; three-quarter angle, brand marks secondary/unreadable. Caption: real machine in a partner lab, case staged. Do **not** claim it is the screenshot’s model. |
| **CR-010** | price — pricing & contracts | Cover: **C (typographic OK)**. Evidence: **A (weak)** | Finance captures as CR-007 (demo amounts — label, never quote). No contract/catalogue screenshot verified opened. | Motif `tag` vector. | Optional **PH-09b**: catalogue/price-list pages + job card on desk (fictional DEMO price list prop). Lowest shoot priority — a clean typographic evidence slide is fully acceptable here. |
| **CR-011** | rework — job costing | Cover: **C**. Evidence: **A/B** | `landing/production-board.png` has a “Rework: All” filter but empty columns — honest emptiness, weak evidence. `evidence/workflow/wf-rework-en.png` (by filename, must open). | — | **PH-11** returned tray: same job tray coming back to the bench with a “بازسازی” job card, hands placing it down; flat-lay variant with two crossed-out cards + material offcuts. Staged-recreation caption mandatory. |
| **CR-012** | count — stock count & reconciliation | Cover: **C**. Evidence: **A** | `inventory-count-variance-en.png` — cycle-count creation/variance UI with demo rack/count IDs. Strongest stock evidence; keep “E2E/demo” IDs visible or re-capture. | — | **PH-12** count in action: hand + clipboard/scanner at the shelf from PH-07, counting discs; top-down clipboard variant. Reuse PH-07 location/lighting. |
| **CR-013** | newtech — case knowledge / handover of case | Cover: **C**. Evidence: **A (by filename)** | Candidates: `case-presentation/cp-timeline-desktop-en.png`, `cp-documents-desktop-en.png` (open before use). Opened anchor: `cp-models-desktop-en.png` (timeline-adjacent case view, “not clinical validation”). | — | **PH-13a** over-shoulder: new technician (hands only) reading the timeline on the real app screen at the bench, previous job card face-down beside keyboard. Screen must be a real demo capture (can be shot live or composited from a §4.3 re-capture — never invented UI). |
| **CR-014** | status — status & clinic collaboration | Cover: **C**. Evidence: **A** | `customer-portal-readonly-en.png` + `dentist-portal.png` + `prescription-submitted-en.png` — clean portal/status states, demo clinics/IDs. Candidates (by filename): `interactive-case-tracking/tracking-in-production-en.png`, `tracking-dispatched-en.png`. | — | **PH-10b** (reuse PH-10 set): receptionist-side phone + job card, screen showing the *real* portal status (demo), over-shoulder. No fake “clinic calling” chat overlay. |
| **CR-015** | shift — shift handoff | Cover: **C**. Evidence: **A (weak)** | `desktop-15-production-board.png` / `desktop-14-control-tower.png` — board/tower with demo-tech rows and many zeros. Evidence texture only. | — | **PH-14** handoff on the line: tray + job card exchanged between two sets of hands at the production bench, next-shift card clipped on top; 45° over-shoulder, neutral light. No faces required. |
| **CR-016** | signature — approvals & audit trail | Cover: **C**. Evidence: **C/A-by-filename** | Candidates (open first): `landing/case-detail.png` “Design approvals” tab is visible in-frame; `studio-role-reassigned-en.png`; QA approval-release shots under `quality-management…/quality-release-approved-en.png` (by filename). No signature/approval *photograph* exists. | — | **PH-15** hand signing an approval form prop (fictional name/scribble, “نمونهٔ نمایشی” footer on the prop) + stamp resting beside it; tight crop on hand/pen/form only. Never present as a real approval record. |
| **CR-017** | files — case files & attachments | Cover: **C (pilot)**. Evidence: **A (by filename)/B** | Candidates: `cp-documents-…`, `cp-media-…`, `intake-clinic-files-en.png`, `doc-…` set (open first). Opened anchor: `mesh-intelligence.png` (file identity/version card for the sample STL). | Grey arch STL (B). | **PH-13** scattered-files flat-lay: personal phone (back/blank), reception laptop (closed or Morvariz Files demo screen), folder + USB/card reader on the bench — devices *around* the case, files nowhere on them. This is the anti-stock shot: messy real bench, no chat screenshots anywhere. |
| **CR-018** | finale — one case record | Cover: **B (keep graphic)**. Evidence: **A (montage)** | `og-cover.png` (graphic end-card) + `desktop-14-control-tower.png` crop (whole-journey tiles, mostly zeros — crop success states only with demo stamp) + landing hero (B). | Hero tooth render + og pictogram — appropriate *as graphics*. | **PH-16 (optional, only if a real partner lab grants permission)** single travelling tray photographed at 3 bench stations (intake→production→QC) as a triptych. **Do not** shoot a fake “Morvariz facility” wide. If permission/location is not real, finale stays graphic — that is the honest choice. |

Episode titles/genres/scenes above are from `case-room-data*.cjs` +
`case-room-data-extra.cjs` (CR-001 versions, 002 impression/scan, 003 urgent,
004 shade, 005 release, 006 delivery, 007 invoice, 008 stock, 009 equipment,
010 price, 011 rework, 012 count, 013 newtech/knowledge, 014 status,
015 shift, 016 signature, 017 files, 018 finale/one record).

---

## 6. New-shoot shot list (one coherent set; staged-recreation captions)

Shoot in **one real dental laboratory with written permission** (partner/client lab;
the facility is never captioned as “Morvariz’s lab”). All paperwork, labels, amounts,
names and signatures are fictional demo props, watermarked نمونه/DEMO on the prop
itself where readably framed. Hands only — no faces, no patients, no clinic logos.
Pilot priority per execution plan: **CR-001, CR-004, CR-017 → PH-01, PH-03, PH-13**.

| ID | Episodes | Subject | Angle / framing | Lighting | Avoid |
|---|---|---|---|---|---|
| PH-01 | 001 (+013,015 reuse) | Bench job cards: V1 card under a crossed V2 slip (“A2 / لبهٔ تیز”), pen, tray edge; hands holding V2 card toward screen | 45° over-shoulder + top-down pair; copy-space right (fa lead) | Neutral bench daylight, soft shadow | Fake second app screen; readable real names; warm shade-distorting light |
| PH-02 | 002 | Scanner workstation: intraoral/lab scanner handpiece resting in cradle, monitor showing incomplete-arch model (real app demo view), hand pointing at gap | Over-shoulder toward monitor; monitor legible, hand at gap | 5000–5600K, screen-balanced; colour-checker frame for the arch greys | Invented “hole” graphics; patient/mouth; complete sample arch passed off as incomplete |
| PH-03 | **004 (hero)** | Open shade guide at A1/A2 + physical crown/model on tray + job card; second frame: tabs fanned, crown between A1/A2 | 45° close + true top-down; crown centre, tabs readable, copy-space top | **Controlled neutral daylight/D65 only**, colour checker + grey card in first frame; no tungsten, no mixed practicals | Beauty grading, pure-white render look, teeth/jewellery props, any digital shade overlay |
| PH-04 | 005 | QC inspection: tweezers holding restoration over bench mat, magnifier lamp, checklist clipboard | 45° close on hands/restoration; lamp arm enters frame | Neutral task light (lamp balanced to daylight) | Approval stamp/signing action (belongs to PH-15); clinical-validation claims |
| PH-05 | 009 (+011 ambient) | Milling machine door closed, status light, queue job cards on adjacent bench, hand checking card | Three-quarter, brand marks secondary; include bench context | Neutral production light; status-light colour true | Hero shot of a competitor-branded machine captioned as Morvariz’s; open-door “hero” with invented contents |
| PH-06 | 009/011 (optional detail) | Sintering/furnace front + tray of discs waiting (only if the host lab actually runs this step) | Tight front detail | Neutral | Staging a process the host lab does not perform |
| PH-07 | 008, 012 | Stock shelf: zirconia discs/blocks in compartments, fictional DEMO lot labels, one empty slot; hand reaching for a disc | 45° shelf view + top-down compartment view | Bright neutral shelf light, labels legible | Real lot/serial numbers; tidy “warehouse” set-dressing that contradicts the empty-slot story |
| PH-08 | 006 | Dispatch bench: taped parcel with fictional demo label + tracking card; variant: hands exchanging parcel over counter | Top-down flat-lay; handover variant side-on, hands only | Neutral; parcel tape/label texture true | Courier-brand clothing/vehicles; fake tracking numbers presented as real; signature moment (PH-15) |
| PH-09 | 007, 010 | Finance desk flat-lay: invoice prop (fictional amounts, نمونه watermark), calculator, ledger, catalogue pages (010 variant) | Top-down | Neutral office daylight | Real bank/tax UI on any screen; legible real amounts presented as Morvariz figures |
| PH-10 | 003, 014 | Reception desk: phone lying by paper diary/job card, wall clock (evening for 003) | Over-shoulder desk view; clock visible in 003 variant | Warm-neutral reception light OK (non-colour-critical) | Fake call/chat screens on the phone (screen blank, back, or real portal demo only); faces |
| PH-11 | 011 | Returned job: tray placed back on production bench, “بازسازی” card + spent material offcuts, crossed card beneath | 45° + top-down pair | Neutral production light | Captioning as a real rework case; horror-mess styling |
| PH-12 | 012 | Month-end count: hand with clipboard/scanner counting discs at PH-07 shelf | Over-shoulder along shelf; clipboard legible | Same as PH-07 (one light) | Counting money/valuables clichés; real inventory sheets |
| PH-13 | 017 (pilot), 013 | Scattered files: phone (face-down/back), closed reception laptop, folder, card reader/USB around a job card; 013 variant: hands reading timeline on real demo app screen at bench | Top-down flat-lay (017); over-shoulder (013) | Neutral bench light | **Any personal chat/photo screens — none, ever**; invented file-manager UI; tidy-desk reversal of the story |
| PH-14 | 015 | Shift handoff: tray + job card exchanged hand-to-hand at the line, next-shift card clipped on top | 45° over-shoulder, both hands in frame | Neutral production light, end-of-shift feel via clock/background only | Faces/posing for camera; whiteboard with invented schedules read as real |
| PH-15 | 016 | Approval: hand signing fictional approval prop, stamp resting beside form; tight crop pen/hand/form | Close top-down/45°, signature scribble fictional, نمونه footer on prop visible | Neutral desk light | Real signatures, real approval records, signing a cheque/medical form look |
| PH-16 | 018 (optional) | Travelling tray triptych: same tray at intake, production, QC stations in the host lab | Same framing ×3 stations; tray as continuity anchor | Matched neutral light at all stations | Wide “facility hero”; signage implying the lab is Morvariz’s; empty-lab stock look |

**Shoot-day grouping (efficiency):** Day 1 bench — PH-01, PH-03, PH-04, PH-13, PH-11.
Day 2 production/stock — PH-05, PH-07, PH-12, PH-14 (+PH-02 scanner if the host lab has one on site).
Day 3 front-of-house — PH-08, PH-09, PH-10, PH-15 (+PH-16 triptych if permission covers all stations).
One colour-checker/grey-card frame per lighting change; PH-03 gets its own controlled
setup and is never shot under Day-1 practicals mixed with window light.

---

## 7. Rejected / do-not-publish list (from inventoried material)

- `raw/audit-studio-model-load-failure.png` — error screen. R.
- `batch-106/studio-model-loaded-en.png` as art — cropped-into-oblivion mesh close-up. R as art (B data point only).
- `landing/ops-overview.png`, `desktop-14-control-tower.png` full frames as covers — near-zero dashboards misread as proof of scale. R as heroes.
- `landing/analytics.png` satisfaction figures without the small-sample warning. R for claims.
- Any frame where a raw UUID (`fde9adb7-…`), long synthetic ID (`SHOTr-17933…`), or demo amount (`$80.00`) would be the readable subject without its demo context. Re-capture instead.
- Landing-hero white tooth render **on CR-004** (shade) or anywhere a physical restoration/shade is implied. B elsewhere only.
- Grey sample-arch STL (`bodyParts3D-teeth.stl`, `arch-upper.stl`) presented as a patient scan, an incomplete arch, or a clinical validation. B with “sample model” label only.
- `og-cover.png` marketing claim reused as episode evidence. B/graphic only.

## 8. Handoff checklist for the integrator / Asset Manager

1. Re-capture A-assets per §4.3 (priority: CR-005 quality card, CR-006 shipments,
   CR-001/003 case header) or formally accept cropped legacy captures with stamps.
2. Open every “by filename” candidate in §5 before manifesting it; record A/B/R,
   demo strings visible, and crop region. Unopened = excluded.
3. Book the §6 shoot (host-lab permission + prop pack with fictional DEMO labels);
   no episode cover uses stock/AI imagery in the interim — covers stay typographic.
4. Manifest fields per published image: path, class (A/B/photo), stamp text,
   demo/prop disclosure, locale (fa/en), capture/shot date, consent reference (photos).
5. QA pass (with Agents 16/18): confirm no B-image is captioned as a photo, no demo
   number is quoted as real, CR-004 frames are colour-true, and PH-13 contains no
   device screens other than real demo app views.
