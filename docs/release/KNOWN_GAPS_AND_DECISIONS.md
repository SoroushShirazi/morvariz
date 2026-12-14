# Morvariz — Known Gaps & Decisions

## Implemented-partial (usable within stated limits)
- PWA: installable shell with honest online-only behavior; real-device
  install testing not performed (desktop emulation only); no push notifications.
- Production: flat task lifecycle; no stages/capacity/time-log/checklists.
- Finance: no credit/refund/tax/multi-currency/statements.
- Inventory: no procurement/valuation/lot-enforcement/reorder-automation.
- Reports: live ops KPIs only; no history/export.
- Notifications: logging sender only (delivery=manual, never claimed sent).

## Missing (no code)
Dentist portal · workflow definitions (builder; only version snapshots exist) ·
AI inference · SaaS billing.
(Verified 2026-10-26: equipment registry/lifecycle, design approvals/version pins,
procurement + suppliers, and dispatch/POD/fail/return all exist with green E2E —
see `frontend/e2e/{equipment,design,procurement,delivery}.spec.ts`; they no
longer belong in this list.)

## Blocked (named external dependency)
- AI: no provider/config/credentials.
- Email/SMS: no SMTP/SMS account.
- Carrier tracking: no carrier account (manual tracking supported by design).
- Code signing: no certificate (installer ships unsigned; config prepared).

## Decisions (safe defaults in force; owner may override)- D-FIN-1: overpayment rejected outright (never auto-credited).
- D-FIN-2: paid invoices terminal (no cancel; refund needs OQ-B03).
- D-FIN-3: single-currency invoices; no FX conversion anywhere.
- D-FIN-4: no tax computed (no jurisdiction rule on file).
- D-INV-1: no unit conversions (g≠ml≠pc enforced by closed vocabulary).
- D-INV-2: negative available stock forbidden (validated pre-commit + serialized).
- D-INV-3: no automatic release/consume on UI request (explicit actions only).
- D-UX-1: server is authorization authority; hidden buttons are not security.
- D-UX-2: destructive actions need explicit confirmation (being rolled out, UX-02).
- D-OPS-1: single-host deployment assumed until OQ-B05 answered.
- D-OPS-2: SQLite is NOT supported (SQL Server 2019+, compat 150).
- D-SEC-1: no default admin credentials anywhere (bootstrap creates owner).
- D-AI-1: no patient data leaves the boundary (no provider exists).

Open product questions: `docs/domain/open-questions.md` (OQ-B03/B05/B06/B07, OQ-S1…S7).
Prior execution decisions: `docs/project/DECISIONS.md`.
