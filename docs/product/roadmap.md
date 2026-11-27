# Prioritized Roadmap — Morvariz (value-based, supersedes module-number order as the plan view;
`../project/milestone-status.md` remains the status authority)

## Phase 0 — Done: foundation that earns trust (M00–M03) ✅
Specs + ADRs + green foundation + proven DB/mechanics. Exit: 57/57, 0/0 build. DONE.

## Phase 1 — The money-and-trust spine (next, in order)
(owner decisions 2026-10-19: **network-first** → branch transfer + multi-branch planning are entry
criteria here, not Phase 2; **minimal starter catalog** → M05 locks a small generic set, clinics extend;
**manual remake split** → P11 records, never infers; B03 commercial policy still open → soft-warn defaults)
1. **M04 Identity & Organization** — memberships, tenant middleware (scope from auth), roles/invitations,
   last-owner, suspension, audit first-writes, FULL IDOR matrix green. *Why first: everything gates on it;
   without it no business row is safe.* Needs: SoD finals + mail-adapter decision (deferred ok with stub).
2. **M05 CRM & Catalog** — clinics/dentists/contracts, work-type catalog + option schemas, price lists +
   overrides + thresholds, retire-not-delete. *Needs OQ-B02/S1 validation before locking clinical sets.*
3. **M06 Cases & Orders** — intake checklist, snapshots, revisions/diffs, per-line ops, S1/S4/S5 paths.
   First TRUE vertical slice: prescription→accept with money frozen correctly.
4. **M10 Collaboration & approvals + M07 files gate** — version-bound review, portal partition, scan gate +
   grants. *Trust hinge with clinics; do before production depth.*
5. **M15 Finance core** — invoices/allocations/credit/refund + balance/aging. *Bill-to-cash closes the loop.*

## Phase 2 — Run the floor
6. **M08 Workflow engine + M09 tasks/meetings** — versions/instances/guards/SLA + task/meeting core.
7. **M11 Planning + M12 Quality/CAPA + M13 Inventory/procurement** — multi-branch board, transfers,
   QC blocks, ledger, lots, PO flow (network-first per owner decision).
8. **M14 Equipment + M16 Shipping** — registry/downtime linkage, pack/POD/claims (+carrier sandbox).

## Phase 3 — Scale & smarts
9. **M17 Notifications** (provider wiring) → **M18 Automation** (gated rules) → **M19 Reporting**
   (dictionary live, budgets enforced).
10. **M21 SaaS + M22 Integrations** (credentials/rotation, import/export, webhook hardening).
11. **M20 AI assistant** — LAST among features: needs data + redaction + evals + budget owner + OQ-S7.

## Phase 4 — Harden & release
12. **M23 Security/privacy** (threat model, retention execution, secret scan, incident runbook) →
    **M24 Performance** (load evidence, SQL tuning, file/queue tests) → **M25 Release readiness**
    (restore drill gate, runbook, known-limits statement).

## Gating rules
- No slice starts with unresolved OQ-B/S items in its path without a documented safe default.
- Each slice delivers its S-scenarios + acceptance-matrix rows green, or the phase does not advance.
- Module numbers (M04…) are kept as stable IDs; this document sets their ORDER and entry criteria.
