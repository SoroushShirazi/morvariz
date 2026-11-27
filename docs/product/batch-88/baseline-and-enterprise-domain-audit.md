# Batch88 — Baseline & Enterprise Domain Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 316 dirty entries (Batch84–87 work preserved).
- Only foreign `:5173` (17168, calm-wolf) listening; verified, never touched.
- No commits, pushes, resets, or destructive ops. Dev read-only always.

## What actually exists (source-verified, 3 parallel audits)

**Identity/tenant:** `Organization` IS the tenant (`OrgId==tenantId`);
`Branch` = minimal sub-scope record (name + active, no delete,
deactivate blocked by assigned members); `Membership.BranchId` =
optional work-location attribute, never a tenant boundary;
`branches.manage` is the only branch string; Admin seed lacks
quality/capa/integrations-adjacent strings (least privilege intact).

**Inventory/procurement/finance:** `StockLocation` has NO branch
field; transfers are serializable + idempotent but do NOT preserve
lot (Batch88 P0 fix); reservations serializable with receipt-first
lots. Procurement/suppliers/finance have NO branch/location refs;
invoices are single-currency enforced, no FX, currency-grouped
reporting; receipts are link-only (never post stock).

**Production/assets/shipments/UI:** task assignment + skill gates;
Workbench/CaseOperations read-only composition with per-section perm
gates; TaskSavedView private filters; Ops health depths; demand
outlook with stated assumptions; assets OrgId-only + case links;
shipments header-only linear flow; Workbench/Production/
Procurement/Finance/Inventory pages + routes all exist.

## Gap matrix (only real gaps become work)

Persisted: orgs, branches, memberships, roles, locations, transfers
(lotless), reservations, suppliers, requests/orders/receipts,
invoices/payments, tasks, operations, assets, shipments.
Missing: branch contact/code fields + reactivate; Case.BranchId? +
transfer history; StockLocation.BranchId?/Code?; PR branch/location
attribution; transfer lot preservation; Workcell + equipment links;
ClinicAgreement (minimal); cross-branch aggregates (composer only).
Nothing duplicated; tenant boundary untouched; BranchId stays a
routing/attribution dimension, never a security boundary (explicit
decision §5 of the requirements: branch ≠ tenant; only genuinely
required scope levels implemented).
