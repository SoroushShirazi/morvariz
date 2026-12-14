# Module Demo Readiness Matrix (Batch108)

A = Demo Ready (real data + working ops + tests), B = Ready with Limitations, C = Partial, F = External Dependency. Evidence: live Demo stack + screenshots unless noted.

| Module | Class | Notes |
|---|---|---|
| Home dashboard | A | live counts, drill-downs, scoped tech view (28/28 specs) |
| Cases + lifecycle | A | 8 seeded states, real transitions + validation |
| Dental chart / odontogram | A | tooth-linked lines (chart specs green per prior batches) |
| Work queue / tasks / comments | A | assigned tasks, comments, role-scoped |
| Digital Studio + assets | A/B | real STL open + role manifest; heavy CAD editing is desktop-grade |
| Production operations | B | tasks/operations present; equipment has no machine link (honest) |
| Quality inspections | A | passed inspection + rework path seeded |
| Shipments | A | ready/handover/tracking, manual courier (no carrier API — honest) |
| Catalog / price lists | A | 6 items; price-list reads verified |
| Inventory / receipts / balances | A | receipt + balance + movements live |
| Finance invoices / PDF | A | issued invoice, server-rendered PDF; no gateways (none claimed) |
| Members / roles / invitations | A | invite→accept→role-PUT all exercised by seed |
| Audit / records | A | 72+ tenant-scoped events, export endpoint exists |
| Knowledge / training | B | CRUD + approve present; thin demo content |
| Subscription / SaaS | B | reads work; no billing provider (none claimed) |
| Integrations / partners / portal | B | dentist portal scope exists; no external connectors (displayed as-is) |
| Email / SMS | F | dev-inbox/file sink in Demo; no real delivery, UI shows real state |
| Tunnel sharing | C | script ready, fail-fast; cloudflared absent (blocked, documented) |
