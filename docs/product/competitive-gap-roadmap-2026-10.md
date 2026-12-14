# Competitive, Gap & Roadmap Review — 2026-10-19 (addendum)

Extends (never replaces): `vision-scope.md`, `personas.md`, `capability-map.md`,
`gap-analysis.md` (M01-era), `roadmap.md`, `milestone-status.md`, `acceptance-matrix.md`,
`DESIGN-SYSTEM.md`. Every claim below links evidence; anything unfetched is marked as such.

## 1. Verified baseline delta (what changed since gap-analysis.md)

| Area | Then (M01) | Now (verified this turn) | Evidence |
|---|---|---|---|
| Identity/membership/orgs | Missing | L4 (85/85 backend incl. logout-revocation test) | `M04IdentityTests`, `M04ApiTests`, E2E `auth.spec.ts` 10/10 (refresh-revoked-over-wire) |
| CRM + catalog/pricing | DocOnly | L4 (10 backend tests + 6 E2E) | `M05CrmCatalogTests`, `M05ApiTests`, `crm.spec.ts`, migration `M05_CrmCatalog` |
| Auth UX/session | n/a | L4: server-side logout, silent refresh (single-flight), next-resume, forgot/reset UI, visibility toggle, signed-out notice | `session.tsx`, `client.ts`, `auth.spec.ts`, `signed-out.png` reviewed |
| UI shell/i18n/Studio | n/a | L4 for implemented routes (58/58 E2E, 9 viewports) | screenshots reviewed; `DESIGN-SYSTEM.md` |
| Cases/production/QC/finance/inventory/shipping/reports/AI | DocOnly | Still DocOnly (no endpoints — verified by grep) | roadmap M06+ |
| OQ-B03 (commercial policy) | Open | Still open; blocks M15 gates only | `open-questions.md` |

Maturity scale: L0 none · L1 requirements · L2 partial/UI-only · L3 persisted+integrated ·
L4 rules+auth+tests · L5 verified E2E + ops visibility. Identity/C RM/catalog/auth-UX sit at L4
(L5 needs production ops evidence: backups, alerting, load — M23+).

## 2. Competitive research (source-backed, honestly scoped)

Fetched and inspected: **ToothClick** (toothclick.com — production overview figures, case
table CASE/CLINIC/STAGE/DUE, flow strip Received→Production→QC→Dispatched, work-order timeline,
invoice-case linkage, dispatch board) and **Linear** (linear.app — dense lists, status pills,
command palette, restrained motion). Prior turn's notes reused; no re-fetch needed.
**Inaccessible this turn (transport-blocked, NOT inspected):** DentlFlow, Dental Lab Guru,
Origins Solutions, both Dribbble shots, SaaSUI/SaaS Interface/Stripe/Vercel. No conclusions are
drawn from them; the Dribbble direction was implemented from the prompt's in-text description
(cool neutrals, reference blues, editorial type, 3D dental accents) — labeled as interpretation.

| Capability | ToothClick (official site) | Linear (official site) | Morvariz |
|---|---|---|---|
| Case intake + tracking | Confirmed (marketing) | n/a | Missing → M06 |
| Production stage visibility | Confirmed (marketing) | n/a (issue states) | Missing → M08+ |
| Clinic/dentist CRM | Implied (clinic names) | n/a | L4 (this repo, tested) |
| Pricing/billing linkage | Confirmed (marketing) | n/a | Partial: basis API, no invoices → M15 |
| Dentist portal | Secondary evidence | n/a | Missing → M10+ |
| Command palette | Unknown | Confirmed | L4 (real destinations) |
| Audit trail | Unknown | n/a (activity) | L4 (scoped reads, relay) |
| Pricing | Published (₹9,000/yr India, $250 abroad) | Published tiers | None (no SaaS billing — OQ-B05) |

Market minimum (from ToothClick evidence): case list with stage/due, clinic association,
production visibility, invoice linkage, dispatch view. Morvariz leads on auth/audit/multi-org
rigor; trails on every case-centric workflow. Differentiator opportunity: end-to-end traceability
(prescription → design → production → QC → delivery → invoice on ONE audited record) + honest
empty states instead of fabricated dashboards — no competitor markets this explicitly.

## 3. Gap matrix (top deltas only; full catalog stays in requirements-catalog.md)

- P0 (security/integrity): refresh-survives-logout — FIXED this turn (revocation + wire proof).
  Remaining P0: none known; secrets handling + dependency review at M23.
- P1 (core workflow): M06 Cases (intake validation, snapshots, transitions, history) — next.
- P2 (operational/commercial): M07 assets, M08/M09 workflow/production, M10 approvals, M11/M12/M13
  planning/QC/inventory, M14/M16 shipping/maintenance, M15 finance (needs OQ-B03), M05-scorecard.
- P3 (analytics/automation): M17-M19 reports/exports, M18 rules, M21 platform admin, M22 integrations.
- P4 (differentiators): M20 AI (provider abstraction + human gates), voice/Persian NLP, forecasting.

## 4. Roadmap reaffirmation

Existing `roadmap.md` phase order holds; this review changes nothing structural. Next three:
M06 Cases & Orders → M07 Assets & Studio persistence → M08 Workflow engine decision
(explicit state machine recommended for first release over generic engine: fewer states,
auditable transitions, matches acceptance-matrix forged-transition rows).

## 5. Open decisions (only what cannot be inferred)

- OQ-B03 commercial policy (credit/dunning/overpayment): still needs finance-owner input; blocks M15.
- OQ-B05 deployment target (on-prem vs cloud): needed before M16/M23 spend.
- OQ-S1..S7 specialist gates (clinical option sets, QC criteria): needed before M06/M12 depth.
- Dribbble fidelity: references never fetched — user should confirm the blue direction (screenshots:
  `signed-out.png`, `crm-clinics.png`, `catalog-item.png`) or supply accessible alternatives.
- Auth boundary (documented, not a question): access tokens remain valid ≤15 min post-logout
  (bearer semantics); refresh family dies immediately. No change recommended.

## 6. Addendum 2026-10-22 — Dentolize (clinic-side) patterns vs Morvariz (lab-side)

Fetched and inspected (marketing pages, not product behavior): `dentolize.com/our-feature/`,
`dentolize.com/labs/`, `dentolize.com/task-management/` (2026-10-24: rule-created tasks
from events — unpaid-past-threshold opens collection task, overdue lab case opens chase
task, low feedback opens call-back; every card has one owner + due date + linked record;
recurring overdue tasks framed as process problems), `dentolize.com/dynamic-dashboard/`
(2026-10-24: role-tabbed dashboard, every figure drillable to the underlying operation,
per-branch visibility by permission — all already true of our Home attention + queue
`?due=` drill-downs; no new gap). Dentolize is a
CLINIC system; only lab-justified patterns transfer. Decisions:

| Observed | Lab relevance | Current OS behavior (evidence) | Decision |
|---|---|---|---|
| Stock auto-deducts on procedure completion | High (pillar 4) | Movements carry CaseId/TaskId/ReservationId (`InventoryService`); per-case list exists (`CaseMaterialsSection`); consumption is explicit, never automatic | REJECT auto-deduct (no BOM model exists — recipes would be invented); keep explicit traceable movements |
| Lab fee recorded per case + margin vs invoice | High (pillar 5) | Invoices snapshot cases; rework tracked as tasks; no per-case cost rollup | INVESTIGATE (this mission) — margin only from recorded inputs, never assumed |
| Dentist sees order status/shade/due date | High (pillar 2) | G09 versions/approvals/requests built; portal surface designed, unapproved | BLOCKED on G06 auth design (E-510-03); no hidden portal |
| Dashboard open/overdue/due drill-downs | High (pillar 1) | Home attention (13 detectors) with case deep links; queue `?due=` filters | DONE + extended this mission (open revision requests detector) |
| Audit log with actor names | Medium | Audit export + timeline with actor/reason | DONE (no change) |
| QR case identification | Low | No hardware, no requirement | DEFER (X-DEVICE class; manual refs suffice) |
| WhatsApp/insurance/loyalty/ZATCA/patient scheduling | None for a lab OS | Absent | REJECT (clinic scope; mission section 4 requires lab justification) |
| Rule-created tasks (event → owned, dated, linked card) | High (pillars 1/3) | 13 G05 detectors surface attention with deep links, but create NO tasks; no auto-task requirement exists | DEFERRED: detectors already link to action; auto-creating tasks without an approved rule/owner/dedup policy would invent workflow (see §12 automation rules) |

## 7. Addendum 2026-10-22 — pillar-5 margin finding (recorded inputs only)

Investigated per-case margin (lab fee vs cost) against the actual schema:
revenue exists (invoices snapshot cases, `Invoice.CaseId`); material
consumption is case-linked (`StockMovement.CaseId`) but carries NO cost
snapshot and tasks record NO labor time; `InventoryItem.UnitCost` is current,
nullable, and unlabeled by valuation method. Conclusion: margin is NOT
computable without inventing historical costs or labor rates — no margin view
built. The case page already co-locates the honest inputs (FinanceSection +
CaseMaterialsSection + rework tasks). Revisit only when cost snapshots or
time tracking exist as recorded requirements.
