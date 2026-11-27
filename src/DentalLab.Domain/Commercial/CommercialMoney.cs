// Feature 42 commercial money discipline. Pure, dependency-free pricing math
// shared as the domain's executable statement of the rules the authoritative
// CommercialPricingEngine (Application) implements. Additive only: the engine
// is untouched; these helpers let unit tests pin the formulas without I/O.
// Decimal only; Round4 = AwayFromZero; clamping at zero (never negative money).

using DentalLab.Domain.Finance;

namespace DentalLab.Domain.Commercial;

public static class CommercialMoney
{
    public static decimal Round4(decimal value) => FinanceMoney.Round4(value);

    public static decimal ClampNonNegative(decimal value) => Math.Max(0m, value);

    /// <summary>Percentage rule adjustment on the running unit price
    /// (engine §ApplyRules): unit + unit * value / 100, clamped at zero.</summary>
    public static decimal ApplyPercentageRule(decimal unit, decimal percentValue) =>
        ClampNonNegative(unit + unit * percentValue / 100m);

    /// <summary>Fixed-amount rule adjustment on the running unit price,
    /// clamped at zero.</summary>
    public static decimal ApplyFixedRule(decimal unit, decimal fixedValue) =>
        ClampNonNegative(unit + fixedValue);

    /// <summary>Single discount reduction against the remaining base
    /// (engine §DiscountAmount): percentage compounds on the remainder, fixed
    /// clamps to the remainder. Never negative, never above the remainder.</summary>
    public static decimal DiscountAmount(string type, decimal value, decimal remaining) =>
        type switch
        {
            DiscountTypes.Percentage => Math.Min(remaining, remaining * value / 100m),
            DiscountTypes.FixedAmount => Math.Min(remaining, value),
            _ => 0m
        };

    /// <summary>Contract percentage discount off the list amount
    /// (engine §ApplyContractDiscount): rounded, capped at the list amount,
    /// zero when the percent is null/non-positive.</summary>
    public static decimal ContractDiscountAmount(decimal listAmount, decimal? discountPercent) =>
        discountPercent is null || discountPercent.Value <= 0m
            ? 0m
            : Round4(Math.Min(listAmount, listAmount * discountPercent.Value / 100m));

    /// <summary>Final line total (engine §Evaluate): rounded, never negative.</summary>
    public static decimal LineTotal(decimal listAmount, decimal discountTotal) =>
        Round4(ClampNonNegative(listAmount - discountTotal));

    /// <summary>List amount for a quoted line: rounded unit × quantity.</summary>
    public static decimal ListAmount(decimal roundedUnit, int quantity) =>
        Round4(roundedUnit * quantity);

    // ── Effective-date windows ──────────────────────────────────────────
    // The engine treats price-rule/discount/negotiation/contract windows as
    // INCLUSIVE on both ends (ValidFrom <= date <= ValidTo), while
    // CommercialRules.Overlaps is HALF-OPEN (ValidTo exclusive). The inclusive
    // helpers below are the canonical domain statement: two windows that
    // touch at an endpoint both claim that date, so they overlap. Resolution
    // code that uses Overlaps() for supersede/activation checks must treat a
    // touching endpoint as an overlap (or normalize one side first).

    /// <summary>Inclusive containment: ValidFrom <= date <= ValidTo.</summary>
    public static bool CoversInclusive(DateOnly from, DateOnly to, DateOnly date) =>
        from <= date && date <= to;

    /// <summary>Inclusive overlap with open-ended (null = unbounded) ends:
    /// touching endpoints overlap because both windows claim the shared date.</summary>
    public static bool OverlapsInclusive(DateOnly aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var aEnd = aTo ?? DateOnly.MaxValue;
        var bEnd = bTo ?? DateOnly.MaxValue;
        return aFrom <= bEnd && bFrom <= aEnd;
    }

    // ── Percentage bounds shared by validation ──────────────────────────

    public static bool IsValidPercentage(decimal value) => value > 0m && value <= 100m;

    /// <summary>Discount stacking policy selector (engine §ApplyDiscounts):
    /// with any "None" eligible, only the single best reduction applies;
    /// with only "All" eligible, every discount applies sequentially on the
    /// running remainder; with a restrictive ("None"/"BestOnly") discount
    /// present alongside "All" ones, the larger of (single best) vs (All-stack)
    /// wins, ties preferring the single best.</summary>
    public static decimal StackedTotal(
        IReadOnlyList<(string Stacking, string Type, decimal Value)> eligible,
        decimal baseAmount)
    {
        if (eligible.Count == 0) return 0m;
        decimal Single((string Stacking, string Type, decimal Value) d) =>
            DiscountAmount(d.Type, d.Value, baseAmount);

        if (eligible.Any(d => d.Stacking == DiscountStacking.None))
            return Round4(eligible.Max(Single));

        var allStack = eligible.Where(d => d.Stacking == DiscountStacking.All).ToList();
        decimal running = baseAmount, allTotal = 0m;
        foreach (var d in allStack)
        {
            var amount = DiscountAmount(d.Type, d.Value, running);
            allTotal += amount;
            running -= amount;
        }

        if (eligible.All(d => d.Stacking == DiscountStacking.All))
            return Round4(allTotal);

        var best = eligible.Max(Single);
        return Round4(Math.Max(best, allTotal));
    }
}
