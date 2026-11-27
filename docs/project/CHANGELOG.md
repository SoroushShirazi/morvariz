# Morvariz — Changelog (from execution evidence)

Real history only (each entry = executed slice with green suites). No commit was
ever made in this repo; SHAs below are absent until the first push (see
`SESSION_HANDOFF.md`). Full per-slice detail: `docs/roadmap/EXECUTION_CHECKPOINT.md`.

## 2026-10-21 — M24 Landing premium redesign + 3D hero
Midnight identity, procedural 3D incisor hero (lazy chunk), staged motion,
credibility strip, inventory FAQ. landing.spec 30/30, E2E 156/156.

## 2026-10-21 — M23 Studio workbench completion
Measurement rename endpoint, empty state, select+focus, visibility toggle,
confirmed delete, case-switch reset, back preset, explicit scale radios.
Backend 189/189, E2E 152/152.

## 2026-10-21 — M22 INV-1 inventory ledger
`inventory` schema (items/locations/movements/reservations), M17 (Test+Dev),
serializable allocation, InventoryPage + case materials, 34 keys ×4.
`InventoryTests` 13/13, Journey I 4/4, backend 188/188, E2E 150/150.

## 2026-10-21 — M21 audit refresh + Unicode probe
Capability map + gap analysis corrected; Persian/Arabic persistence proven
faithful (`UnicodePersistenceTests`). Backend 175/175.

## 2026-10-21 — M20 FIN-1 invoicing and payments
`billing` schema, draft→issued→partial→paid lifecycle, idempotent payments,
FinanceSection, 15 keys ×4. `FinanceTests` 13/13, Journey E 4/4, M16 (Test+Dev).

## 2026-10-21 — M19 audit refresh + mutation hygiene
`useMutation` unification, dead-export removal, capability-map refresh.

## 2026-10-21 — M18 language-aware errors
Localized problem+json (fa/en/ar/de) + code-based UI interpreter.
`ErrorLocalizationTests` 11/11, `errors-i18n.spec` 12/12.

## 2026-10-20/21 — M06–M17 core vertical slices
Cases/orders, files/assets, production/QC/rework, notes, studio measurements,
chart/treatment, preflight, ops overview (migrations M06–M15). E2E coverage per slice.

## 2026-10-19 — M00–M05 foundation
Repo recon, domain discovery, 20 ADRs, .NET/React scaffolding, identity/org,
CRM/catalog, auth hardening, landing v1, dashboard. Baseline suites green.
