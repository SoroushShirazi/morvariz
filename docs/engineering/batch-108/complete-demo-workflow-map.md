# Complete Demo Workflow Map (Batch108)

Primary scenario — **Case → Design → Production** (all steps executable by demo.owner on the Demo stack; evidence: dashboard + cases screenshots, live API):

1. Sign in as `demo.owner@demo.lab` → dashboard shows real counts (2 members, 3 clinics, 6 catalog, 72+ events).
2. Open Cases → filter by status (Draft/Submitted/Accepted/Completed all populated).
3. Open DEMO-1004 → prescription lines (bridge 14/A2), clinic, notes.
4. Odontogram tab → tooth 14 association (dental chart route, real case context).
5. Open Digital Studio → load the attached `bodyParts3D-teeth.stl` (`upper-arch` role visible in manifest/attachments).
6. Revision request open on DEMO-1004 (pontic contour) with reason text.
7. Tasks: DEMO-1003 milling task assigned to demo.tech with margin comment; tech sees it in Work queue (scoped login verified).
8. QC: DEMO-1005 passed inspection record.
9. Shipment: DEMO-1006 ready + handed over (TRK-DEMO-1, CourierManual).
10. Finance: DEMO-1006 issued invoice (PDF endpoint authorized; no gateway involved).
11. Inventory: zirconia blank balance 20pc at Demo Main Stock; movement history from the receipt.
12. Audit: every seed action recorded under the Demo tenant.

Secondary: invite flow (owner invites → accept creates member), role edit (Technician permissions PUT), receipt/adjust movements, invoice PDF render.
