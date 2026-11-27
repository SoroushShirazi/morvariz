# Personas — Morvariz

Needs/goals/workflows per persona. Permissions: `../domain/roles-and-permissions.md` (normative).
All personas below are **[KNOWLEDGE]** (archetypes from lab practice) until a real customer validates;
nothing here invents permissions outside that catalog.

## Lab side
- **P-01 Lab Owner.** Goals: margin, on-time %, remake cost control. Needs: KPI dashboard, clinic
  profitability, remake/cost attribution, subscription/plan control. Daily: reviews exceptions only.
- **P-02 Lab/Production Manager.** Goals: full queue, no idle techs, no late cases. Needs: production
  board (dept/tech/due/clinic), capacity vs load, blocker list, reroute on breakdown. Daily: plans,
  assigns, chases.
- **P-03 Reception / Intake.** Goals: complete files in, accepted fast. Needs: intake checklist per
  work type, missing-info loop, duplicate detection, rush flags. Daily: registers, validates, follows up.
- **P-04 Technician / CAD Designer.** Goals: clear task, right files/materials, no rework surprises.
  Needs: my-queue with versions bound, time logging, handover notes. Daily: executes, logs, hands over.
- **P-05 QC Inspector.** Goals: nothing bad ships. Needs: versioned checklist, evidence capture,
  NCR/CAPA flow, override path with reason. Daily: inspects, blocks, verifies.
- **P-06 Inventory Clerk.** Goals: no stockout, no expired lots in production. Needs: ledger view,
  reservations, receipts, low/expiry alerts, lot trace. Daily: receives, issues, counts.
- **P-07 Accountant.** Goals: collectible revenue, clean receivables. Needs: invoices, allocations,
  balances, credit notes, aging, exports. Daily: invoices, allocates, chases.
- **P-08 Shipping Operator.** Goals: right case, right clinic, on time, proof. Needs: pack lists,
  labels (minimal data), POD capture, damage/claim path. Daily: packs, dispatches, confirms.
- **P-09 Customer Service.** Goals: calm clinics. Needs: case timeline in plain language (no internal
  notes), tickets, complaints linked to cases, SLA. Daily: answers, tickets, follows up.

## Customer side
- **P-10 Dentist.** Goals: fit on first try, on the promised day. Needs: easy prescription (teeth,
  work type, material, shade + photos/scans), status in plain language, design approval with visuals,
  invoices/balance. Daily: prescribes, approves, occasionally complains.
- **P-11 Clinic Manager.** Goals: predictable cost + timing across dentists. Needs: multi-dentist view
  (own clinic only), contract pricing, statements, support channel. Daily: monitors, pays, escalates.

## Platform side
- **P-12 SaaS Operator.** Goals: healthy tenants, paid plans. Needs: plan/quota/subscription ops,
  integration health, backups — WITHOUT case content (blind by default).
- **P-13 Auditor (read-only).** Goals: verifiable truth. Needs: scoped audit trail, exports, retention
  evidence. Never mutates.

## Cross-persona truths (drive design)
- Dentists describe work in clinical terms (tooth, restoration, material, shade, photos); the lab
  translates into production steps — the prescription form is THE critical UX contract **[KNOWLEDGE → OQ-B02]**.
- Technicians fear silent changes: every version/assignment/deadline change must be visible + attributed.
- Owners decide on remake liability and rush pricing — the system records, never infers fault.
- Nobody reads internal notes except the lab: visibility partitioning is a trust feature, not a filter.
