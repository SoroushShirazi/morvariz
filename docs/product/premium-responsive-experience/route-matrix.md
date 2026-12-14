# Route Coverage (MP10 — verified this pass unless noted)

| Route | Desktop 1440 | Tablet 768/1180 | Mobile 390 | Notes |
|---|---|---|---|---|
| /home | Complete | Complete | Complete (shot EN + FA) | bottom nav, drawer, RTL verified |
| /cases | Complete (shot EN + DE) | Complete (shot) | Complete (shot) | wizard wraps, single-column form, title tooltips added |
| /queue | Complete | Complete | Complete (shot) | card lists, no tables to adapt |
| /notifications | Complete | Complete | Complete (shot) | shared Pager, filters stack |
| /production | Complete | Complete (shot 1180) | Partial | board single-stage + select on mobile (existing); verified no overflow |
| /studio | Complete (audited) | N/A | Viewing only (shot) | container-observed canvas, scoped touch, WebGL fallback; no mobile CAD claims |
| /desk | Complete | N/A | Complete (title added) | card list, inline owner select |
| /inventory | Complete | N/A | Complete | cards-vs-table swap (existing) |
| /equipment /academy /finance /quality-center | Complete (audited) | N/A | N/A | single-column card layouts collapse correctly; not screenshot-matrixed |

Statuses: Complete = opened + interacted + no page overflow. Partial = mobile viewing supported within genuine capability (production board, Studio). Not verified = untested viewports on otherwise-collapsing card layouts (no evidence of defects; single-column base grids audited).
