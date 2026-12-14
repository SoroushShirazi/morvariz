# Product Value Assessment (Per Module)

Classification: VERIFIED (capabilities) | ASSUMPTION (usage frequency — no customers to measure)

Frequency labels below are engineering judgments from test coverage + workflow position, explicitly NOT usage data.

- Case Management: intake→accept→revision→complete; VERIFIED core. Frequently-used core; frictions: none reproduced./power users: lab staff. Limitation: post-accept immutability (by design).
- Clinic Portal: own-scope cases/orders/files/notes/approvals; VERIFIED core. Frequently-used core (clinic side). Limitation: note-post perm shape (P3 gated).
- Digital Department: versioned assets, exact-version links; VERIFIED core. Frequently-used core. Limitation: no AV verdict (P2).
- 3D Studio: point measurements, explicit units; VERIFIED advanced. Rarely-but-importantly used. Limitation: client-only rendering.
- Design Collaboration: threads + revision requests; VERIFIED core. Frequently-used core. Limitation: no annotation overlay entity (notes/threads used instead — adequate, not a gap).
- Approval Workflows: pin exact versions; VERIFIED core. Frequently-used core. No reproduced friction.
- Manufacturing: status tracking; VERIFIED, scope-limited. Frequently-used core. Limitation: no telemetry (out of scope, not a defect).
- Inventory: stock/reservations/receipts/PO lifecycle; VERIFIED core. Frequently-used core. Limitation: no per-site stock (needs Product decision).
- QC: inspections + idempotent rework; VERIFIED core. Frequently-used core. No reproduced friction post-Batch-52.
- Rework: per-inspection idempotent; VERIFIED core. Rarely-but-importantly used.
- Analytics: counted-facts read models; VERIFIED advanced. Rarely-but-importantly used. Limitation: no cross-org rollup (no group model).
- Notifications: DOES NOT EXIST — unsupported promise, not a module. Must not appear in value claims.
- Automation: DOES NOT EXIST — advisory only. Not a value driver today.
- AI Assistance: backend-only local summaries, no UI — NOT INCLUDED as product surface. Not a value driver until provider + UI + approval.
- Commercial Management: lab A/R only; SaaS absent. Manual admin supported; self-service absent (out of scope).
- Enterprise Administration: org/branch/roles/audit; VERIFIED core. Rarely-but-importantly used. Limitation: no group model, no closure path.

Nothing removed: low-frequency modules (rework, analytics, enterprise admin) have clear business purpose. No unsupported promises retained in scope.
