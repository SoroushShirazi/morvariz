# Feature 42 — Pricing Engine

`src/DentalLab.Application/Commercial/CommercialPricingEngine.cs` is the single authoritative calculation. It is pure and deterministic: same `CommercialContext` → same `CommercialQuote`. No store access, no time reads other than the caller-supplied timestamp, decimal arithmetic only.

## Precedence (documented, first match wins for the base unit price)

1. Approved + active **negotiated price** (window covers the effective date; latest by ValidFrom, CreatedAtUtc, id).
2. Active **contract line** with a unit price (contract currency must match the item).
3. **Org price-list assignment** covering the date for the clinic.
4. Legacy **clinic override**.
5. Legacy **covering price list** (first by ValidFrom with an item row).
6. **Catalog base price** fallback.

Conflicts are never resolved arbitrarily: multiple active contracts or multiple covering assignments for the same clinic/date return a 409 conflict.

## Calculation sequence

1. Resolve the base unit price (above).
2. Apply eligible **rules** in `Priority` ascending, id ascending: Percentage → `unit × (1 + v/100)`; FixedAmount → `unit + v`; result clamped ≥ 0.
3. Round the unit price to 4 decimals (`MidpointRounding.AwayFromZero`).
4. `ListAmount = round4(unit × quantity)`.
5. Contract discount % (if set) applies first.
6. Apply eligible **discounts** on the remainder per stacking policy.
7. `LineTotal = round4(max(0, ListAmount − contractDiscount − discountTotal))`.

## Discount stacking (deterministic)

- Eligible = Active + window + scopes + `quantity ≥ MinQuantity` + `ListAmount ≥ MinAmount`.
- All eligible discounts have `Stacking = All` → apply every one, ascending id, on the running remainder.
- Any `None`/`BestOnly` present → pick the option with the larger reduction: single best (largest amount; ties → larger Value, then id) vs the All-stack; ties prefer the single best.

Discounts never compound on the original amount and never drive the line below zero.

## Explainability

Every quote carries a `Breakdown` of `PricingStep`s (kind ∈ base/rule/discount/round/total/excluded) with before/after values, source ids and human-readable details. Excluded rules and discounts are listed with their exclusion reason. The API returns the breakdown only behind `pricing.read` (staff), never to portal users.

## Simulation

`SimulateAsync` substitutes proposed values (unit price, discount %, rule adjustment) into the resolved context and evaluates without persisting anything. Responses are marked `isSimulation: true`.

## Determinism & precision

Explicit ordering everywhere (priority → id, ValidFrom → CreatedAtUtc → id). All money paths use `decimal`; rounding is `Round4` (4 decimals, AwayFromZero) matching `decimal(19,4)`. Unit tests pin precedence, tie-breaks, stacking, clamping and rounding (`CommercialPricingEngineTests`, 39 tests).
