# Feature Visibility & Discoverability Audit (Batch109)

Method: every Endpoint area mapped to routes/pages/nav (registry doc); sub-agent mock-hunt over 13 page families; live click-through of Demo nav.

## Findings
- **Zero completed business features hidden**: all 30 registry rows have a route; all user-intended ones are in NAV_GROUPS (39/39) or contextual surfaces (case tabs, Studio panels, portal shell). API-only rows are genuinely internal (health, dev, outbox, platform scaffolding).
- **No fake controls found**: page audit found no dead buttons, no mock toasts, no `Math.random` metrics, no lorem/coming-soon.
- **Completed work is surfaced**: CaseDetail has Timeline + history filter + per-tab histories (invoices, shipments, handoffs, revisions, approvals, review requests, files); Studio shows measurement lists, review threads, handoff list + preflight; Finance shows ledger + receipts; Inventory shows movements; Shipments show status chain; Audit shows everything tenant-scoped. Toast-only confirmation: none found (mutations refresh lists + history).
- **One labeling gap (P2, kept)**: Studio pins/angles/layers/sessions ARE labeled local-only in the UI (`t.localOnlyNote` rendered) — honest but easy to miss at a glance. Improvement: a single "Local drafting aids" section header was considered; not applied to avoid churning Studio strings before V1 freeze (recorded Post-V1 polish).

## Navigation completeness
Every nav item opens a real page with loading/empty/error/success states (verified across evidence runs EN+FA, desktop/mobile/tablet). No dead links. Global search (Ctrl+K) preserved alongside nav search.
