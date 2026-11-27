# Morvariz — Product Completion Master Plan

Living plan for finishing the product. Evidence date: 2026-10-21 (baseline re-verified:
build 0/0, backend 189/189, E2E 156/156, tsc/build clean, i18n 610×4 PASS).

## Tracks and status
| Track | Scope | Status | Evidence |
|---|---|---|---|
| A — UX hardening | Prompt removal, confirmations, stale-state fixes, deep links | In progress (this mission) | E2E per fix |
| B — Operational completeness | Dispatch/POD, purchasing, credit/refund, statements, reports, portal | Planned (sized below) | — |
| C — Mobile + PWA | Responsive verified; manifest + service worker + install tests | DONE 2026-10-21 (E2E 8/8 vs preview; real-device install still open) |
| D — Windows distribution | Publish + install/uninstall + migrate + health + docs | IN PROGRESS (scripts + API support done, verified as far as non-admin allows) | Install sim log |
| E — Release readiness | Config, bootstrap, backup/restore docs, release process | In progress (this mission) | Checklist |

## Completed (verified, with tests)
Identity/org/roles, CRM, catalog/pricing, cases/orders, production/QC/rework,
files/assets, studio measurements, finance (invoice/pay), inventory ledger,
4-language errors + UI, premium landing with 3D hero. See `CHANGELOG.md`.

## Explicitly out of scope until decided
AI inference (Blocked: no provider), CAD generation, mobile native apps, SaaS billing.
