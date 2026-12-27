# MORVARIZ Creative V4 — 00 Visual Audit (V2) + Photo Inventory

Agent 09/16 (Photographer + Visual QA) · 2026-12-27 · Repo root: `DentalLab Git`
Scope: V2 sample episodes 1, 4, 6, 8, 17 (`deliverables/MORVARIZ-CASE-ROOM/`, slides 01 cover / 03 evidence / 04 compare / 08 Morvariz-solution inspected visually) + inventory of `Morvariz-Content-Studio/02-Raw-Captures/**`, `docs/evidence/**`, `frontend/public/**`, `deploy/windows/stage/frontend/landing/*.png`, `docs/creative-redesign/3d-specimens/*.jpg`. Dimensions read with Node PNG/JPEG header parsing (no downloads, no other files edited).

**Headline verdict:** V2 has essentially **no photography**. Of 20 sampled slides, only CR-004/01 uses a photographic-style image (a procedural 3D render), the rest are tiny app screenshots, line icons, or pure text tables floating in large empty voids. The repo likewise contains **zero real lab/clinic photographs** — every usable asset is an app screenshot (1280×800 / 1440×1000 / 1440×900), a UI crop, or one of 6 procedural specimen renders (1080×1350). V4 cannot be photo-led until an external shoot (or labelled 3D) supplies hands/bench/machine/shade/scan imagery; screenshots can only play the "evidence on the record" role, cropped tight and anonymised.

---

## (a) V2 defect list — concrete, slide-referenced

All sampled episodes share one rigid template stack: top header (`CASE ROOM × MORVARIZ` + episode chip), exhibit-card with tape + sticker labels (slides 03), two-card or table compare (04), repeated timeline table (08), footer rule with page `۱۰ / ۱` etc. Defects below are ordered cover → evidence → compare → solution → system-wide.

### Covers (01.jpg)

| # | Episode / slide | Defect |
|---|---|---|
| C1 | CR-001/01, CR-006/01, CR-017/01 | **Void:** bottom ~45–55% of the 1080×1350 canvas is empty grey. Content ends mid-slide; footer floats alone. Reads as unfinished export. |
| C2 | CR-001/01, CR-006/01, CR-017/01 | **Weak image:** the only visual is a small hand-drawn line icon (stacked docs "V2" / parcel box+barcode / phone+doc) at ~15% width. No bench, hands, phone-in-hand, or product. At feed size it is invisible. |
| C3 | CR-001/01, CR-006/01 | **Overlap / ghost type:** caption under the icon (`سند مصور · دادهٔ نمایشی`) is double-struck/ghosted and collides with the footer rule (CR-006 barcode icon touches the rule). Icon + caption sit in the void, unanchored. |
| C4 | CR-004/01 | **Clipping:** the crown specimen render is cropped by the slide edge — left specimen label (`…IZ · SPECIMEN 07-B`), footer credits (`…not to scale`, `CONCEPTUA…`) and the `ILLUSTRATIVE` tag are cut off mid-word. The orange dek block overlaps the render's right edge. |
| C5 | CR-004/01 | **Weak/fake image:** render is clearly procedural Three.js (see §b): plastic-white molar with cartoon 4-cusp bumps, unexplained white tab at left, floating on a black disc. Labelled "SPECIMEN 07-B / CONCEPTUAL" in-image, which then gets clipped (C4) — so the disclaimer is both present and unreadable. |
| C6 | CR-008/01 | **Unreadable evidence-as-cover:** a full app screenshot is blown up and cropped on both sides (left nav and right column cut, small Persian UI text illegible). `CR-008 / 10 EXHIBITS` tab overlaps the screenshot top edge. Title promises "empty shelf" but no shelf/material photo is shown. |
| C7 | CR-006/01, CR-017/01 | **Inconsistent cover system:** CR-006/017 use a full-width dark navy banner; CR-001 uses a red block + rotated card; CR-004 uses side-by-side render+type; CR-008 uses screenshot+type. Four different cover grammars in five episodes — no recognisable series look at grid view. |
| C8 | All covers | **Repetition:** identical rotated "case card" (bottom-left, CR-00x / ژانر / سندها…) and identical progress-dot row (پذیرش…مالی) on every cover. After 2–3 posts the card is wallpaper; it carries no episode-specific image. |

### Evidence (03.jpg — "سند ۱ / EX-01")

| # | Episode / slide | Defect |
|---|---|---|
| E1 | CR-001/03, CR-006/03, CR-008/03 | **Micro-screenshot:** the product evidence is a thin horizontal strip (~18% of slide height) of a full desktop window. Browser chrome, nav, English labels (`C-2026-0001`, `SHP-2026-0001`, `Demo Kids Dentistry`, `DEMO-ZIR-BLK`) are illegible at phone size and leak demo/QA identifiers that undermine the "real lab" claim. |
| E2 | CR-004/03 | **Void inside the exhibit:** top ~40% of the exhibit card is blank cream. The actual content (A1–B2 shade swatches) is a small strip at the bottom. The slide about a *missing photo* shows no photo and wastes its own canvas the same way. |
| E3 | CR-017/03 | **No image at all:** four empty beige rows (`اسکن: پیام شخصی`…) with large blank left areas. The "files" episode never shows a file, scan, phone, or attachment UI. Pure placeholder rows. |
| E4 | CR-001/03, CR-006/03, CR-008/03 | **Sticker overlap:** black callout stickers sit on/outside the card border and over the tape (top-right on CR-001/006, bottom-left on CR-006/008, overhanging the card edge). On CR-006/03 the bottom-left sticker extends past the card onto the background. |
| E5 | CR-008/03 | **Duplicate/fake barcode block:** a drawn barcode (`LOT / DEMO-08`) fills mid-slide but depicts no real label/shelf; combined with the micro-screenshot (E1) the slide has two weak images instead of one strong one. |
| E6 | All 03 | **Same card, no scene:** no clinic/bench/hands context photo for the "before" state. The story slides (02) are also typographic in V2 sampling, so evidence never grounds in a real workplace. |

### Compare (04.jpg — "سند ۲")

| # | Episode / slide | Defect |
|---|---|---|
| K1 | CR-001/04, CR-017/04 | **Table-only compare + void:** 3–4 text rows across the top third, bottom ~45% empty, red banner pinned to the bottom. No visual pair (no v1 vs v2 document, no phone vs attachment) — the comparison the episode is *about* is never shown. |
| K2 | CR-004/04, CR-006/04, CR-008/04 | **Watermark collisions:** oversized ghost words (`A2 + عکس`, `روی پرونده`, `شفاهی`, `چشمی`) sit behind/under the row text and are clipped by card edges (CR-006 left card: `روی پرونده` ghost is cut by the card border; CR-008 right card ghost `چشمی` is half-hidden behind the pink block). |
| K3 | CR-004/04, CR-006/04, CR-008/04 | **Pink-block text clipping:** the salmon "bad state" block's left-aligned Persian values are tight/clipped against the block edge (CR-004: `در گوشی شخصی / نامعلوم / شفاهی` crowded; CR-006: `معلوم نیست / ندارد` at the edge). |
| K4 | All 04 | **Repetition:** identical two-card ≠ layout, identical dashed divider + red ≠ badge, identical bottom banner position across CR-004/006/008 (and table variant on CR-001/017). By episode 8 the format is fully predictable; no image-led compare (e.g. shade photo vs shade photo) is attempted even for CR-004 where a photo pair is the whole point. |
| K5 | CR-001/04 | **Data thinness:** only 3 rows, cells mostly single words (`A1/A2`, `گرد/تیزتر`, `نسخهٔ ۱/برگهٔ دستی`). Slide feels like a wireframe that was never filled with the episode's rich scene content. |

### Morvariz solution (08.jpg)

| # | Episode / slide | Defect |
|---|---|---|
| S1 | CR-001/08, CR-004/08, CR-006/08, CR-008/08, CR-017/08 | **Identical template, no product:** every sampled 08 is big Persian headline + 4-row timeline table (time ● actor ● label). **No app screenshot, no device, no bench, no before/after visual** — the "solution" slide never shows the product it claims. Five episodes, pixel-same layout (only accent colour/time/rows change). |
| S2 | All 08 | **Voids top and bottom:** ~25% empty above the headline and ~25% below the table. The repeated `ONE CASE RECORD · CR-00x / MORVARIZ` eyebrow (with duplicated MORVARIZ logo mark) adds a second header system on top of the standard header. |
| S3 | All 08 | **Timeline illegibility risk:** actor names, times (Persian numerals) and row text are small; at feed size the table is texture, not information. No zoom crop, no highlighted row, no annotation arrow. |

### System-wide

| # | Defect |
|---|---|
| G1 | **Overall void ratio:** across sampled slides, roughly 35–55% of canvas area is empty background (covers and compares worst). V4 must budget ≥60% visual area on cover/evidence/compare or explicitly design the void as negative space with a focal image. |
| G2 | **No photographic texture anywhere:** zero hands, faces, bench, scanner, furnace, shade guide, parcels, shelves, or phones in use. The series currently reads as a typographic dossier, not a lab story. Grid view = all cream/grey rectangles. |
| G3 | **Accent-colour drift without image support:** orange (CR-001/004), navy (CR-006/017 banner), teal-green (CR-008), mustard (CR-017 dek) — colour-coding exists but, with no images, episodes differentiate only by hue. |
| G4 | **Disclaimer handling:** `دادهٔ نمایشی` footer is consistent, but in-image specimen disclaimers get clipped (C4) and screenshot demo IDs leak (E1) — worst of both: legal text unreadable, fake data readable. V4: crop screenshots to anonymised regions; put specimen labels fully inside frame or rely on caption/alt-text. |
| G5 | **Small-type risk:** evidence strips, timeline rows, and cover-card rows are all <28px-equivalent at 1080 wide; sampled at 50% they already fail. V4 minimum: evidence crop must fill ≥45% width or be cropped to the relevant panel (see §b derived crops), never a full-window shrink. |

**What works (keep):** strong Persian display headlines (covers CR-004/006/017 type is genuinely feed-stopping), consistent header/footer/page-number system, clear ≠ compare *concept* (needs images inside the cards), and slide-08 timeline *content* (needs a real product crop beside it).

---

## (b) Photo / image inventory

**Method note:** scoped walk excluding `node_modules/.git/bin/dist`. Dimensions = pixel size from file headers. "Type": **Photo** = real camera photograph; **Screenshot** = app/browser capture; **Render** = procedural 3D still; **Icon/graphic** = logo/icon/SVG. **Fake/stock risk:** screenshots = LOW stock risk but demo-data leak risk (QA IDs, clinic names, English UI) — must crop/anonymise; renders = MEDIUM (obviously conceptual, must stay labelled illustrative, never pass as patient/lab photo); icons = LOW but not usable as photography.

### Headline finding

> **Real photographs in scope: 0.** No file in the scoped dirs is a camera photo of a lab, clinic, scanner, technician, shade guide, material shelf, parcel, or office. The closest photographic-style assets are the 6 specimen renders. Everything else is UI screenshots (241 in `docs/evidence` alone, mostly 1280×800 QA captures), landing screenshots, or icons. Any V4 cover that needs a human/bench/machine moment is **"needs external"** (licensed stock — with licence check — or a real shoot) or **"needs 3D"** (extend the specimen system, labelled).

### B1. 3D specimen renders — `docs/creative-redesign/3d-specimens/` (6 files, all 1080×1350)

| Path | Dims | Type | Usable for | Fake/stock risk |
|---|---|---|---|---|
| `illustrative-crown-still-life-paper.jpg` | 1080×1350 | Render (crown on disc, paper bg) | Shade (CR-004 cover alt), Release/Quality still-life, Finale | MEDIUM — procedural, cartoon cusps, white tab artifact; keep "ILLUSTRATIVE/CONCEPTUAL" fully in frame; do not crop labels off (V2 CR-004/01 clipped them) |
| `illustrative-crown-still-life-dark.jpg` | 1080×1350 | Render (dark bg variant) | Shade, NewTech (CAD/CAM), Finale dark cover | MEDIUM — same as above |
| `illustrative-crown-still-life-transparent.png` | 1080×1350 | Render (transparent) | Compositing into V4 layouts (shade/release) | MEDIUM — label required in layout |
| `illustrative-arch-hero-paper.jpg` | 1080×1350 | Render (full arch on disc) | Impression/Scan (CR-002), Case chart, Finale | MEDIUM — stylised arch, pink gum base reads illustrative; good as labelled concept, not as scan evidence |
| `illustrative-arch-front-dark.jpg` | 1080×1350 | Render (front view, dark) | Impression, Status, Finale | MEDIUM — same |
| `illustrative-arch-hero-transparent.png` | 1080×1350 | Render (transparent) | Compositing (scan/finale/chart) | MEDIUM — label required |

All six carry in-image text (`MORVARIZ · SPECIMEN 07-A/B`, `ILLUSTRATIVE`, `Procedural Three.js study — not to scale`, `CONCEPTUAL`). Budget crop-safe margins if reusing.

### B2. Landing screenshots — `frontend/public/` (current) vs `deploy/windows/stage/frontend/landing/` (older duplicates)

Current set (`frontend/public/landing/`, 9 files, **1440×900** each, screenshot): `analytics.png`, `case-detail.png`, `cases.png`, `dentist-portal.png`, `digital-studio.png` (CAD/CAM production screen — verified visually: FA RTL UI with QA case IDs visible, e.g. `QA-api-20261125195521-task1`, `C-2026-0047` — **crop/anonymise before any public use**), `mesh-intelligence.png`, `ops-overview.png`, `precision-measurement.png`, `production-board.png`.
Duplicates in `deploy/windows/stage/frontend/landing/` (same 9 names, **1280×720**, slightly older/smaller files, e.g. `cases.png` 86 KB vs 121 KB current) — prefer `frontend/public` versions; deploy copies only as fallback.
Also in `frontend/public/`: `og-cover.png` (**1200×630**, screenshot/graphic — Finale/og use), `auth/stage-art.svg`, `auth/tooth-molar.svg`, `auth/tooth-ribbon.svg` (graphics, not photos), `icons/apple-touch-icon.png` 180×180, `icon-192.png` 192×192, `icon-512.png` 512×512, `maskable-192/512.png` (icons — not episode imagery).

Topic mapping: `case-detail/cases` → office/case (CR-001, CR-014); `digital-studio/mesh-intelligence/precision-measurement` → scan/lab/CAD (CR-002, CR-013); `production-board/ops-overview/analytics` → lab/office (CR-003, CR-015, CR-018); `dentist-portal` → delivery/status (CR-014).

### B3. Raw captures — `Morvariz-Content-Studio/02-Raw-Captures/` (all screenshots unless noted)

Desktop (**1440×1000**, `raw/`): `desktop-01-landing-hero.png`, `desktop-02-landing-studio-stage.png` (scan/studio), `desktop-03-login.png`, `desktop-04-home-top.png`, `desktop-05-home-operations.png`, `desktop-06-home-full.png` (**1440×4858** full-page — office/overview, crop before use), `desktop-07-cases-top.png`, `desktop-08-cases-table.png`, `desktop-09-case-detail-top.png`, `desktop-10-case-dental-chart.png` (office/chart), `desktop-11-quality-release.png` (lab/quality), `desktop-12-finance-top.png`, `desktop-13-finance-invoices.png` (office/finance), `desktop-14-control-tower.png` (lab/ops), `desktop-15-production-board.png` (lab), `desktop-16-shipments.png` (delivery), `desktop-17-inventory-top.png`, `desktop-18-inventory-balances.png` (inventory — note: identical file size 123,960 B, likely duplicate capture), `desktop-19-clinics-top.png`, `desktop-20-clinics-list.png` (office/clinics — identical size, likely duplicate), `desktop-21-landing-english.png`, `desktop-22-home-english.png`, `audit-studio-model-load-failure.png` (**1440×1000 — failure state; DO NOT USE publicly**).
Wide (**1920×1080**, `raw/`): `wide-01-landing-hero.png`, `wide-02-home.png`, `wide-03-case-dental-chart.png`, `wide-04-quality-release.png`, `wide-05-control-tower.png`.
Mobile (**780×1688**, `raw/`): `mobile-01-landing-hero.png`, `mobile-02-landing-studio.png`, `mobile-03-login.png`, `mobile-04-home.png`, `mobile-05-home-stats.png`, `mobile-06-cases.png`, `mobile-08-case-detail.png`, `mobile-09-case-dental-chart.png`, `mobile-10-quality-release.png`, `mobile-11-finance.png`, `mobile-12-shipments.png` (no `mobile-07` in repo).
Derived crops (`raw/derived/`, screenshots — **most V4-ready evidence assets**, already tight-cropped): `crop-case-header.png` 1085×410, `crop-chart.png` 770×505, `crop-chart-tight.png` 770×480, `crop-control-tower.png` 1085×350 / `-tight` 1085×300 / `-tall` 1085×635, `crop-finance.png` 1085×340, `crop-landing-hero.png` 1440×745, `crop-mobile-home.png` 780×1050, `crop-mobile-landing-hero.png` 780×770, `crop-mobile-quality.png` 780×780, `crop-mobile-quality-summary.png` 780×340, `crop-quality-release.png` 1085×390, `crop-quality-release-2.png` 1085×360, `crop-shipments.png` 1085×215 / `crop-shipments-tall.png` 1085×530.
Videos (`videos/`): `WF-01.webm` (2.3 MB), `WF-02.webm` (1.6 MB), `WF-03.webm` (3.4 MB) — screen recordings; usable only as motion/poster-frame source after review, not as still photography.

### B4. Evidence screenshots — `docs/evidence/**` (241 PNGs)

Size profile (header-parsed, all 241): **1280×800 ×193**, 1280×900 ×18, 390×844 ×16 (mobile), 834×1112 ×6 (tablet), 1280×720 ×1, plus a few full-page/tall captures (1440×3592, 390×4924) and small crops (509×148, 513×422, 934×197/198). All are **screenshots** (app UI QA captures, mostly English LTR + some FA RTL variants) — zero photographs. Demo-data leak risk applies throughout (clinic names, case IDs); crop to panels and blur IDs for public use.

Grouped by topic folder (`screenshots/` subfolders listed individually; flat folders summarised with verified representative files — remaining files in each folder follow the same naming/series pattern):

- **scan / intake / prescription:** `intake/` (18: `intake-case-en.png`, `intake-queue-en.png`, `intake-detail-en.png`, `intake-accepted-en.png`, `intake-candidates-en.png`, `intake-conflict-en.png`, `intake-resolved-en.png`, `intake-clinic-entry/step1/files/lines/review/response/submitted-en.png`, `intake-mobile-en.png`, `intake-rtl-fa.png`, `intake-clinic-rtl-fa.png`); `digital-prescription/screenshots/` (7: `prescription-unit/review/revision/submitted/validation/history-en.png`, `prescription-mobile-fa.png`); `cadcam/` (`desktop-rtl.png` 399 KB, `mobile-rtl.png` 320 KB — scan/CAD lab); `case-presentation/` (18, incl. `cp-models-desktop-en.png`, `cp-media-desktop-en.png`, `cp-media-preview-desktop-en.png`, `cp-chart-tooth-desktop-en.png`, `cp-design-desktop-en.png`, `cp-documents-desktop-en.png`, `cp-quality-desktop-en.png`, `cp-timeline-desktop-en.png`, `cp-overview/restorations/production-desktop-en.png`, `cp-clinic-overview/discussion-desktop-en.png`, `cp-entry-case-detail/portal-en.png`, `cp-rtl-desktop-fa.png`, `cp-mobile-overview-en.png`, `cp-mobile-rtl-fa.png`).
- **shade:** *No shade-guide/shade-tab photograph exists.* Nearest: case-presentation chart/model screens above + specimen renders (B1). Shade episode needs external photo (see §c).
- **lab / production / quality:** `production-control-tower/` (6: `ct-overview/trend/drilldown/stale-en.png`, `ct-mobile-en.png`, `ct-rtl-fa.png`); `production-scheduling/` (5: `sched-workbench/published/scenario-en.png`, `sched-mobile-en.png`, `sched-rtl-fa.png`); `unified-production-execution/screenshots/` (9: `execution-overview/all-work/blockers/material-ready/material-shortage/workspace-blocked/workspace-execution-unknown-en.png`, `execution-tablet-en.png`, `execution-fa.png`); `quality-intelligence/` (15: `qi-overview/inspections/ncrs/rework/patterns/trends/insight/dataquality-en.png`, `qi-workcells/materials/equipment-en.png` (small crops 19–24 KB), `qi-insight-review-en.png`, `qi-mobile-en.png`, `qi-nav-en.png`, `qi-rtl-fa.png`); `quality-management-product-conformity/screenshots/` (8: `quality-center/inspection-workspace/inspection-review-en/fa.png`, `quality-release-approved/blocked/tablet-en.png`, `quality-capa-effectiveness-en.png`); `forecasting/` (21: `fc-overview/control-tower/demand/volume/history-en.png`, `fc-delay/individual/readiness/scenario-*/workcells-en.png`, `fc-model/filter…` series, `fc-mobile-en.png`, `fc-rtl-fa.png`, plus `fc-insufficient/model-unavailable/unavailable-en.png` — failure/empty states, avoid for covers).
- **equipment:** `equipment-intelligence-center/` (24: `equipment-overview/registry/detail/usage/maintenance/calibration-en.png`, `equipment-incident(s-queue)/maintenance-queue-en.png`, `equipment-eligibility/capabilities/workcells-en.png`, `equipment-registration-en.png`, `equipment-tablet(-technician)-en.png`, `equipment-registry-filter-en.png`, `equipment-detail/registry-fa.png`, `equipment-calibration-failure/restricted/overview-empty-en.png` — last three are negative states, evidence-only).
- **inventory:** `smart-inventory-material-traceability/screenshots/` (24: `inventory-overview(-populated)/catalog(-create)/lot-detail/lot-awaiting-inspection-en.png`, `inventory-receiving/receipt-posted/lot…`, `inventory-issue-reservation/issued/consumption-en.png`, `inventory-count-create/completed/variance-en.png`, `inventory-quality-release/quarantine-en.png`, `inventory-backward-trace/forward-trace/recall-impact-en.png`, `inventory-disposal/return-waste/unit-conversion-en.png`, `inventory-tablet-issue/receiving-en.png`, `inventory-catalog/lot-detail-fa.png`).
- **delivery / status / office:** `interactive-case-tracking/screenshots/` (7: `tracking-in-production/dispatched/delay/delay-unavailable-en.png`, `tracking-comments-files-live-en.png`, `tracking-cross-clinic-denied-en.png` (negative), `tracking-mobile-fa.png`); `customer-clinic-experience/screenshots/` (5: `customer-accounts/account-detail/account-history-en.png`, `customer-portal-closed/readonly-en.png` — last two negative states); `documents/` (19: `doc-entry/detail/fields/classification/comparison-en.png`, `doc-copilot-en.png`, `doc-detail-mobile-en.png`, + series); `knowledge-assistant/` (11: `ka-overview/search/answer/citation/evidence/compare-en.png`, `ka-feedback/insufficient-en.png`, `ka-mobile-en.png`, `ka-nav-en.png`, `ka-rtl-fa.png`); `copilot/` (16: `cop-entry-global/first-use/case-summary/case-context-en.png`, `cop-assets/capabilities/materials/navigation/quality-en.png`, `cop-production-blocked/permission-denied-en.png` (negative), `cop-source-open/feedback-en.png`, `cop-mobile(-rtl-fa)/rtl-fa.png`); `workflow/` (14: `wf-overview/instances-open/case/coverage/dependencies/workcells/workload-en.png`, `wf-rework/recommendation/review/insight/copilot-en.png`, `wf-mobile-en.png`, `wf-rtl-fa.png`); `automation-builder/` (9: `auto-overview/templates/template-use/designer/simulation/execution/ai-draft-en.png`, `auto-mobile-en.png`, `auto-rtl-fa.png`); root `landing-release-2026-11-12.png` (office/landing).

### B5. Topic-grouped summary (what exists vs what is missing)

| Topic group | Best in-repo asset(s) | Photo? | Gap |
|---|---|---|---|
| scan | `desktop-02-landing-studio-stage.png`, `frontend/public/landing/mesh-intelligence.png` + `digital-studio.png`, `cadcam/desktop-rtl.png`, arch renders | No — screenshots/renders only | **No intraoral scanner / scan-on-screen photo. Needs external or 3D.** |
| shade | Specimen crown renders (B1) only | No | **No shade guide/tab/tooth photo. Needs external shoot.** |
| lab | `desktop-14/15`, `production-board.png`, `ct-overview-en.png`, execution screenshots | No | No bench/technician/furnace/milling photo. Needs external for human moments. |
| equipment | `equipment-*-en.png` series (24) | No | No machine/calibration photo. Screenshots suffice for evidence; cover needs external if human/machine-led. |
| inventory | `inventory-*-en.png` series (24) + `desktop-17/18` | No | No shelf/warehouse/label photo. Needs external for cover. |
| delivery | `desktop-16-shipments.png`, `crop-shipments*.png`, `tracking-dispatched-en.png` | No | No parcel/courier/handover photo. Needs external for cover. |
| office | `desktop-04…13`, `frontend/public/landing/cases/case-detail/analytics/ops-overview.png`, finance/doc series | No (all UI) | Office *work* is well covered by screenshots; no desk/phone-in-hand photo. |

**Stock/fake-risk summary:** nothing in scope is third-party stock (so no licence risk), but screenshots carry **demo-data risk** (QA/case/clinic identifiers — verified on `digital-studio.png` and V2 CR-001/006/008 evidence strips) and renders carry **"looks real but isn't" risk** if labels are cropped. V4 rule: screenshots only as tight anonymised crops with `نمای محصول — دادهٔ نمایشی` caption; renders only with full in-frame `ILLUSTRATIVE` label; any human/bench/shade/scan moment must be a licensed external photo or a new labelled 3D still — never a screenshot passed off as a photograph.

---

## (c) Recommended photo assignments per episode (18)

Primary = cover hero image source. "Screenshot (crop)" = use the named in-repo screenshot as a tight crop (not full-window). Paths are repo-relative.

| Ep | Topic | Primary image source | Fallback / evidence slide |
|---|---|---|---|
| CR-001 VERSION | versions & handoffs | `Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-09-case-detail-top.png` (screenshot crop via `raw/derived/crop-case-header.png`) | Cover alternative: **needs external** (hands exchanging labelled prescription) if a photo-led cover is wanted |
| CR-002 IMPRESSION | intake & scans | **needs external/3D** — intraoral scan photo or the arch render `docs/creative-redesign/3d-specimens/illustrative-arch-hero-paper.jpg` (labelled) | Evidence: `docs/evidence/cadcam/desktop-rtl.png` / `frontend/public/landing/mesh-intelligence.png` |
| CR-003 URGENT | urgent orders | `Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-15-production-board.png` (screenshot crop) | `docs/evidence/production-control-tower/ct-overview-en.png` |
| CR-004 SHADE | shade & visual reference | **needs external** — real shade-guide/tab + crown photo shoot (highest priority gap; render alone repeats V2's flaw) | Labelled fallback: `docs/creative-redesign/3d-specimens/illustrative-crown-still-life-paper.jpg` (keep labels in frame) |
| CR-005 RELEASE | quality & release | `Morvariz-Content-Studio/02-Raw-Captures/raw/derived/crop-quality-release.png` (tight crop, V4-ready) | `docs/evidence/quality-management-product-conformity/screenshots/quality-release-approved-en.png` |
| CR-006 DELIVERY | dispatch & delivery | **needs external** — parcel/label handover photo for cover | Evidence: `Morvariz-Content-Studio/02-Raw-Captures/raw/derived/crop-shipments-tall.png` + `docs/evidence/interactive-case-tracking/screenshots/tracking-dispatched-en.png` |
| CR-007 INVOICE | finance & invoices | `Morvariz-Content-Studio/02-Raw-Captures/raw/derived/crop-finance.png` (screenshot crop) | `docs/evidence/customer-clinic-experience/screenshots/customer-account-detail-en.png` |
| CR-008 STOCK | inventory & traceability | **needs external** — shelf/zirconia-block/label photo for cover | Evidence: `docs/evidence/smart-inventory-material-traceability/screenshots/inventory-lot-detail-en.png` |
| CR-009 EQUIPMENT | equipment & calibration | `docs/evidence/equipment-intelligence-center/equipment-overview-en.png` (screenshot crop) | Cover alternative: **needs external** (machine/calibration photo) if photo-led |
| CR-010 PRICE | pricing & contracts | `Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-13-finance-invoices.png` (screenshot crop) | `frontend/public/landing/analytics.png` |
| CR-011 REWORK | job costing / rework | `docs/evidence/quality-intelligence/qi-rework-en.png` (screenshot crop) | `docs/evidence/workflow/wf-rework-en.png` |
| CR-012 COUNT | stock count & reconciliation | `docs/evidence/smart-inventory-material-traceability/screenshots/inventory-count-variance-en.png` (screenshot crop) | `inventory-count-completed-en.png` (same folder) |
| CR-013 NEWTECH | case knowledge / CAD-CAM | `frontend/public/landing/digital-studio.png` (**crop + anonymise QA IDs**) or `mesh-intelligence.png` | `docs/evidence/cadcam/desktop-rtl.png`; 3D alt: `illustrative-crown-still-life-dark.jpg` (labelled) |
| CR-014 STATUS | status & clinic collaboration | `frontend/public/landing/dentist-portal.png` (screenshot crop) | `docs/evidence/interactive-case-tracking/screenshots/tracking-in-production-en.png` |
| CR-015 SHIFT | shift handoff | `Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-14-control-tower.png` (screenshot crop) | `docs/evidence/production-control-tower/ct-overview-en.png` |
| CR-016 SIGNATURE | approvals & audit trail | `docs/evidence/quality-management-product-conformity/screenshots/quality-release-approved-en.png` (screenshot crop) | Cover alt: **needs external** (signing/approval moment) if photo-led |
| CR-017 FILES | case files & attachments | `docs/evidence/documents/doc-detail-en.png` (screenshot crop) | Cover alt: **needs external** (phone/gallery vs case-file photo pair — fixes V2 CR-017/03 void) |
| CR-018 FINALE | one case record | `frontend/public/og-cover.png` (1200×630) or `Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-01-landing-hero.png` crop | 3D alt: `illustrative-arch-front-dark.jpg` (labelled) |

**Shoot/commission priority (external gaps):** (1) shade guide + crown in hand (CR-004), (2) intraoral scan / scanner-on-bench (CR-002), (3) shelf + zirconia blocks + lot labels (CR-008/012), (4) parcel handover with tracking label (CR-006), (5) technician at bench / equipment calibration close-up (CR-009/013), (6) phone-in-hand gallery/filing moment (CR-017). Until then, pair every screenshot evidence crop with the strong Persian headline system that already works in V2, fill the bottom void with the image (≥45% of canvas), and keep all demo IDs out of frame.
