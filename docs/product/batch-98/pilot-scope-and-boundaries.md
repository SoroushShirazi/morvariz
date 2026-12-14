# Pilot Scope & Boundaries (Batch98 — conditional, synthetic only)

Pilot workflow (core restoration path): Clinic Intake → Digital Prescription → Case Creation → Asset Upload → Digital Studio → Design Review → Design Handoff → Production → Material Traceability → Quality Inspection → Rework (where applicable) → Reinspection → Shipment → Case History → Related Finance.

Per-stage: Intake INCLUDED; Prescription INCLUDED; Studio INCLUDED WITH LIMITATIONS (no GPU equivalence proof; modelSuitability is human judgment); Handoff INCLUDED; Production INCLUDED (manual recording; NO machine activation); Traceability INCLUDED; QC INCLUDED (no invented tolerances); Rework INCLUDED; Shipment INCLUDED (no delivered-from-label); Finance INCLUDED read-only sums (no live billing); Portal INCLUDED (dentist own-clinic only); API INCLUDED sandbox-only; Multi-branch INCLUDED.

Excluded: live CAD/CAM machine control, live billing charges, cross-tenant views, data deletion, HMAC-vault webhooks (simulated only). Prohibited: real patient data, real clinic invites, production DB contact, machine activation, charge capture.

Pilot org: synthetic only (`PILOT98-*` in Test_E2E). Stop conditions + approvals: see stop-conditions + signoff register. No real laboratory is named or included.
