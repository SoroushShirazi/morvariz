# Visual evidence (MP14)

`docs/product/mesh-intelligence/evidence/` — real app, Test stack, seeded orgs, light theme.
The real mesh is `bodyParts3D-teeth.stl` (repo fixture, BodyParts3D/DBCLS, CC-BY-SA-2.1-jp);
synthetic corrupt/unsupported fixtures are labelled as such. No patient data.

| File | Viewport / locale / scenario | Proves |
|---|---|---|
| `mi-overview-desktop-en.png` | 1280×800 EN, v1 analyzed, v2 exists | Status Completed + stale warning, real counts (119,184 vertices / 39,728 triangles / 28 components), unit uncertainty, history, file identity, real viewer |
| `mi-geometry-desktop-en.png` | 1280×800 EN | Full metrics, duplicate vertices 99,264 (real STL per-facet corners), boundary/non-manifold/degenerate/winding zeros, exact component triangle counts (largest 2,156 / smallest 918), bounds 65.61×57.01×57.37 coordinate units, surface area raw, explicit volume/self-intersection unsupported |
| `mi-findings-desktop-en.png` | 1280×800 EN | Real findings (components info, duplicate vertices warning), algorithm-preserving review note |
| `mi-metadata-desktop-en.png` | 1280×800 EN | Parser metadata (encoding/header/etc.) as key/value |
| `mi-versions-desktop-en.png` | 1280×800 EN | Version chain v1/v2, both analyzed, structural comparison table; explicitly not geometric deviation |
| `mi-derived-confirm-desktop-en.png` | 1280×800 EN, synthetic STL with 1 degenerate triangle | Non-destructive confirmation text: new STL, source/analyses unchanged, not auto-attached; primary (not destructive) action |
| `mi-derived-desktop-en.png` | 1280×800 EN, after derived creation | “Derived version created: v2” link, 1 degenerate triangle reported, source remains version 1 |
| `mi-unsupported-desktop-en.png` | 1280×800 EN, text asset | Unsupported status, named reason, no fabricated metrics/findings, viewer state honest |
| `mi-failed-desktop-en.png` | 1280×800 EN, corrupt STL | Failed status, localized failure summary + technical error code, no metrics |
| `mi-geometry-desktop-fa.png` | 1280×800 FA RTL | Localized metrics/check states, RTL alignment, technical values as bidi-safe numbers |
| `mi-overview-tablet-fa.png` | 1180×820 FA RTL | Tablet rail, single-column summary, no overflow |
| `mi-overview-mobile-fa.png` | 390×844 FA RTL | Mobile-first summary, real metrics, bottom navigation; header actions stack instead of clipping |
| `../restoration-design/evidence/design-mesh-integration-en.png` | 1280×800 EN, MP13 design canvas | Selected source asset shows “Mesh intelligence — Completed · 2 Findings” + link, without auto-replacing the design source |

Inspected for hierarchy, clipping, unit labels, unsupported/failed honesty, derived-operation
wording, RTL, and mobile containment. All values come from the persisted analysis; no gauge,
quality score, mm claim, or deviation value is displayed. Arabic/German screenshots were not
captured this round; all four locales are parity-checked and the FA RTL path was inspected.
Processing state is not captured because analysis and derived export are synchronous under the
documented limit.
