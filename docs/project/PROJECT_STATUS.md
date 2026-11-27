# Morvariz — Project Status (index)

> Thin index. Authorities: capability truth → `docs/product/capability-map.md`;
> milestone truth → `docs/project/milestone-status.md`; execution log →
> `docs/roadmap/EXECUTION_CHECKPOINT.md`; continuation → `docs/project/SESSION_HANDOFF.md`.

## Product
Laboratory Operations Platform (modular monolith: .NET 10 + React 19 + SQL Server 2019).
Order→production→QC→rework runs end to end; invoices/payments and inventory ledger live;
dispatch, portal, notifications, reports/exports, AI provider missing or blocked.

## Architecture
Clean Architecture + DDD, one `OperationsDbContext` across schemas (`platform`,
`identity`, `org`, `audit`, `crm`, `catalog`, `cases`, `files`, `studio`, `billing`,
`inventory`), no cross-schema FKs, fail-closed tenant filters, outbox + job relay,
problem+json errors in fa/en/ar/de. Details: `docs/architecture/`.

## Last verified state (2026-10-21)
Backend 189/189 · E2E 156/156 (mobile-390 + desktop-1280) · tsc/build clean ·
i18n audit PASS (610 keys ×4) · roadmap VALID · Test+Dev DB at M17 · no commit ever made.

## Active / next
See `SESSION_HANDOFF.md` (active step + exact next command-level step).
