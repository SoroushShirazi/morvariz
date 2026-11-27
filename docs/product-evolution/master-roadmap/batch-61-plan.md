# Batch 61 Plan — Core Product Workflow Excellence

Objective: end-to-end coherence of the real laboratory workflow (onboarding → delivery + history/audit/reporting), verified before any UI polish. Uses Batch 60's method catalog; no fixes before the touched area is inventoried.

Scope: 17 workflow areas per program (org, membership, clinic, case intake/acceptance/assignment, tasks, technician assignment, status transitions, assets, QC, approval, rework, delivery, closure, history/audit, reporting). Integrity matrix (backend/DB/authZ/tenant/UI/tests) with VERIFIED only on executed evidence. State machines re-documented from code (no invented rules; open rules → decision log).

Fix priority: data integrity → tenant isolation → authZ → invalid transitions → duplicates → audit → concurrency → error consistency → incomplete steps → evidence-backed UX. E2E tests for happy/invalid/unauthorized/cross-tenant/suspended/duplicate/concurrent/missing-data/rework/cancel/recovery paths on synthetic fixtures. UI only after backend verification (4 locales, RTL, themes preserved; new strings fully translated).

Effort: discovery M (1–3 day range); matrix + state machines M; fixes per-issue S each (only as found); E2E M; UI S–M if warranted. Dependencies: 60 catalog for touched areas. Decisions: any new business rule needs Product approval (or recorded as open).
