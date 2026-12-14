# Synthetic Demo Data Catalog (Batch108)

All identifiers synthetic (`DEMO-` prefix, demo.lab emails, clearly fake names/phones). No Dev/Prod record was copied. Provenance: created through the public API by `scripts/demo/seed-demo-data.ps1` (idempotent, stable keys).

## Organization dataset
- Org `Demo Dental Lab`, branch `Demo Main Branch`, 2 members (owner + technician), Technician role (9 catalog permissions), 3 clinics (Smile/North/Kids + demo dentists names as contacts).

## Dental cases (8, lifecycle-spread)
| Ref | State | Content |
|---|---|---|
| DEMO-1001 | Draft | Zirconia crown 11/A2 (intake demo) |
| DEMO-1002 | Submitted | E-max veneer 21/B1 |
| DEMO-1003 | Accepted | Zirconia 36/A3 + milling task (tech-assigned) + comment + clinic message note |
| DEMO-1004 | Accepted | PFM bridge 14/A2 + **real STL asset** (upper-arch role) + open revision request |
| DEMO-1005 | Accepted | Zirconia 46/C2 + passed QC inspection |
| DEMO-1006 | Completed | Night guard 11/A1 + issued invoice + handed-over shipment TRK-DEMO-1 |
| DEMO-1007 | Accepted | Implant crown 26/A1 + stain task (tech-assigned) |
| DEMO-1008 | Submitted (post-revision) | E-max 12/BL2 + recorded revision #1 (Normal→Rush + notes) |

## Supporting records
- Catalog 6 items (DEMO-* codes, USD), inventory: 2 items + 1 location + 20pc receipt (opKey `demo-seed-receipt-1`), 1 shipment, 1 invoice (issued, PDF-renderable), 1 inspection, 1 case revision, 1 revision request, 1 task comment, 1 case note, 72+ audit events (all TenantId-scoped).
- 3D asset: `bodyParts3D-teeth.stl` (1.9MB, CC BY-SA 2.1 JP, DBCLS/BodyParts3D) — synthetic illustrative sample, millimetre units; attached to DEMO-1004 as `upper-arch`. Provenance documented in `frontend/public/models/ATTRIBUTION.md`.
