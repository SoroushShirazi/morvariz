# Morvariz — Master Execution Plan (Word سند 500+10 فاز)

Source: `DentalLab_OS_500_Phase_Master_Plan_FA.docx` (50 capabilities × 10 aspects
= 500 phases + 10 cross-cutting PWA/installer phases 501–510 = **510 phases**).

Mandatory rules (from the document, enforced): preserve the repo (no
reset/clean/rebuild); every phase covers backend/domain/DB/API/frontend/
permission/localization/test + acceptance, irrelevant parts excluded with reason;
no UI on mock data; synthetic labeled seed, idempotent, production-separated;
backend-enforced authZ + cross-tenant/IDOR tests; no fake external/AI/email/
payment/shipping/backup claims; never weaken tests; additive migrations only;
fa/en/ar/de + RTL/LTR everywhere relevant; per-phase file/endpoint/route/
migration/test evidence, then next phase.

Aspect order inside every group (10 phases): 1 requirements · 2 domain ·
3 database · 4 backend/API · 5 frontend/UX · 6 integration · 7 security ·
8 language/mobile · 9 tests · 10 ops/release.

## Execution order (dependency-driven)
1. Ledger + baseline (this file + PHASE_STATUS + DECISIONS + TEST_EVIDENCE + BLOCKERS). ✅ this session
2. G36 Delivery & Proof of Delivery — full vertical slice (M18). [highest-value missing core workflow; unblocks G40/G01/G05/G23]
3. G05 Exception Center (rule-based worklists over real data) + G01 command-center deep links.
4. G27 Procurement requests/PO/approval (receipts exist; no double-count).
5. G23 statements/export, G24 cash projection, G21 material-cost rollup (rule-based, no AI claims).
6. G44 import center (CSV dry-run), G48 backup/restore procedure, G50 in-app version.
7. Full verification (backend 189+ E2E 170+), honest report.

DEFERRED_WITH_REASON in-session: G20 automation builder (needs G05+G43),
G42 configurable forms (versioning + decisions), G47 editions (business decision).
BLOCKED (external): G16/G17 AI (no provider), G43 integrations (no accounts),
G505 devices, G11/G32 working-time policy (OQ open), G25 thresholds/credit (OQ-B03).

## Status ledger
`PHASE_STATUS.md` — all 510 phases with per-aspect status. `TEST_EVIDENCE.md` —
commands + counts. `BLOCKERS.md` — named external blockers only.
