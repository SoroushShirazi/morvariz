# Product Vision & Scope — Morvariz

Source labels used across the discovery set: **[REPO]** verified in code/docs/tests ·
**[KNOWLEDGE]** professional dental-lab knowledge, NOT yet validated by a real lab customer —
do not lock domain rules on it without validation · **[ASSUMPTION]** working hypothesis with
rationale · **[SPECIALIST]** needs dental/finance/legal expert. Unvalidated items never appear
as `Must` requirements without a validation path (see `open-questions.md` OQ-Bxx).

## Vision
Morvariz is the operating backbone of a dental laboratory: every prosthetic case is
traceable from the dentist's prescription to delivery and settlement, with tenant-proof data,
versioned clinical/technical content, guarded production flow, auditable money, and honest
operational reporting — usable by a 5-person lab and a multi-branch network alike **[ASSUMPTION:
scalability target; first customer profile unconfirmed → OQ-B01]**.

## Users & customers
- Buyer/operator: lab owner (single or multi-branch). Day users: reception/intake, production
  manager, technicians/CAD designers, QC inspectors, inventory clerk, finance, shipping, CS.
- External users: clinic managers/dentists via a scoped portal (order, track, approve, pay-view).
- Platform operator (SaaS): plans/quotas/health — blind to case content by default.
Details: `personas.md` (needs/goals) + `../domain/roles-and-permissions.md` (permission matrix).

## Business value (why it earns its keep)
1. No lost cases: intake completeness gate + SLA + escalation **[KNOWLEDGE]**.
2. No silent rework loops: version-bound approvals, append-only QC, linked rework/remake with
   cost/liability recorded — not blamed **[REPO: SM-5/SM-6/INV-007/009]**.
3. Money clients can argue with: snapshot pricing, immutable invoices, allocation trace **[REPO]**.
4. Material truth: ledger stock + lot traceability (which cases used which lot) **[REPO]**.
5. Proof for disputes: audit + history on every sensitive transition **[REPO]**.

## Product boundaries (IN scope for the backend)
Prescription intake → completeness → pricing/approval → planning → production → QC →
dispatch/delivery → invoicing/settlement; plus catalog, files, tasks/meetings, inventory,
equipment, notifications, automation, reporting, SaaS, integrations, audit. **[REPO: 22 contexts]**.

## OUT of scope (explicit, not ignored)
- Clinical diagnosis/treatment planning or advice (lab executes prescriptions; OQ-S7) **[SPECIALIST]**.
- Full general ledger/accounting suite (operational finance only; export to accounting) **[REPO]**.
- Chairside/clinic management, patient records beyond the lab's opaque reference **[REPO: INV-010]**.
- CAD/CAM design algorithms, 3D rendering, shade auto-matching (backend governs files/approvals) **[REPO]**.
- Hardware drivers/telemetry without a real, permitted integration **[REPO]**.
- Claimed compliance (GDPR/ISO/MDR/HIPAA) without formal assessment **[REPO]**.

## Non-goals for v1 (deferred with a path, not dropped)
Multi-region hosting, external broker/Kafka, OIDC SSO (boundary ready), AI beyond governed
assistant, carrier/payment live integrations (adapters + sandbox first). Each has an ADR gate.
