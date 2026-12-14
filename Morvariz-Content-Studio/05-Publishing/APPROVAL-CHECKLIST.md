# Human Approval Checklist

**Nothing in this package may be published automatically.**  
Every asset must pass this checklist and receive a named human approval before scheduling.

## Per-asset gate

| # | Check | Pass condition |
|---|---|---|
| 1 | Feature is real | The feature status is **A** in `PRODUCT-INVENTORY.md` and the asset points to a verified capture. |
| 2 | Screenshot is authentic | The raw file exists in `raw/` and is listed in `ASSET-MANIFEST.json` with a SHA-256. |
| 3 | Data is safe | Only synthetic Demo data; no patient, customer, private name, email, password, key, or token. |
| 4 | Product name is correct | “Morvariz” — never “DentalLab OS” or another old name. |
| 5 | Typography is readable | At 1080px wide, headline and key UI labels are legible; no clipped or overlapping text. |
| 6 | Composition is balanced | The screenshot is not stretched, not over-cropped, and the frame has a clear hierarchy. |
| 7 | Brand system is respected | Palette, fonts, logo use, spacing, and screenshot treatment match `BRAND-SYSTEM.md`. |
| 8 | Copy is understandable | A person who has never seen Morvariz can explain the post after reading the caption. |
| 9 | Objective is clear | The asset serves awareness, trust, or a qualified demo request; not “look at a dashboard.” |
| 10 | CTA is appropriate | No invented URL, no fake availability, no “book now” without a real booking path. |

## Asset-level approval record

| Asset | Reviewer | Date | Result | Notes |
|---|---|---|---|---|
| `posts/post-01-one-record.png` |  |  | Pending |  |
| `posts/post-02-tooth-truth.png` |  |  | Pending |  |
| `posts/post-03-release-decision.png` |  |  | Pending |  |
| `posts/post-04-whole-lab.png` |  |  | Pending |  |
| `posts/post-05-until-delivered.png` |  |  | Pending |  |
| `posts/fa/post-01-one-record.png` |  |  | Pending |  |
| `posts/fa/post-02-tooth-truth.png` |  |  | Pending |  |
| `posts/fa/post-03-release-decision.png` |  |  | Pending |  |
| `posts/fa/post-04-whole-lab.png` |  |  | Pending |  |
| `posts/fa/post-05-until-delivered.png` |  |  | Pending |  |
| `stories/story-01-operating-system.png` |  |  | Pending |  |
| `stories/story-02-seven-checks.png` |  |  | Pending |  |
| `stories/story-03-tooth.png` |  |  | Pending |  |
| `stories/fa/story-01-operating-system.png` |  |  | Pending |  |
| `stories/fa/story-02-seven-checks.png` |  |  | Pending |  |
| `stories/fa/story-03-tooth.png` |  |  | Pending |  |
| `report/videos/WF-01.webm` |  |  | Pending | Raw; needs edit review |
| `report/videos/WF-02.webm` |  |  | Pending | Raw; needs edit review |
| `report/videos/WF-03.webm` |  |  | Pending | Raw; needs edit review |

## Mandatory caption disclosure

**EN:** Demo environment · synthetic case data. No patient or customer data.  
**FA:** محیط دمو · داده‌های پرونده ساختگی است. هیچ داده بیمار یا مشتری واقعی نمایش داده نمی‌شود.

## Do not approve if

- The asset shows the Studio error page as a product feature.
- The asset shows the stale “DentalLab OS” gallery.
- The asset hides a real warning to look “finished.”
- The copy claims AI, full CAD, certification, customer counts, ROI, or a working 3D studio.
- The asset contains a real patient or customer record.
- The asset was edited by hand after generation without a documented source.
