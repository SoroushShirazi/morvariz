# Product Demo Readiness Audit (Batch108)

Verified against the running tree (HEAD `bacb410` + worktree; .NET 10, React 19.2, Vite 7, TS 5.9, SQL Server, EF Core, Three.js). No Expo/RN app exists — the mobile path is the web app in a mobile browser (§1.1: no rewrite).

## Route inventory (39 nav dests, all real)
Workspace: Home, Workbench, Governance overview. Cases: Cases (+detail/chart/job-pack), Clinics (+detail), Work queue, Service desk, Catalog (+detail). Production: Production, Equipment, Shipments, Inventory, Procurement. Commercial: Price lists, Finance, Subscription, Reports. Digital: Studio, Assets, Data quality, Quality center. Knowledge: Knowledge, Integrations, Partners, Analytics. Organization: Members, Roles, Invitations, Branches, Enterprise, Academy. Governance: Audit, Records, Reliability, Release, Exceptions, Imports, Notifications, Account. Portal + auth routes outside the shell.

## Maturity classification
- **A Demo Ready**: Cases lifecycle (submit/accept/revise/complete/cancel), tasks + comments, notes, revision requests, inspections, shipments (ready/handover), invoices (issue/PDF), clinics, catalog items, price lists (read), inventory (items/locations/receipts/balances/movements), members/invitations/roles, audit, dashboard metrics (all computed from live queries, zero hardcoding — verified in Home.tsx: `failed && !ready` gate + per-section inline degradation).
- **B Functional with Limitations**: Digital Studio (opens real asset; full CAD editing is desktop-grade — mobile gets viewer fallback), Finance (quote/invoice/issue/record-payment present; no gateways by design), Subscription/SaaS (reads + plan data; no billing provider).
- **C Partially**: Equipment (records + downtime; no machine connectivity — correctly absent), Procurement (requests/orders present; approval flow thin), Knowledge (CRUD + approve/verify present).
- **F External Dependency**: Email/SMS senders (dev-inbox/file sink in Demo — no real delivery, honestly displayed), payment gateways (none configured — no fake success anywhere), partner webhooks/carrier tracking (manual handover only).
- No D/E pages found on the demo path: every nav destination renders against the real Demo API (evidence screenshots in `evidence/`).

## Prior batch reports
Batch97–107 masters under `docs/engineering/batch-NN/MASTER-BATCH-*.md` (where present) were consulted for endpoint/semantics claims and re-verified live where the demo depends on them (scan-role attach, home layout, nav registry). Test totals claimed by earlier batches were NOT re-run wholesale (shared Test DB reset risk — see demo-e2e-test-report.md).
