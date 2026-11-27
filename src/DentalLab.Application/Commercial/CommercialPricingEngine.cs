// Feature 42: the single authoritative commercial pricing engine.
// Pure and deterministic: same inputs → same outputs. Decimal arithmetic only;
// rounding is 4 decimal places (MidpointRounding.AwayFromZero) matching
// decimal(19,4). The engine never persists anything and never reads stores —
// the service assembles a fully resolved CommercialContext, so ordering can
// never depend on database retrieval order.

using DentalLab.Domain.Commercial;

namespace DentalLab.Application.Commercial;

/// <summary>One human-readable step of the calculation. Excluded rules/discounts
/// are included with <see cref="Excluded"/> = true so authorized users see why
/// a configuration did NOT apply (never exposed to unauthorized callers — the
/// API only returns this shape behind pricing.read).</summary>
public sealed record PricingStep(
    string Kind,
    string Label,
    decimal? Before,
    decimal? After,
    string? SourceId,
    string Detail,
    bool Excluded = false);

public sealed record CommercialQuote(
    Guid ItemId,
    string ItemCode,
    string Currency,
    int Quantity,
    decimal UnitPrice,
    decimal ListAmount,
    decimal DiscountTotal,
    decimal LineTotal,
    string Source,
    string? SourceId,
    DateOnly EffectiveDate,
    DateTimeOffset CalculatedAtUtc,
    IReadOnlyList<PricingStep> Breakdown);

/// <summary>Fully resolved evaluation context. Precedence is expressed by the
/// service choosing exactly one winning unit-price source; the engine applies
/// the documented chain in order and never re-selects sources.</summary>
public sealed record CommercialContext(
    Guid ItemId,
    string ItemCode,
    string ItemCategory,
    decimal BasePrice,
    string Currency,
    DateOnly EffectiveDate,
    Guid? ClinicId,
    int Quantity,
    decimal? NegotiatedUnitPrice,
    string? NegotiationId,
    decimal? ContractUnitPrice,
    decimal? ContractDiscountPercent,
    string? ContractId,
    decimal? OrgListUnitPrice,
    string? OrgListId,
    decimal? ClinicOverrideUnitPrice,
    decimal? CoveringListUnitPrice,
    string? CoveringListId,
    IReadOnlyList<PriceRule> Rules,
    IReadOnlyList<Discount> Discounts);

public static class CommercialPricingEngine
{
    /// <summary>Documented precedence (1 → 7, first match wins for the base unit
    /// price): approved+active negotiated price → active contract line → org
    /// price-list assignment → clinic override (legacy) → covering price list
    /// (legacy) → eligible pricing rules (priority order, layered on the base) →
    /// eligible discounts (stacking policy) → base price fallback. Rules never
    /// override a negotiated/contract/list price; they adjust the chosen base.</summary>
    public static CommercialQuote Evaluate(CommercialContext ctx, DateTimeOffset calculatedAtUtc)
    {
        var steps = new List<PricingStep>();
        (decimal unit, string source, string? sourceId) = ResolveBase(ctx, steps);

        unit = ApplyRules(ctx, unit, steps);

        var roundedUnit = Round4(unit);
        if (roundedUnit != unit)
            steps.Add(new PricingStep("round", "Round unit price to 4 decimals", unit, roundedUnit, null,
                $"{unit:0.####} → {roundedUnit:0.####}"));
        unit = roundedUnit;

        var listAmount = Round4(unit * ctx.Quantity);
        var contractDiscount = ApplyContractDiscount(ctx, listAmount, steps);
        var discountTotal = ApplyDiscounts(ctx, listAmount - contractDiscount, steps);

        var lineTotal = Round4(Math.Max(0m, listAmount - contractDiscount - discountTotal));
        steps.Add(new PricingStep("total", "Line total", listAmount, lineTotal, null,
            $"{listAmount:0.####} − {contractDiscount + discountTotal:0.####} = {lineTotal:0.####}"));

        return new CommercialQuote(
            ctx.ItemId, ctx.ItemCode, ctx.Currency, ctx.Quantity,
            unit, listAmount, contractDiscount + discountTotal, lineTotal,
            source, sourceId, ctx.EffectiveDate, calculatedAtUtc, steps);
    }

    private static (decimal Unit, string Source, string? SourceId) ResolveBase(
        CommercialContext ctx, List<PricingStep> steps)
    {
        if (ctx.NegotiatedUnitPrice is not null)
        {
            steps.Add(new PricingStep("base", "Negotiated price (approved, active window)", null,
                ctx.NegotiatedUnitPrice.Value, ctx.NegotiationId, "Precedence 1"));
            return (ctx.NegotiatedUnitPrice.Value, "negotiated-price", ctx.NegotiationId);
        }
        if (ctx.ContractUnitPrice is not null)
        {
            steps.Add(new PricingStep("base", "Contract line price (active contract)", null,
                ctx.ContractUnitPrice.Value, ctx.ContractId, "Precedence 2"));
            return (ctx.ContractUnitPrice.Value, "contract", ctx.ContractId);
        }
        if (ctx.ContractId is not null)
        {
            // Contract line with discount-only terms: base comes from lower precedence.
            steps.Add(new PricingStep("base", "Contract governs (discount-only terms); continuing",
                null, null, ctx.ContractId, "Precedence 2 → next source supplies the unit price"));
        }
        if (ctx.OrgListUnitPrice is not null)
        {
            steps.Add(new PricingStep("base", "Organization price-list assignment", null,
                ctx.OrgListUnitPrice.Value, ctx.OrgListId, "Precedence 3"));
            return (ctx.OrgListUnitPrice.Value, "org-price-list", ctx.OrgListId);
        }
        if (ctx.ClinicOverrideUnitPrice is not null)
        {
            steps.Add(new PricingStep("base", "Clinic override (legacy)", null,
                ctx.ClinicOverrideUnitPrice.Value, null, "Precedence 4"));
            return (ctx.ClinicOverrideUnitPrice.Value, "clinic-override", null);
        }
        if (ctx.CoveringListUnitPrice is not null)
        {
            steps.Add(new PricingStep("base", "Covering price list (legacy)", null,
                ctx.CoveringListUnitPrice.Value, ctx.CoveringListId, "Precedence 5"));
            return (ctx.CoveringListUnitPrice.Value, "price-list", ctx.CoveringListId);
        }
        steps.Add(new PricingStep("base", "Catalog base price", null, ctx.BasePrice, null, "Precedence 7 (fallback)"));
        return (ctx.BasePrice, "base-price", null);
    }

    private static decimal ApplyRules(CommercialContext ctx, decimal unit, List<PricingStep> steps)
    {
        foreach (var rule in ctx.Rules.OrderBy(r => r.Priority).ThenBy(r => r.RuleId))
        {
            if (!IsRuleEligible(rule, ctx))
            {
                steps.Add(new PricingStep("excluded", $"Rule excluded: {rule.Name}", unit, unit, rule.RuleId.ToString(),
                    ExclusionReason(rule, ctx), Excluded: true));
                continue;
            }
            var before = unit;
            unit = rule.Type switch
            {
                PriceRuleTypes.Percentage => unit + unit * rule.Value / 100m,
                PriceRuleTypes.FixedAmount => unit + rule.Value,
                _ => unit
            };
            unit = Math.Max(0m, unit);
            steps.Add(new PricingStep("rule", $"Rule: {rule.Name}", before, unit, rule.RuleId.ToString(),
                $"{rule.Type} {rule.Value:0.####} (priority {rule.Priority}) → {unit:0.####}"));
        }
        return unit;
    }

    private static bool IsRuleEligible(PriceRule rule, CommercialContext ctx) =>
        rule.Status == CommercialStatuses.Active &&
        rule.ValidFrom <= ctx.EffectiveDate && ctx.EffectiveDate <= rule.ValidTo &&
        ScopeMatches(rule.Scope, rule.TargetJson, ctx) &&
        ClinicScopeMatches(rule.ClinicScopeJson, ctx.ClinicId);

    private static string ExclusionReason(PriceRule rule, CommercialContext ctx)
    {
        if (rule.Status != CommercialStatuses.Active) return "status is not Active";
        if (rule.ValidFrom > ctx.EffectiveDate || ctx.EffectiveDate > rule.ValidTo)
            return $"outside validity window {rule.ValidFrom:yyyy-MM-dd}..{rule.ValidTo:yyyy-MM-dd}";
        if (!ScopeMatches(rule.Scope, rule.TargetJson, ctx)) return "scope does not match this service";
        if (!ClinicScopeMatches(rule.ClinicScopeJson, ctx.ClinicId)) return "clinic scope does not match";
        return "unknown";
    }

    private static decimal ApplyContractDiscount(CommercialContext ctx, decimal listAmount, List<PricingStep> steps)
    {
        if (ctx.ContractDiscountPercent is null || ctx.ContractDiscountPercent.Value <= 0m) return 0m;
        var amount = Round4(Math.Min(listAmount, listAmount * ctx.ContractDiscountPercent.Value / 100m));
        steps.Add(new PricingStep("discount", "Contract discount", listAmount, listAmount - amount,
            ctx.ContractId, $"{ctx.ContractDiscountPercent.Value:0.####}% → −{amount:0.####}"));
        return amount;
    }

    private static decimal ApplyDiscounts(CommercialContext ctx, decimal baseAmount, List<PricingStep> steps)
    {
        var eligible = ctx.Discounts
            .Where(d => IsDiscountEligible(d, ctx, baseAmount))
            .ToList();

        foreach (var d in ctx.Discounts.OrderBy(d => d.DiscountId))
        {
            if (!IsDiscountEligible(d, ctx, baseAmount))
                steps.Add(new PricingStep("excluded", $"Discount excluded: {d.Name}", null, null,
                    d.DiscountId.ToString(), DiscountExclusionReason(d, ctx, baseAmount), Excluded: true));
        }

        if (eligible.Count == 0) return 0m;

        // "None" is a veto: if any eligible None discount exists, no stacking.
        var nones = eligible.Where(d => d.Stacking == DiscountStacking.None).ToList();
        if (nones.Count > 0)
        {
            var single = eligible
                .Select(d => (D: d, Amount: DiscountAmount(d, baseAmount)))
                .OrderByDescending(x => x.Amount)
                .ThenByDescending(x => x.D.Value)
                .ThenBy(x => x.D.DiscountId)
                .First();
            steps.Add(DiscountStep(single.D, baseAmount, single.Amount));
            return Round4(single.Amount);
        }

        var allStack = eligible.Where(d => d.Stacking == DiscountStacking.All)
            .OrderBy(d => d.DiscountId).ToList();
        var restrictivePresent = eligible.Any(d => d.Stacking != DiscountStacking.All);

        // Sequential application on the running remainder (percentages never
        // compound on the original amount).
        var stackRuns = new List<(Discount D, decimal Before, decimal Amount)>();
        decimal allTotal = 0m;
        var running = baseAmount;
        foreach (var d in allStack)
        {
            var amount = DiscountAmount(d, running);
            stackRuns.Add((d, running, amount));
            allTotal += amount;
            running -= amount;
        }

        // Single best = largest actual reduction; ties → larger Value, then id.
        var best = eligible
            .Select(d => (D: d, Amount: DiscountAmount(d, baseAmount)))
            .OrderByDescending(x => x.Amount)
            .ThenByDescending(x => x.D.Value)
            .ThenBy(x => x.D.DiscountId)
            .First();

        // Deterministic stacking policy:
        //  - only "All" discounts eligible → apply every one, ascending id.
        //  - any "None"/"BestOnly" present → pick the option with the larger
        //    reduction (single best vs. the All-stack); ties prefer the single best.
        if (!restrictivePresent)
        {
            foreach (var run in stackRuns)
                steps.Add(DiscountStep(run.D, run.Before, run.Amount));
            return Round4(allTotal);
        }

        if (best.Amount >= allTotal)
        {
            steps.Add(DiscountStep(best.D, baseAmount, best.Amount));
            return Round4(best.Amount);
        }
        foreach (var run in stackRuns)
            steps.Add(DiscountStep(run.D, run.Before, run.Amount));
        return Round4(allTotal);
    }

    private static PricingStep DiscountStep(Discount d, decimal before, decimal amount) =>
        new("discount", $"Discount: {d.Name}", before, before - amount, d.DiscountId.ToString(),
            $"{d.Type} {d.Value:0.####} (stacking {d.Stacking}) → −{amount:0.####}");

    private static decimal DiscountAmount(Discount d, decimal remaining) =>
        d.Type switch
        {
            DiscountTypes.Percentage => Math.Min(remaining, remaining * d.Value / 100m),
            DiscountTypes.FixedAmount => Math.Min(remaining, d.Value),
            _ => 0m
        };

    private static bool IsDiscountEligible(Discount d, CommercialContext ctx, decimal baseAmount) =>
        d.Status == CommercialStatuses.Active &&
        d.ValidFrom <= ctx.EffectiveDate && ctx.EffectiveDate <= d.ValidTo &&
        ctx.Quantity >= d.MinQuantity &&
        baseAmount >= d.MinAmount &&
        JsonScopeMatches(d.ItemScopeJson, ctx.ItemId.ToString()) &&
        JsonScopeMatches(d.CategoryScopeJson, ctx.ItemCategory) &&
        ClinicScopeMatches(d.ClinicScopeJson, ctx.ClinicId);

    private static string DiscountExclusionReason(Discount d, CommercialContext ctx, decimal baseAmount)
    {
        if (d.Status != CommercialStatuses.Active) return "status is not Active";
        if (d.ValidFrom > ctx.EffectiveDate || ctx.EffectiveDate > d.ValidTo)
            return $"outside validity window {d.ValidFrom:yyyy-MM-dd}..{d.ValidTo:yyyy-MM-dd}";
        if (ctx.Quantity < d.MinQuantity) return $"quantity {ctx.Quantity} below minimum {d.MinQuantity}";
        if (baseAmount < d.MinAmount) return $"amount {baseAmount:0.####} below minimum {d.MinAmount:0.####}";
        if (!JsonScopeMatches(d.ItemScopeJson, ctx.ItemId.ToString())) return "service scope does not match";
        if (!JsonScopeMatches(d.CategoryScopeJson, ctx.ItemCategory)) return "category scope does not match";
        if (!ClinicScopeMatches(d.ClinicScopeJson, ctx.ClinicId)) return "clinic scope does not match";
        return "unknown";
    }

    private static bool ScopeMatches(string scope, string targetJson, CommercialContext ctx) =>
        scope switch
        {
            PriceRuleScopes.All => true,
            PriceRuleScopes.Service => JsonScopeMatches(targetJson, ctx.ItemId.ToString()),
            PriceRuleScopes.Category => JsonScopeMatches(targetJson, ctx.ItemCategory),
            _ => false
        };

    private static bool ClinicScopeMatches(string clinicScopeJson, Guid? clinicId)
    {
        if (clinicId is Guid id) return JsonScopeMatches(clinicScopeJson, id.ToString());
        // An evaluation without a clinic must not satisfy a clinic-restricted
        // discount: only an unrestricted scope ("all"/empty) may apply.
        if (string.IsNullOrWhiteSpace(clinicScopeJson)) return true;
        try
        {
            var ids = System.Text.Json.JsonSerializer.Deserialize<List<string>>(clinicScopeJson);
            return ids is null || ids.Count == 0;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    /// <summary>Scope JSON is a string array of ids/categories; empty array = "all".</summary>
    private static bool JsonScopeMatches(string json, string value)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            var ids = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json);
            return ids is null || ids.Count == 0 || ids.Contains(value, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return false; // malformed scope is never silently permissive
        }
    }

    public static decimal Round4(decimal value) =>
        decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}
