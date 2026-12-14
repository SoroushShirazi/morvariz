# Domain Open Questions — Morvariz

**Authority:** this file owns *undecided domain questions*. Rule: nothing here is a decision.
CONFIRMED section lists only owner-approved items (M00). Each OPEN item has options + trade-offs +
a recommendation, so work never blocks without cause. Resolved items move to `../architecture/architecture-decisions/`
(M02) with date + decider — never silently deleted. `[S]` = needs dental/finance/legal specialist.

## CONFIRMED (owner-approved, M00 2026-10-19 — do not relitigate without new evidence)
- **C-1** TFM `net10.0` · **C-2** ASP.NET Core Identity · **C-3** single-DB + `tenantId` isolation ·
  **C-4** git init done, zero commits · **C-5** modular monolith default, no microservices for fashion ·
  **C-6** Case ≠ Order; statuses never merged; money = decimal; UTC storage; synthetic test data only.

## OPEN — answerable without blocking M02/M03 (defaults noted [P])
- **OQ-01 PK strategy: sequential Guid vs bigint identity? [P: Guid sequential]**
  Guid: safe for outbox/events/imports, merge-safe; costs 16B keys + index discipline. Bigint: compact,
  human-friendly, but enumeration-prone + merge-hostile. Rec: Guid (`NEWSEQUENTIALID`/ordered) — lock in M02 persistence ADR.
- **OQ-02 Human-readable numbers (CaseNo/OrderNo/InvoiceNo): format? [P: `{ORG}-{YEAR}-{SEQ}`]**
  Options: per-org yearly sequence (nice, needs sequence table + concurrency care) vs Guid-only (simple, hostile UX).
  Rec: per-org sequences for Case/Order/Invoice; lock concurrency design in M03.
- **OQ-03 Money precision: `decimal(19,4)` vs `(18,2)`? [P: 19,4 storage, 2 display]**
  4dp absorbs unit-price/FX math; rounding policy per currency at presentation/allocation. Rec: 19,4 + documented remainder rule.
- **OQ-04 Overpayment default: hold-as-credit vs auto-allocate? [P: hold-as-credit + notice]**
  Auto-allocate surprises clinics; hold requires a visible credit balance + apply flow. Rec: hold-as-credit; finance specialist to confirm.
- **OQ-05 Negative stock: hard-reject vs per-material backorder? [P: reject default, opt-in backorder flag]**
  Rec: policy flag on Material; ledger enforces. Ops input needed at M13.
- **OQ-06 Download-grant TTL + portal session length? [P: 15 min grants]**
  Shorter = safer, more refresh traffic. Rec: 15 min; tune with measurements in M07/M10.
- **OQ-07 Default org timezone/currency/locale for seeds? [P: Asia/Tehran, IRR, fa-IR — configurable]**
  Nothing hardcoded in logic; dev-seed defaults only. Owner to confirm target market(s).
- **OQ-08 Audit store: same-DB partitioned table vs separate store? [P: same DB, tenant+time partitioned, M02 ADR]**
  Same-DB keeps transactions simple; separate scales writes. Rec: same-DB first, revisit on measured load (M24).

## OPEN — needs specialist [S] (default-safe behavior specified; validation before build of that slice)
- **OQ-S1 Prosthesis taxonomy + required options/shades/materials per type** (affects C5 schemas, C10 criteria).
  Safe default: free-form option schema + mandatory shade/system/method fields; block nothing clinically.
  Need: prosthodontist validates lists before M05/M12 build.
- **OQ-S2 FDI plausibility rules** (e.g., bridge span limits, deciduous/permanent mix, same-tooth multi-line).
  Safe default: structural validity only + review warnings, never auto-diagnosis. Need: dental expert rule set.
- **OQ-S3 QC critical criteria + thresholds per product type** (margin fit, contacts, occlusion, aesthetics).
  Safe default: checklist framework with all criteria non-critical until expert marks critical. Need: QC specialist.
- **OQ-S4 Remake cost/liability policy** (lab vs clinic split, warranty windows). Safe default: explicit manual
  split, no inference. Need: business owner policy.
- **OQ-S5 Tax/clock rules per jurisdiction** (invoice content, rate sourcing, fiscal numbering **[S]**).
  Safe default: configurable rate tables + sequential numbers; no compliance claims without formal assessment.
- **OQ-S6 Calibration/inspection regimes for equipment** (intervals, standards). Safe default: generic schedule
  engine; thresholds configured, not hardcoded.
- **OQ-S7 Clinical-AI red lines** (anything resembling diagnosis/treatment advice is OUT until licensed review).
  Safe default: operational summaries only, with disclaimer + evidence links.

## OPEN — business/product (discovery round 2, 2026-10-19; Group 2 assumptions unless marked Group 3)

> Owner answers 2026-10-19 (recorded after commit 897258e; roadmap adjusted — branch transfers are
> Phase-1 scope, not deferred): B01 → **multi-branch network from day one** (planning/transfer depth
> is M04/M06/M11 entry criteria, not a later phase) · B02 → **minimal starter catalog** (framework generic,
> clinics configure) · B04 → **manual explicit cost split** (no inference) · B03 → UNANSWERED, safe
> defaults hold (soft-warn + hold-as-credit) until finance policy arrives.

- **OQ-B01 [Group 3] First-customer profile: single lab or multi-branch network?**
  Decides planning depth (M11), branch transfer flows, capacity model. Options: single-lab-first
  (simpler, risk of rework for networks) vs network-ready-first (heavier M04/M11). Rec: single-lab-first
  with branch-safe schema ( tenant+branch sub-scope already exists).
- **OQ-B02 [Group 3] Prescription option sets: which work types/materials/shade systems must v1 support?**
  Decides catalog schemas + intake validation + QC criteria. Cannot be guessed — needs the lab's real
  price list + 20 sample prescriptions. Rec: start from lab's list; framework stays generic.
- **OQ-B03 [Group 3] Commercial policy: credit limits, ship-before-bill, overpayment, dunning?**
  Decides finance guards (M15) + planning gates. Rec: soft-warn defaults, hard blocks configurable.
- **OQ-B04 [Group 3] Remake/warranty policy: windows, splits, fault evidence?**
  Decides P11 + cost postings. Rec: explicit manual split, no inference, policy table per lab.
- **OQ-B05 [Group 2] Deployment target for first production: on-prem Windows/SQL2019 vs cloud?**
  Assumed on-prem (current host); affects backup/observability/secrets. Rec: confirm before M16/M23 spend.
- **OQ-B06 [Group 2] Notification channels for v1: in-app only, or email/SMS from day one?**
  Assumed in-app + email; SMS is cost/regulatory surface. Rec: adapters ready, email first.
- **OQ-B07 [Group 2] Shift/overtime model: does planning need overtime costing?**
  Assumed capacity flags without cost math. Rec: flags now, costing later with time data.

## OQ log
| ID | Raised | Status | Resolved by |
|---|---|---|---|
| C-1…C-6 | M00 | CONFIRMED (owner) | owner 2026-10-19 |
| OQ-01…OQ-08 | M01 | OPEN, defaults [P] | → M02 ADRs |
| OQ-S1…S7 | M01 | OPEN, specialist-gated | → slice owners before build |
| OQ-B01…B04 | Discovery-2 | B01/B02/B04 RESOLVED by owner 2026-10-19 (network-first; minimal catalog; manual split); B03 OPEN | → M04/M05/M11/M15 entry criteria |
| OQ-B05…B07 | Discovery-2 | OPEN, Group 2 (assumed, adaptable) | → M16/M17/M23 checkpoints |
