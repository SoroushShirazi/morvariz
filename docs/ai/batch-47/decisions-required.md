# Decisions Required

Classification: DECISION REQUIRED | PROPOSED

## Product / commercial

1. DECISION REQUIRED — Approve or reject an external AI provider (vendor, models, sandbox, pricing, rate limits, SLO). No provider work beyond local templates until approved.
2. DECISION REQUIRED — Approve data-handling policy + DPA + retention schedule + regional processing before ANY patient/customer data leaves the boundary. Current policy: nothing leaves.
3. DECISION REQUIRED — Define AI entitlements if monetized (Batch 45 SaaS is still Planned). Do not invent quotas/prices.
4. DECISION REQUIRED — Confirm the 5 implemented use cases are the right MVP; approve/reject deferred UC-6 (inventory), UC-7 (analytics), and UC-8 docs expansion.

## Privacy / safety

5. DECISION REQUIRED — Anonymization standard (transformation + re-identification assessment) if external summarization of notes/review text is ever desired. No anonymization claimed today.
6. DECISION REQUIRED — Conversational memory scope/retention/deletion/authZ if a multi-turn copilot is ever desired (currently stateless by design).

## Technical

7. DECISION REQUIRED — Frontend placement + string approval (EN/FA/AR/DE, RTL/LTR, themes, reduced-motion, i18n validation) before building the UI integration.
8. DECISION REQUIRED — Future automation milestone scope (trigger/condition/action catalog + simulation/approval) before AI drafting becomes promotable.
9. PROPOSED — Add `JobQueue` background processing only if a future use case genuinely needs it; none does today.
