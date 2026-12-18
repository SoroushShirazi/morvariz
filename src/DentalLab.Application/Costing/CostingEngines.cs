// Module 09: dependency-free costing engines. All monetary arithmetic uses
// decimal with explicit rounding. Engines never read stores and never invent
// rates: missing inputs are returned as explicit missing/provisional results.

using System.Text.Json;
using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing;

public static class CostingMath
{
    public static decimal Round4(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
    public static decimal Round6(decimal value) => decimal.Round(value, 6, MidpointRounding.AwayFromZero);
    public static decimal Round10(decimal value) => decimal.Round(value, 10, MidpointRounding.AwayFromZero);
    public static decimal RoundPercent(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);

    public static decimal? SafePercent(decimal numerator, decimal denominator) =>
        denominator == 0m ? null : RoundPercent(numerator / denominator * 100m);

    public static decimal ClampNonNegative(decimal value) => Math.Max(0m, value);

    public static (bool Valid, decimal? Converted, decimal? Rate, string? Error) ConvertCurrency(
        decimal amount, string fromCurrency, string toCurrency, decimal? rate)
    {
        var from = (fromCurrency ?? string.Empty).Trim().ToUpperInvariant();
        var to = (toCurrency ?? string.Empty).Trim().ToUpperInvariant();
        if (from != to && (rate is null || rate <= 0m))
            return (false, null, null, $"No approved exchange rate from {from} to {to} is available.");
        var effectiveRate = from == to ? 1m : Round10(rate!.Value);
        var converted = Round4(amount * effectiveRate);
        return (true, converted, effectiveRate, null);
    }

    /// <summary>Allocates a pool proportionally to non-negative weights, rounded to
    /// four decimals with the rounding remainder assigned to the last positive
    /// weight so the shares always reconcile exactly to the pool.</summary>
    public static (bool Valid, string? Error, IReadOnlyList<decimal> Shares) AllocateProRata(
        decimal pool, IReadOnlyList<decimal> weights)
    {
        if (weights is null || weights.Count == 0) return (false, "At least one allocation target is required.", []);
        if (weights.Any(w => w < 0m)) return (false, "Allocation weights cannot be negative.", []);
        var total = weights.Sum();
        if (total <= 0m) return (false, "At least one allocation weight must be positive.", []);
        var shares = new decimal[weights.Count];
        var allocated = 0m;
        var lastPositive = -1;
        for (var i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0m) { shares[i] = 0m; continue; }
            lastPositive = i;
            shares[i] = Round4(pool * weights[i] / total);
            allocated += shares[i];
        }
        if (lastPositive >= 0)
        {
            var diff = Round4(pool) - allocated;
            if (diff != 0m) shares[lastPositive] = Round4(shares[lastPositive] + diff);
        }
        return (true, null, shares);
    }

    public static decimal LaborOrEquipmentCost(decimal minutes, decimal rate, string rateUnit)
    {
        if (minutes <= 0m || rate <= 0m) return 0m;
        var divisor = string.Equals(rateUnit, CostRateUnits.Minute, StringComparison.OrdinalIgnoreCase) ? 1m : 60m;
        return Round4(minutes / divisor * rate);
    }
}

public sealed record EstimateLineInput(
    Guid CostCategoryId,
    string CategoryCode,
    string Classification,
    string Kind,
    string Description,
    string SourceType,
    Guid? SourceRecordId,
    Guid? ItemId,
    Guid? CaseLineId,
    decimal Quantity,
    string Unit,
    decimal? UnitRate,
    string RateSource,
    string? AssumptionNote);

public sealed record EstimateLineCalculation(
    EstimateLineInput Input,
    decimal Amount,
    bool MissingRate,
    string? MissingReason);

public sealed record EstimateCalculationResult(
    string Completeness,
    decimal TotalDirect,
    decimal TotalIndirect,
    decimal TotalCost,
    decimal TotalMaterial,
    decimal TotalConsumables,
    decimal TotalLabor,
    decimal TotalEquipment,
    decimal TotalExternalServices,
    decimal TotalRework,
    decimal TotalScrap,
    decimal TotalPackagingDelivery,
    decimal TotalOverhead,
    IReadOnlyList<string> MissingInputs,
    IReadOnlyList<EstimateLineCalculation> Lines);

public static class CostEstimateCalculator
{
    public static EstimateCalculationResult Calculate(IReadOnlyList<EstimateLineInput> inputs)
    {
        var lines = new List<EstimateLineCalculation>();
        var missing = new List<string>();
        decimal direct = 0m, indirect = 0m, material = 0m, consumables = 0m, labor = 0m, equipment = 0m,
            external = 0m, rework = 0m, scrap = 0m, packaging = 0m, overhead = 0m;
        var hasPriced = false;
        var hasAssumption = false;
        foreach (var input in inputs ?? [])
        {
            string? reason = null;
            if (input.Quantity <= 0m) reason = $"{input.Description}: quantity must be positive.";
            else if (input.UnitRate is null or <= 0m) reason = $"{input.Description}: unit rate is missing (no rate was invented).";
            var missingRate = reason is not null;
            var amount = missingRate ? 0m : CostingMath.Round4(input.Quantity * input.UnitRate!.Value);
            if (missingRate)
            {
                missing.Add(reason!);
            }
            else
            {
                hasPriced = true;
                if (string.Equals(input.Classification, CostClassifications.Indirect, StringComparison.OrdinalIgnoreCase))
                    indirect += amount;
                else
                    direct += amount;
                switch (input.Kind)
                {
                    case CostCategoryKinds.Material: material += amount; break;
                    case CostCategoryKinds.Consumables: consumables += amount; break;
                    case CostCategoryKinds.DirectLabor: labor += amount; break;
                    case CostCategoryKinds.EquipmentUsage: equipment += amount; break;
                    case CostCategoryKinds.ExternalServices: external += amount; break;
                    case CostCategoryKinds.Rework: rework += amount; break;
                    case CostCategoryKinds.Scrap: scrap += amount; break;
                    case CostCategoryKinds.PackagingDelivery: packaging += amount; break;
                    case CostCategoryKinds.Overhead: overhead += amount; break;
                }
            }
            if (string.Equals(input.RateSource, EstimateRateSources.ManualAssumption, StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(input.AssumptionNote))
                hasAssumption = true;
            lines.Add(new EstimateLineCalculation(input, amount, missingRate, reason));
        }

        var completeness = inputs is null || inputs.Count == 0 || !hasPriced
            ? EstimateCompleteness.NotCalculable
            : missing.Count > 0
                ? EstimateCompleteness.PartiallyEstimated
                : hasAssumption
                    ? EstimateCompleteness.EstimatedWithAssumptions
                    : EstimateCompleteness.Complete;
        if (inputs is null || inputs.Count == 0) missing.Add("No cost components were provided.");
        var totalDirect = CostingMath.Round4(direct);
        var totalIndirect = CostingMath.Round4(indirect);
        return new EstimateCalculationResult(
            completeness, totalDirect, totalIndirect, CostingMath.Round4(totalDirect + totalIndirect),
            CostingMath.Round4(material), CostingMath.Round4(consumables), CostingMath.Round4(labor),
            CostingMath.Round4(equipment), CostingMath.Round4(external), CostingMath.Round4(rework),
            CostingMath.Round4(scrap), CostingMath.Round4(packaging), CostingMath.Round4(overhead),
            missing, lines);
    }
}

public sealed record OverheadBasisInput(
    Guid CaseId,
    Guid? TaskId,
    decimal LaborHours,
    decimal MachineHours,
    decimal DirectCost,
    decimal ProductionVolume,
    decimal ProductionOperations);

public sealed record OverheadShare(Guid CaseId, Guid? TaskId, decimal BasisValue, decimal Amount, string Detail);

public sealed record OverheadAllocationResult(
    bool Valid, string? Error, decimal TotalPool, decimal BasisTotal, string BasisDescription,
    IReadOnlyList<OverheadShare> Shares);

public static class OverheadAllocationEngine
{
    private static bool TryFormula(string? json, out decimal fixedAmount, out decimal perUnitAmount,
        out Dictionary<string, decimal> weights, out string? error)
    {
        fixedAmount = 0m; perUnitAmount = 0m; weights = new(StringComparer.OrdinalIgnoreCase); error = null;
        if (string.IsNullOrWhiteSpace(json)) { error = "Declarative formula configuration is required."; return false; }
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { error = "Formula must be an object."; return false; }
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(p.Name, "fixedAmount", StringComparison.OrdinalIgnoreCase))
                {
                    if (!p.Value.TryGetDecimal(out fixedAmount) || fixedAmount < 0m) { error = "fixedAmount must be non-negative."; return false; }
                }
                else if (string.Equals(p.Name, "perUnitAmount", StringComparison.OrdinalIgnoreCase))
                {
                    if (!p.Value.TryGetDecimal(out perUnitAmount) || perUnitAmount < 0m) { error = "perUnitAmount must be non-negative."; return false; }
                }
                else if (string.Equals(p.Name, "weights", StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind != JsonValueKind.Object) { error = "weights must be an object."; return false; }
                    foreach (var w in p.Value.EnumerateObject())
                    {
                        if (w.Name is not ("laborHours" or "machineHours" or "directCost" or "productionVolume" or "productionOperations"))
                        { error = $"Unknown formula factor '{w.Name}'."; return false; }
                        if (!w.Value.TryGetDecimal(out var weight) || weight < 0m) { error = $"Weight '{w.Name}' must be non-negative."; return false; }
                        weights[w.Name] = weight;
                    }
                }
                else { error = $"Unknown formula field '{p.Name}'."; return false; }
            }
            if (fixedAmount == 0m && perUnitAmount == 0m && weights.Values.All(v => v == 0m))
            { error = "Formula must define at least one positive term or weight."; return false; }
            return true;
        }
        catch (JsonException) { error = "Formula is not valid JSON."; return false; }
    }

    private static decimal Score(OverheadBasisInput b, Dictionary<string, decimal> weights)
    {
        decimal s = 0m;
        if (weights.TryGetValue("laborHours", out var lh)) s += lh * b.LaborHours;
        if (weights.TryGetValue("machineHours", out var mh)) s += mh * b.MachineHours;
        if (weights.TryGetValue("directCost", out var dc)) s += dc * b.DirectCost;
        if (weights.TryGetValue("productionVolume", out var pv)) s += pv * b.ProductionVolume;
        if (weights.TryGetValue("productionOperations", out var po)) s += po * b.ProductionOperations;
        return CostingMath.Round6(s);
    }

    public static OverheadAllocationResult Allocate(
        string method, decimal? rate, decimal? sourcePool, string? formulaJson, IReadOnlyList<OverheadBasisInput> inputs)
    {
        if (inputs is null || inputs.Count == 0)
            return new(false, "At least one eligible job is required.", 0m, 0m, string.Empty, []);
        if (inputs.Any(i => i.CaseId == Guid.Empty) || inputs.Select(i => i.CaseId).Distinct().Count() != inputs.Count)
            return new(false, "Each eligible job must have a unique case id.", 0m, 0m, string.Empty, []);
        if (!CostAllocationMethods.OverheadMethods.Contains(method, StringComparer.Ordinal))
            return new(false, $"Unknown overhead allocation method '{method}'.", 0m, 0m, string.Empty, []);
        if (sourcePool is <= 0m)
            return new(false, "Source overhead expense amount must be positive when supplied.", 0m, 0m, string.Empty, []);

        var bases = new List<(OverheadBasisInput Input, decimal Weight, string Detail)>();
        switch (method)
        {
            case CostAllocationMethods.LaborHours:
                bases.AddRange(inputs.Select(i => (i, i.LaborHours, $"approved labor hours={i.LaborHours:0.####}")));
                break;
            case CostAllocationMethods.MachineHours:
                bases.AddRange(inputs.Select(i => (i, i.MachineHours, $"approved machine hours={i.MachineHours:0.####}")));
                break;
            case CostAllocationMethods.DirectCost:
                bases.AddRange(inputs.Select(i => (i, i.DirectCost, $"verified direct cost={i.DirectCost:0.####}")));
                break;
            case CostAllocationMethods.ProductionVolume:
                bases.AddRange(inputs.Select(i => (i, i.ProductionVolume, $"production volume={i.ProductionVolume:0.####}")));
                break;
            case CostAllocationMethods.ProductionOperations:
                bases.AddRange(inputs.Select(i => (i, i.ProductionOperations, $"recorded operations={i.ProductionOperations:0.####}")));
                break;
            case CostAllocationMethods.FixedPerJob:
                bases.AddRange(inputs.Select(i => (i, 1m, "one job")));
                break;
            case CostAllocationMethods.DeclarativeFormula:
                if (!TryFormula(formulaJson, out var fixedAmount, out var perUnitAmount, out var weights, out var ferr))
                    return new(false, ferr, 0m, 0m, string.Empty, []);
                bases.AddRange(inputs.Select(i =>
                {
                    var score = Score(i, weights);
                    return (i, score, $"weighted score={score:0.######}; fixed={fixedAmount:0.####}; perUnit={perUnitAmount:0.####}");
                }));
                break;
        }

        if (method == CostAllocationMethods.DeclarativeFormula)
        {
            if (!TryFormula(formulaJson, out var fixedAmount, out var perUnitAmount, out _, out _))
                return new(false, "Formula configuration is invalid.", 0m, 0m, string.Empty, []);
            var eligibleFormula = bases.Where(b => b.Weight > 0m || fixedAmount > 0m || perUnitAmount > 0m).ToList();
            if (eligibleFormula.Count == 0)
                return new(false, "No eligible jobs matched the formula basis.", 0m, 0m, string.Empty, []);
            if (sourcePool.HasValue)
            {
                var pool = CostingMath.Round4(sourcePool.Value);
                var scores = eligibleFormula.Select(b => b.Weight).ToList();
                if (scores.Sum() <= 0m)
                    return new(false, "Total formula weight is zero; cannot allocate the overhead pool.", 0m, 0m, string.Empty, []);
                var alloc = CostingMath.AllocateProRata(pool, scores);
                if (!alloc.Valid) return new(false, alloc.Error, 0m, 0m, string.Empty, []);
                var shares = eligibleFormula.Select((b, idx) =>
                    new OverheadShare(b.Input.CaseId, b.Input.TaskId, b.Weight, alloc.Shares[idx], b.Detail)).ToList();
                return new(true, null, pool, CostingMath.Round6(scores.Sum()), "DeclarativeFormula", shares);
            }
            var computed = eligibleFormula.Select(b =>
                new OverheadShare(b.Input.CaseId, b.Input.TaskId, b.Weight,
                    CostingMath.Round4(fixedAmount + perUnitAmount * b.Weight), b.Detail)).ToList();
            var total = computed.Sum(s => s.Amount);
            if (total <= 0m) return new(false, "Formula produced no positive overhead amount.", 0m, 0m, string.Empty, []);
            return new(true, null, CostingMath.Round4(total), CostingMath.Round6(eligibleFormula.Sum(b => b.Weight)),
                "DeclarativeFormula", computed);
        }

        var eligible = bases.Where(b => b.Weight > 0m).ToList();
        if (eligible.Count == 0)
            return new(false, $"No eligible jobs have a positive {method} basis.", 0m, 0m, string.Empty, []);

        if (sourcePool.HasValue)
        {
            var pool = CostingMath.Round4(sourcePool.Value);
            var weights = eligible.Select(b => b.Weight).ToList();
            var alloc = CostingMath.AllocateProRata(pool, weights);
            if (!alloc.Valid) return new(false, alloc.Error, 0m, 0m, string.Empty, []);
            var totalWeight = CostingMath.Round6(weights.Sum());
            var shares = eligible.Select((b, idx) =>
                new OverheadShare(b.Input.CaseId, b.Input.TaskId, b.Weight, alloc.Shares[idx],
                    $"{b.Detail}; pool={pool:0.####} allocated pro-rata")).ToList();
            return new(true, null, pool, totalWeight, $"{method} (supplied expense pool)", shares);
        }

        if (rate is null or <= 0m)
            return new(false, "An approved rate or an actual source expense amount is required.", 0m, 0m, string.Empty, []);
        if (method == CostAllocationMethods.DirectCost && rate.Value > 100m)
            return new(false, "Direct-cost percentage rate must be between 0 and 100.", 0m, 0m, string.Empty, []);
        var computedShares = new List<OverheadShare>();
        foreach (var b in eligible)
        {
            var amount = method == CostAllocationMethods.DirectCost
                ? CostingMath.Round4(b.Weight * rate.Value / 100m)
                : CostingMath.Round4(b.Weight * rate.Value);
            if (amount <= 0m) continue;
            var label = method switch
            {
                CostAllocationMethods.DirectCost => $"{b.Detail}; {rate.Value:0.####}% of direct cost",
                CostAllocationMethods.LaborHours => $"{b.Detail}; rate {rate.Value:0.####} per labor hour",
                CostAllocationMethods.MachineHours => $"{b.Detail}; rate {rate.Value:0.####} per machine hour",
                CostAllocationMethods.FixedPerJob => $"fixed {rate.Value:0.####} per job",
                _ => $"{b.Detail}; rate {rate.Value:0.####} per unit"
            };
            computedShares.Add(new OverheadShare(b.Input.CaseId, b.Input.TaskId, b.Weight, amount, label));
        }
        if (computedShares.Count == 0)
            return new(false, "Allocation produced no positive overhead amount.", 0m, 0m, string.Empty, []);
        var totalPool = CostingMath.Round4(computedShares.Sum(s => s.Amount));
        return new(true, null, totalPool, CostingMath.Round6(eligible.Sum(b => b.Weight)),
            $"{method} (configured rate {rate.Value:0.####})", computedShares);
    }
}

public sealed record CostVarianceInput(
    bool EstimateAvailable,
    decimal? EstimatedCost,
    string EstimateCurrency,
    bool ActualAvailable,
    decimal? ActualCost,
    string ActualCurrency,
    bool HasProvisionalCosts,
    bool HasUnconvertedCosts,
    bool FinalizationPendingApproval,
    decimal TolerancePercent);

public sealed record CostVarianceResult(
    string Outcome,
    decimal? AbsoluteVariance,
    decimal? PercentageVariance,
    string Explanation);

public static class CostVarianceEngine
{
    public static CostVarianceResult Compare(CostVarianceInput input)
    {
        if (!input.EstimateAvailable || input.EstimatedCost is null)
            return new(CostVarianceOutcomes.MissingEstimate, null, null, "No approved cost estimate is available for comparison.");
        if (!input.ActualAvailable || input.ActualCost is null)
            return new(CostVarianceOutcomes.MissingActualData, null, null, "No verified actual cost is available for comparison.");
        var estCur = (input.EstimateCurrency ?? string.Empty).Trim().ToUpperInvariant();
        var actCur = (input.ActualCurrency ?? string.Empty).Trim().ToUpperInvariant();
        if (estCur != actCur)
            return new(CostVarianceOutcomes.NotComparable, null, null,
                $"Estimate currency {estCur} and actual reporting currency {actCur} differ; convert before comparing.");
        if (input.HasUnconvertedCosts)
            return new(CostVarianceOutcomes.Provisional, null, null,
                "One or more actual cost entries lack a reporting-currency conversion; variance is not meaningful yet.");
        if (input.HasProvisionalCosts)
            return new(CostVarianceOutcomes.Provisional, null, null,
                "One or more actual cost entries remain provisional; variance classification is provisional.");
        if (input.FinalizationPendingApproval)
            return new(CostVarianceOutcomes.PendingFinalization, null, null,
                "Cost finalization is awaiting approval; the final variance is pending.");
        var estimate = input.EstimatedCost.Value;
        var actual = input.ActualCost.Value;
        var absolute = CostingMath.Round4(actual - estimate);
        if (estimate == 0m)
        {
            if (actual == 0m)
                return new(CostVarianceOutcomes.OnEstimate, 0m, null, "Actual cost equals the zero estimate.");
            return new(CostVarianceOutcomes.NotComparable, absolute, null,
                "Estimate is zero; percentage variance is undefined, so only the absolute variance is reported.");
        }
        var pct = CostingMath.RoundPercent((actual - estimate) / Math.Abs(estimate) * 100m);
        var tolerance = Math.Max(0m, input.TolerancePercent);
        string outcome;
        string explanation;
        if (Math.Abs(pct) <= tolerance)
        {
            outcome = CostVarianceOutcomes.OnEstimate;
            explanation = $"Actual cost {actual:0.####} is within {tolerance:0.####}% of estimate {estimate:0.####}.";
        }
        else if (pct < 0m)
        {
            outcome = CostVarianceOutcomes.UnderBudget;
            explanation = $"Actual cost {actual:0.####} is below estimate {estimate:0.####} by {Math.Abs(pct):0.####}%.";
        }
        else
        {
            outcome = CostVarianceOutcomes.OverEstimate;
            explanation = $"Actual cost {actual:0.####} exceeds estimate {estimate:0.####} by {pct:0.####}%.";
        }
        return new(outcome, absolute, pct, explanation);
    }
}

public sealed record ProfitabilityInput(
    bool CostAvailable,
    decimal? TotalCost,
    string CostCurrency,
    bool CostFinalized,
    bool RevenueAvailable,
    decimal? Revenue,
    string RevenueCurrency,
    decimal? VariableCost,
    bool VariableClassificationComplete,
    decimal TargetGrossMarginPercent,
    string? UnavailableReason = null);

public sealed record ProfitabilityResult(
    decimal? ComparableCost,
    decimal? Revenue,
    decimal? GrossProfit,
    decimal? GrossMarginPercent,
    decimal? VariableCost,
    decimal? ContributionMargin,
    string MarginCategory,
    string Basis,
    string? UnavailableReason,
    IReadOnlyList<string> Warnings);

public static class CostProfitabilityEngine
{
    public static ProfitabilityResult Compute(ProfitabilityInput input)
    {
        var warnings = new List<string>();
        if (!input.CostFinalized && input.CostAvailable)
            warnings.Add("Preliminary management view of verified actual costs to date; cost finalization has not occurred.");
        if (!input.VariableClassificationComplete)
            warnings.Add("Contribution margin is unavailable because variable/fixed cost behavior is not complete for all included entries.");
        if (!input.CostAvailable || input.TotalCost is null)
            return new(null, null, null, null, null, null, MarginCategories.Unavailable,
                ProfitabilityBases.Unavailable, input.UnavailableReason ?? "Verified actual cost is not available.", warnings);
        if (!input.RevenueAvailable || input.Revenue is null)
            return new(CostingMath.Round4(input.TotalCost.Value), null, null, null, null, null,
                MarginCategories.Unavailable, ProfitabilityBases.Unavailable,
                input.UnavailableReason ?? "Revenue basis amount is not available.", warnings);
        var cost = CostingMath.Round4(input.TotalCost.Value);
        var revenue = CostingMath.Round4(input.Revenue.Value);
        if (!string.Equals(input.CostCurrency, input.RevenueCurrency, StringComparison.OrdinalIgnoreCase))
            return new(cost, revenue, null, null, null, null, MarginCategories.Unavailable,
                ProfitabilityBases.Unavailable,
                $"Cost currency {input.CostCurrency} and revenue currency {input.RevenueCurrency} are not comparable.", warnings);
        var grossProfit = CostingMath.Round4(revenue - cost);
        decimal? margin = revenue > 0m ? CostingMath.RoundPercent(grossProfit / revenue * 100m) : null;
        decimal? contribution = input.VariableClassificationComplete && input.VariableCost.HasValue
            ? CostingMath.Round4(revenue - input.VariableCost.Value)
            : null;
        var category = revenue <= 0m
            ? MarginCategories.Unavailable
            : grossProfit < 0m
                ? MarginCategories.Negative
                : grossProfit == 0m
                    ? MarginCategories.Zero
                    : margin < input.TargetGrossMarginPercent
                        ? MarginCategories.BelowTarget
                        : MarginCategories.Healthy;
        if (revenue <= 0m)
            warnings.Add("Revenue is zero; gross margin percentage is undefined.");
        return new(cost, revenue, grossProfit, margin,
            input.VariableClassificationComplete ? input.VariableCost : null,
            contribution, category,
            input.CostFinalized ? ProfitabilityBases.Finalized : ProfitabilityBases.PreliminaryActual,
            null, warnings);
    }
}

public static class CostingVarianceDrivers
{
    public static IReadOnlyList<string> FromComponents(
        IReadOnlyDictionary<string, decimal> estimateByCategory,
        IReadOnlyDictionary<string, decimal> actualByCategory)
    {
        var drivers = new List<string>();
        foreach (var key in estimateByCategory.Keys.Union(actualByCategory.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            estimateByCategory.TryGetValue(key, out var est);
            actualByCategory.TryGetValue(key, out var act);
            var diff = CostingMath.Round4(act - est);
            if (diff == 0m) continue;
            if (est == 0m)
                drivers.Add($"{key}: actual {act:0.####} recorded with no estimate baseline.");
            else
                drivers.Add($"{key}: actual {act:0.####} vs estimate {est:0.####} ({(diff > 0 ? "+" : "")}{diff:0.####}, {(diff / est * 100m):0.##}%).");
        }
        return drivers;
    }
}
