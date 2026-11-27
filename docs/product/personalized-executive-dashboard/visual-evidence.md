# Visual Evidence (MP04)

`docs/product/personalized-executive-dashboard/evidence/` (real app on isolated Test stack, seeded orgs, light theme):
- `dash-default-en.png` — 1440px EN default dashboard (readiness band + Customize entry).
- `dash-customize-en.png` — 1440px EN customize mode with Widget library (up/down/remove per widget).
- `dash-personalized-en.png` — 1440px EN after reorder + save (saved confirmation).
- `dash-tablet-en.png` — 834px EN reflow, no overflow.
- `dash-mobile-en.png` — 390px EN single column, 44px targets.
- `dash-fa-desktop.png` — 1440px FA RTL correct mirroring.
- `dash-fa-mobile.png` — 390px FA RTL single column, correct direction.
- `dash-de.png` — 1440px DE with refresh timestamp (`Stand …`), no clipped compounds.
- `dash-error-en.png` — partial failure: aborted tasks endpoint surfaces a per-widget `No connection` alert with Retry in Workload mix while independent KPI/attention/quality sections keep real values (widget isolation, no false zeros).
All inspected: hierarchy preserved, no clipped compounds, RTL correct, focus states native buttons, reduced-motion respected (motion `whileInView` only, no continuous animation).
