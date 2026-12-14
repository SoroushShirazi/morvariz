# Visual evidence (MP12)

`docs/product/dental-anatomy/evidence/` — real app, Test stack (`:5199` API + `:5190` web),
seeded orgs (`mp12ev-*`, `mp12fa-*`, `mp12ar-*`, `mp12de-*`, `mp12mob-*`), synthetic Zirconia
Crown + ASCII STL `upper.stl` (Upper-arch, `113 B · v1`), never patient data. Light theme unless noted.

| File | Route / setup | Proves |
|---|---|---|
| `chart-desktop-en.png` | `/org/:orgId/cases/:caseId` 1280×800 EN light | Embedded chart with summary `5 teeth with items`, toolbar, legend, anatomy note, treatment plan |
| `chart-selected-desktop-en.png` | same, tooth 11 selected | Detail panel: FDI 11 / Universal 8 / Palmer 1┘, maxilla Q1, recorded Zirconia Crown A2, case files, Add-item + Workbench actions |
| `chart-universal-desktop-en.png` | notation=Universal | Same tooth shows `8`, detail still shows FDI 11 (canonical preserved) |
| `chart-palmer-desktop-en.png` | notation=Palmer | Same tooth shows `1┘`, detail still shows FDI 11 |
| `chart-table-desktop-en.png` | view=Table | Accessible table with Tooth/Kind/Arch/Items/Status, same data, selection updates details |
| `chart-deciduous-desktop-en.png` | dentition=deciduous, tooth 51 | Deciduous chart (20 teeth), 51 with A1 crown, honest empty states for others |
| `chart-group-desktop-en.png` | tooth 14 selected | Prosthesis group shared by 14 (abutment) + 15 (pontic) rendered verbatim, no bridge inference |
| `chart-full-desktop-en.png` | `/org/:orgId/cases/:caseId/chart` 1280×800 EN | Full page: stats 32/20, `5 teeth with items`, `5 active · 0 cancelled`, toolbar, chart + details, `upper.stl` Upper-arch case file, legend |
| `chart-desktop-fa.png` | same case FA RTL 1280×800 | Persian labels, RTL UI, chart stays LTR (patient-right left), bidi-isolated codes |
| `chart-tablet-ar.png` | AR RTL 1180×820 tablet landscape | Arabic labels, RTL nav inline-start, chart LTR, no overflow |
| `chart-desktop-de.png` | DE LTR 1280×800 | German compounds (Zahnschema, Bleibende Zähne, Erfasste Positionen) unclipped |
| `chart-mobile-dark-en.png` | EN dark 390×844 mobile | Dark theme contrast, stacked chart + bottom-sheet details, touch targets scrollable, selected 11 with details |

Inspected: correct 52-position mapping, arch/quadrant order (UR 18→11 left, UL 21→28 right,
LR 48→41 left, LL 31→38 right on viewer), patient-right/left labels, count badges, focus rings,
no mirrored anatomy in RTL, no clipped labels, no fake clinical states. Known behavior: chart
scrolls horizontally when details panel open on narrower desktop widths (overflow-x-auto by design);
vertical fullPage screenshots make teeth appear small — viewport evidence shows legibility.
Not captured: multi-select/surfaces/3D mapping (not implemented); mixed dentition (no mixed view).
