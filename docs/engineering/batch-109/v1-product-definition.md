# V1 Product Definition (Batch109) — Morvariz 1.0.0-rc.1

**Identity**: dental laboratory management + digital workflow platform (lab-side). **Users**: lab owners/admins, managers, technicians, QC inspectors, inventory operators, shipping staff, clinic users via portal. **Problem solved**: case intake → prescription → 3D design review → production → quality → shipment → invoice, with tenant isolation, audit, and bilingual RTL/LTR UX.

## V1 modules (all verified live)
Auth · Organizations/members/roles/invitations/branches · Clinics/dentists + dentist portal · Catalog/price lists · Cases + chart + job pack + full lifecycle · Work queue/tasks/comments · Digital assets + scan roles · Digital Studio (scoped) · Design revisions + review notes + handoffs · Production ops · Quality inspections · Inventory + procurement · Shipments · Finance invoices/PDF · Reports/analytics · Knowledge/training · Service desk · Notifications · Audit/records · Equipment (records only) · Integrations/partners (manual/disconnected) · SaaS/subscription (reads).

## V1 workflows (end-to-end verified on Demo)
Case intake → prescription → tooth/shade → submit/accept/revise/complete; scan upload → role → Studio load → measure/note → revision → review → handoff → production task → QC → shipment → invoice. Invite → accept → role; receipt → balance → movement; NCR → rework where seeded.

## Boundaries
Languages: fa/en (+ar/de strings present, EN/FA verified). Devices: desktop/tablet/mobile browsers (no native app). No external CAD kernel, no CAM, no payment gateways, no real email/SMS, no carrier APIs — all disclosed in-product (empty/disconnected states, local-only labels, docs).
