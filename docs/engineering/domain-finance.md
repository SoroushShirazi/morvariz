# Domain finance: money rules catalog

Ownership: `src/DentalLab.Domain/Finance` (`FinanceMoney.cs`) +
`src/DentalLab.Domain/Commercial` (`CommercialMoney.cs`).
Executable pins: `tests/DentalLab.UnitTests/FinanceDomainTests.cs`
(40 tests) + existing `CommercialPricingEngineTests.cs`.
Authoritative calculator stays `CommercialPricingEngine` (Application);
the domain files restate the same formulas so drift fails tests.
No behavior was changed — the domain helpers are additive; services are untouched.

## 1. Audit findings (money path)

| # | Check | Result |
|---|-------|--------|
| A1 | `float`/`double` in the money path | **PASS.** Every money property in `Finance` + `Commercial` domain types (`UnitPrice`, `LineTotal`, `Subtotal`, `DiscountAmount`, `Total`, `Amount`, `Value`, `MinAmount`, `Threshold`, `DiscountPercent`, `Old/NewPrice`) is `decimal`/`decimal?`. `double` in the repo is confined to forecasting statistics, studio measurements, and scheduling minute deltas — never money. Storage is `decimal(19,4)` everywhere (`DiscountPercent` is `decimal(7,4)`). A reflection test fails the build if a floating-point money member is ever added. |
| A2 | Rounding mode + timing | **AwayFromZero, 4 places, per-line.** Engine: round unit → `listAmount = Round4(unit × qty)` → round each discount leg → `lineTotal = Round4(max(0, list − discounts))`. Invoice creation relies on implicit exactness (snapshot ≤ 4dp × int qty, discount scale-checked) rather than an explicit `Round4` — safe today, flagged as R3 below. |
| A3 | Tax / discount order | **No tax step exists** — catalog prices are tax-inclusive; neither the engine nor invoicing adds tax. Order: base price → pricing rules (priority, sequential) → contract % → discounts (stacking policy) → clamp at 0. Percentages compound on the *remainder*, never the original amount. |
| A4 | Negative / zero quantities | Engine clamps negative results to 0 silently; `ResolveContext` rejects qty < 1 but the engine itself has no guard. **Closed at domain level** (`CheckLine` rejects qty < 1, negative prices). |
| A5 | Over-payment | Service rejects `amount > balance`. **Closed at domain level** (`CheckPayment`: positive, on-scale, ≤ balance; never silently credited). |
| A6 | Price effective-date overlaps | **HOLE FOUND (documented, canonical helper added).** Resolution matches windows *inclusively* (`ValidFrom <= date <= ValidTo`) for rules, discounts, negotiations, and contracts — but `CommercialRules.Overlaps` is *half-open* (end exclusive). Two windows touching at an endpoint (`[Jan 1, Jan 31]` + `[Jan 31, Feb 28]`) **both claim Jan 31** while `Overlaps` reports *no* overlap, so the negotiation-supersede and contract/price-list activation overlap checks do not fire for that pair. `CommercialMoney.OverlapsInclusive` is the canonical closed check; overlap-validation call sites should adopt it (service change, out of scope for this workstream). |
| A7 | Currency | Single invoice currency, `Trim().ToUpperInvariant()` normalized, `^[A-Z]{3}$`, zero-decimal codes (JPY, KRW, …) restricted to whole units. Mixed-currency lines rejected (no FX). Payment inherits the invoice currency. |

## 2. Money rules catalog (rule, formula, rounding point, test)

All formulas use `Round4(x) = decimal.Round(x, 4, AwayFromZero)`; `clamp(x) = max(0, x)`.

| Rule | Formula | Rounding point | Test |
|------|---------|----------------|------|
| R1 Unit rule (percentage) | `unit ← clamp(unit + unit·v/100)` per rule, priority then id order | none between rules; unit rounded once after all rules | `Rules_apply_in_priority_then_id_order`, domain `ApplyPercentageRule` |
| R2 Unit rule (fixed) | `unit ← clamp(unit + v)` | same as R1 | `Fixed_rules_add_and_never_go_negative` |
| R3 List amount | `list = Round4(Round4(unit) × qty)` | **unit rounded BEFORE multiply (per-line timing)** | `Engine_rounds_unit_before_multiplying_by_quantity` (10.00005 → 10.0001 × 3 = 30.0003) |
| R4 Contract discount | `cd = Round4(min(list, list·pct/100))`, 0 when pct ≤ 0/null | rounded at leg | `Contract_discount_percent_applies_before_other_discounts` (100 → 90 → 81) |
| R5 Single discount leg | percentage: `min(rem, rem·v/100)`; fixed: `min(rem, v)`; unknown type → 0 | each All-leg rounded via running remainder; best-single rounded once | `Fixed_discount_clamps_to_remaining_amount`, `All_stacking_applies_every_discount_sequentially` (100 → 90 → 81, never 80) |
| R6 Stacking | any `None` eligible → best single only; only `All` → sequential on remainder; restrictive + `All` → `max(best, allStack)`, ties → best | `Round4` of the chosen reduction | `None_stacking_applies_only_the_best_single_discount`, `Restrictive_discount_chooses_the_larger…`, domain `Stacking_policy_prefers_best_single_on_ties` |
| R7 Line total | `total = Round4(clamp(list − cd − dt))`; invariant `0 ≤ total ≤ list`, `total = Round4(list − discountTotal)` on engine fields | final | fuzz `Engine_quote_fields_are_internally_consistent`, `Discount_stacking_matches_engine_for_odd_rates` (7.5%, 13%, 2.375% cross-check domain vs engine, 100 cases) |
| R8 Invoice consistency | `subtotal = Σ lineTotals`, `total = subtotal − discount`, `0 ≤ discount ≤ subtotal` | exact (inputs already ≤ 4dp) | fuzz `Invoice_total_always_equals_line_sum_minus_discount_fuzz` (300 cases) |
| R9 Payment | `amount > 0`, scale ≤ 4, minor-units respected, `amount ≤ balance = total − paid` | rejected, never rounded into validity | `Payment_above_balance_is_rejected`, `Non_positive_or_overscale_payments_are_rejected` |
| R10 Lifecycle | issue only from `Draft` (second issue impossible); pay only on `Issued`/`PartiallyPaid`; cancel blocked when `Paid`/`Cancelled`/any paid rows | n/a (state, not arithmetic) | `Only_drafts_can_be_issued`, `Issue_twice_lifecycle_is_rejected`, `Status_after_payment_derives_paid_vs_partial`, `Cancel_guards_terminal_and_paid_states` |
| R11 Currency | normalize → `^[A-Z]{3}$` → scale ≤ 4 → zero-decimal whole-units | sub-tick values rejected, never rounded | `Currency_normalizes_to_upper_invariant`, `Invalid_currency_codes_are_rejected`, `Zero_decimal_currencies_take_whole_units_only` |
| R12 Windows | containment inclusive; overlap canonical = inclusive (`OverlapsInclusive`); half-open `Overlaps` kept for history intervals only | n/a | `Inclusive_windows_cover_both_endpoints`, `Touching_windows_overlap_inclusively_half_open_says_otherwise` |

## 3. Bugs fixed / holes closed

1. **No domain-owned money invariants** — every rule lived in Application services with no unit-pinnable domain statement. Added `FinanceMoney` (invoice/payment/currency/lifecycle) and `CommercialMoney` (pricing math, windows, stacking) as pure helpers; zero service behavior change.
2. **Silent negative clamping** — engine `max(0, …)` could mask negative qty/price inputs. Domain `CheckLine` rejects them loudly.
3. **Inclusive/half-open window mismatch (A6)** — documented with a failing-system test (`OverlapsInclusive` true vs `Overlaps` false on touching endpoints) and a canonical helper; service call-site migration is follow-up work outside this workstream's file ownership.
4. **Float regression risk** — no compile-time barrier existed. Added a reflection test scanning all Finance/Commercial domain properties that fails on any `float`/`double` money member.

## 4. Verify

```
dotnet test tests/DentalLab.UnitTests --filter "FullyQualifiedName~FinanceDomain"
# Passed! - Failed: 0, Passed: 40, Skipped: 0
dotnet test tests/DentalLab.UnitTests   # full suite green (see commit message trailer)
```
