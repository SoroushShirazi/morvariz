# Morvariz — Final Production Report

**Date:** 2026-12-13  
**Product:** Morvariz `1.1.5+af05433c2c83e06be47fa870601a3c7402d0b227` (the version reported by the running Demo API)  
**Environment:** isolated Demo, `DentalLabOs_Demo`  
**Data:** synthetic only  
**Status:** **Completed with documented blockers; nothing published.**

---

## 1. Access

| Item | Value |
|---|---|
| Web application URL | `http://127.0.0.1:5390` |
| API | `http://127.0.0.1:5399` |
| Health | `GET http://127.0.0.1:5199/health/ready` returned `Healthy` for the installed app; the Demo API at `:5399` served the seeded org |
| Demo organization | `Demo Dental Lab` (`bc574c18-db70-4bda-c037-08df593bf5a8`) |
| Demo account | `demo.owner@demo.lab` (owner / Administrator) |
| Authentication | Real sign-in form; no bypass |
| Data set | Synthetic: 8 cases, 3 clinics, 6 catalog items, 1 shipment, 1 issued invoice, 2 inventory items, 1 QC release, 1 file |

Credentials live only in `%TEMP%/demo-credentials.json` (outside the repository) and are not included in any deliverable.

---

## 2. Pages successfully inspected

**Public**
- `/welcome` (Persian and English)
- `/login`

**Authenticated (Demo org)**
- `/org/{org}` — home
- `/org/{org}/cases`
- `/org/{org}/cases/703f3c83-b326-4546-a5be-08df593c2193` — C-2026-0004
- `/org/{org}/quality-center?tab=release`
- `/org/{org}/finance`
- `/org/{org}/control-tower`
- `/org/{org}/production`
- `/org/{org}/shipments`
- `/org/{org}/inventory`
- `/org/{org}/clinics`
- `/org/{org}/studio?caseId=…` — attempted; blocked by crash

**Responsive / wide**
- Home, cases, case detail, dental chart, quality release, finance, shipments at 390 × 844.
- Landing, home, chart, release, and control tower at 1920 × 1080.

---

## 3. Genuine screenshot count

| Type | Count |
|---|---:|
| Raw screenshots | **39** |
| Derived crops | 16 |
| Instagram posts (EN + FA) | 10 |
| Instagram stories (EN + FA) | 6 |
| Raw workflow videos | 3 |
| **Total tracked assets** | **74** |

Every asset has a SHA-256 hash in `ASSET-MANIFEST.json`. Every raw screenshot has a route and viewport in `SCREENSHOT-MANIFEST.md`.

---

## 4. Output directories

```
artifacts/instagram/
  raw/                         # 39 original screenshots + derived/ crops
  posts/                       # 5 English 1080x1350 posts
  posts/fa/                    # 5 Persian 1080x1350 posts
  stories/                     # 3 English 1080x1920 stories
  stories/fa/                  # 3 Persian 1080x1920 stories
  report/
    videos/                    # WF-01/02/03 raw .webm
    UX-AUDIT.md
    INSTAGRAM-CONTENT-STRATEGY.md
    SCREENSHOT-MANIFEST.md
    PRODUCT-INVENTORY.md
    FEATURE-EVIDENCE.md
    WORKFLOW-INVENTORY.md
    CAPTURE-PLAN.md
    MARKETING-CLAIM-VERIFICATION.md
    BRAND-SYSTEM.md
    CONTENT-CALENDAR.md
    CONTENT-BACKLOG.md
    VIDEO-NOTES.md
    FINAL-REPORT.md
    ASSET-MANIFEST.json / .csv
    capture-run.json
    video-run.json
    axe-run.json
  scripts/
    capture.cjs
    compose.cjs
    record-videos.cjs
    manifest.cjs
    axe-audit.cjs
    generated/                 # reusable generated HTML

Morvariz-Content-Studio/      # self-contained content workspace
  00-Brand-System/
  01-Product-Evidence/
  02-Raw-Captures/
  03-Processed-Assets/
  04-Content-Projects/
  05-Publishing/
  06-Reports/
```

Nothing was written into `frontend/src`, `src`, or the database schema. No existing asset was replaced.

---

## 5. Best five Instagram assets

1. **`raw/desktop-01-landing-hero.png`** — the brand hero; midnight stage, real 3D tooth, Persian headline. Also available as `posts/post-01-one-record.png`.
2. **`raw/desktop-10-case-dental-chart.png`** — the FDI chart; the most distinctive clinical surface. Available as `posts/post-02-tooth-truth.png`.
3. **`raw/desktop-11-quality-release.png`** — the 7/8 release with a visible warning; the strongest trust story. Available as `posts/post-03-release-decision.png`.
4. **`raw/desktop-14-control-tower.png`** — live-source operations in one calm frame. Available as `posts/post-04-whole-lab.png`.
5. **`raw/desktop-16-shipments.png`** — the delivery lifecycle with a real tracking reference. Available as `posts/post-05-until-delivered.png`.

---

## 6. Most important UX problems discovered

1. **Digital Studio is blocked** by `RangeError: Maximum call stack size exceeded` at `ModelViewport.tsx:248`; the route shows the raw error. No 3D/measurement content can be produced.
2. **Persian UI leaks English** in case-detail actions, quality traceability, quality-release keys/details, and control-tower metadata. This violates the project's own no-English-only-Persian-UI rule.
3. **Mobile dental chart clips half the mouth** at 390px with no clear pan affordance — a clinical readability risk.
4. **Mobile sign-in hides the form below the fold** because of the decorative tooth stage.
5. **The landing product gallery is stale**: it shows the old **“DentalLab OS”** English screenshot, not the current Morvariz UI.
6. **Home contradicts itself**: “0 / everything is up to date” while 2 cases await approval and 3 await inspection.
7. **Mobile chip/tab rows clip** in shipments, quality center, and finance without a visible overflow cue.
8. **Cases and clinics bury their lists** under always-open creation forms.
9. **Production board is visually sparse** (three empty columns), so it is not usable for demo content.
10. **Raw UUIDs and technical metadata** are exposed in user-facing quality/control-tower screens.

Full detail, screen-by-screen scores, and priority recommendations: `UX-AUDIT.md`.

---

## 7. Blockers and incomplete items

| Item | Status | Reason / next step |
|---|---|---|
| Digital Studio 3D capture | **Blocked** | Runtime crash; needs an application fix before any 3D asset can be produced. |
| Full quality-module coverage (NCR/CAPA/holds/templates) | **Partial** | Only release + inspection review were exercised. |
| Dentist/clinic portal | **Not verified** | No clinic account exercised. |
| Arabic / German runtime | **Not verified** | Dictionaries exist; no visual pass. |
| Real email/SMS delivery | **Blocked by provider** | Dev file inbox only. |
| Polished vertical reel | **Not produced** | Raw `.webm` recordings exist; human edit required. |
| Human approval | **Pending** | All assets are “Pending human approval”; none published. |
| Public demo URL | **Not provided** | Captions use “DM for a walkthrough,” never an invented URL. |
| 1920×1080 wide profile | **Captured for five key screens** | `wide-01…05`; not a full duplicate of the 1440 set. |

### Environment/seed caveats

- The isolated Demo DB had to be migrated with `DENTALLAB_DESIGN_CONNECTION` because `setup-demo-db.ps1` sets a different variable than the EF design factory reads.
- A stale `dev-inbox` junction had to be recreated for the API to start.
- The documented seed script has two ordering/encoding defects; a temporary patched copy outside the repo completed the seed. The original scripts were not modified.
- The seed completed `DEMO-1006` before a final inspection, so the scripted shipment step cannot satisfy the current quality-release rule. The shipment was completed on `DEMO-1005` through the real API instead.
- These are Demo-script defects, not product UI defects, but the documented one-command Demo setup is not reliably “ready” in this worktree.

---

## 8. Honest completion status

**Successfully completed**
- Real application launched and verified.
- 39 genuine screenshots at 1440×1000, 1920×1080, and 390×844.
- 3 raw workflow recordings.
- 16 composed Instagram assets (EN + FA).
- 74-asset manifest with hashes, routes, viewports, source/crop traceability.
- UX audit, content strategy, brand system, calendar, backlog, claim verification.
- Accessibility scan and console/network evidence.

**Partially completed**
- Product inventory: broad, but not every route was exercised.
- Video: raw recordings only; no edit.
- Four-locale audit: Persian and English visual; Arabic/German not runtime-verified.
- Content package: ready for review, not approved or published.

**Blocked**
- Digital Studio / 3D / measurement screenshot or video.
- Public demo URL and any “book a demo” link.

**Requires human approval**
- Every image, caption, and video.
- Any replacement of the stale landing-gallery assets.
- Any public claim about 3D, AI, CAD, certification, customer counts, or ROI (currently unsupported).

---

## 9. Final recommendation

Use the package as a **curated, honest product-story review set**, not as an automatic publishing queue. Lead with the brand hero, the dental chart, the quality release, the control tower, and the shipment lifecycle. Keep the Studio error and the sparse production board out of public content. Fix the Studio crash and the Persian/mobile localization issues before scaling the campaign or claiming a finished product.
