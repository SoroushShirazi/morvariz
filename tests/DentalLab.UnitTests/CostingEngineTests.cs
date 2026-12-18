using DentalLab.Application.Costing;
using DentalLab.Domain.Costing;

namespace DentalLab.UnitTests;

public sealed class CostingEngineTests
{
    private static EstimateLineInput Line(string code, string kind, string classification, decimal qty, decimal? rate,
        string source = EstimateRateSources.ManualAssumption, string? note = "Explicit assumption") =>
        new(Guid.NewGuid(), code, classification, kind, $"{code} component", "ManualAssumption", null, null, null,
            qty, "unit", rate, rate.HasValue ? source : EstimateRateSources.Missing, note);

    [Fact]
    public void Estimate_calculates_components_and_marks_missing_rates()
    {
        var complete = CostEstimateCalculator.Calculate(
        [
            Line("MAT-ZIRCONIA", CostCategoryKinds.Material, CostClassifications.Direct, 2m, 30m),
            Line("LABOR-CAD", CostCategoryKinds.DirectLabor, CostClassifications.Direct, 1.5m, 40m),
            Line("OVERHEAD-GENERAL", CostCategoryKinds.Overhead, CostClassifications.Indirect, 1m, 25m, EstimateRateSources.ConfiguredRate, null)
        ]);
        Assert.Equal(EstimateCompleteness.EstimatedWithAssumptions, complete.Completeness);
        Assert.Equal(60m, complete.TotalMaterial);
        Assert.Equal(60m, complete.TotalLabor);
        Assert.Equal(25m, complete.TotalOverhead);
        Assert.Equal(120m, complete.TotalDirect);
        Assert.Equal(25m, complete.TotalIndirect);
        Assert.Equal(145m, complete.TotalCost);
        Assert.Empty(complete.MissingInputs);

        var partial = CostEstimateCalculator.Calculate(
        [
            Line("MAT-ZIRCONIA", CostCategoryKinds.Material, CostClassifications.Direct, 2m, 30m),
            Line("LABOR-CAD", CostCategoryKinds.DirectLabor, CostClassifications.Direct, 1m, null)
        ]);
        Assert.Equal(EstimateCompleteness.PartiallyEstimated, partial.Completeness);
        Assert.Equal(60m, partial.TotalCost);
        Assert.Single(partial.MissingInputs);
        Assert.Contains("rate is missing", partial.MissingInputs[0], StringComparison.OrdinalIgnoreCase);
        Assert.True(partial.Lines.Single(l => l.Input.CategoryCode == "LABOR-CAD").MissingRate);

        var none = CostEstimateCalculator.Calculate([Line("LABOR-CAD", CostCategoryKinds.DirectLabor, CostClassifications.Direct, 1m, null)]);
        Assert.Equal(EstimateCompleteness.NotCalculable, none.Completeness);
        Assert.Equal(0m, none.TotalCost);
        Assert.Equal(EstimateCompleteness.NotCalculable, CostEstimateCalculator.Calculate([]).Completeness);
    }

    [Fact]
    public void Currency_conversion_never_invents_missing_rate_and_preserves_exact_rounding()
    {
        var same = CostingMath.ConvertCurrency(10.005m, "usd", "USD", null);
        Assert.True(same.Valid);
        Assert.Equal(1m, same.Rate);
        Assert.Equal(10.005m, same.Converted);

        var missing = CostingMath.ConvertCurrency(100m, "EUR", "USD", null);
        Assert.False(missing.Valid);
        Assert.Null(missing.Converted);
        Assert.Contains("No approved exchange rate", missing.Error);

        var valid = CostingMath.ConvertCurrency(100.12345m, "EUR", "USD", 1.083456789m);
        Assert.True(valid.Valid);
        Assert.Equal(108.4794m, valid.Converted); // 100.12345 * 1.083456789 = 108.479430... -> AwayFromZero 4
    }

    [Fact]
    public void Pro_rata_allocation_reconciles_exactly_with_rounding_remainder()
    {
        var split = CostingMath.AllocateProRata(100m, [1m, 1m, 1m]);
        Assert.True(split.Valid);
        Assert.Equal(100m, split.Shares.Sum());
        Assert.Equal([33.3333m, 33.3333m, 33.3334m], split.Shares);

        var invalid = CostingMath.AllocateProRata(100m, [0m, 0m]);
        Assert.False(invalid.Valid);
        Assert.Contains("positive", invalid.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Labor_and_equipment_rates_support_hour_and_minute_units()
    {
        Assert.Equal(40m, CostingMath.LaborOrEquipmentCost(120m, 20m, CostRateUnits.Hour));
        Assert.Equal(37.5m, CostingMath.LaborOrEquipmentCost(75m, 0.5m, CostRateUnits.Minute));
        Assert.Equal(0m, CostingMath.LaborOrEquipmentCost(0m, 20m, CostRateUnits.Hour));
        Assert.Equal(1.6667m, CostingMath.LaborOrEquipmentCost(10m, 10m, CostRateUnits.Hour));
    }

    [Fact]
    public void Overhead_labor_hour_allocation_uses_supplied_expense_pool_and_pro_rata()
    {
        var inputs = new[]
        {
            new OverheadBasisInput(Guid.NewGuid(), null, 2m, 0m, 100m, 1m, 1m),
            new OverheadBasisInput(Guid.NewGuid(), null, 1m, 0m, 200m, 2m, 2m)
        };
        var result = OverheadAllocationEngine.Allocate(CostAllocationMethods.LaborHours, null, 300m, null, inputs);
        Assert.True(result.Valid, result.Error);
        Assert.Equal(300m, result.TotalPool);
        Assert.Equal(3m, result.BasisTotal);
        Assert.Equal(200m, result.Shares[0].Amount);
        Assert.Equal(100m, result.Shares[1].Amount);
        Assert.Equal(300m, result.Shares.Sum(s => s.Amount));
    }

    [Fact]
    public void Overhead_machine_hour_and_direct_cost_and_fixed_and_volume_and_operations_calculate()
    {
        var inputs = new[]
        {
            new OverheadBasisInput(Guid.NewGuid(), null, 1m, 1.5m, 100m, 2m, 3m),
            new OverheadBasisInput(Guid.NewGuid(), null, 1m, 0.5m, 300m, 1m, 1m)
        };
        var machine = OverheadAllocationEngine.Allocate(CostAllocationMethods.MachineHours, 20m, null, null, inputs);
        Assert.True(machine.Valid, machine.Error);
        Assert.Equal(40m, machine.Shares.Sum(s => s.Amount));
        Assert.Equal(30m, machine.Shares[0].Amount);
        Assert.Equal(10m, machine.Shares[1].Amount);

        var direct = OverheadAllocationEngine.Allocate(CostAllocationMethods.DirectCost, 10m, null, null, inputs);
        Assert.True(direct.Valid, direct.Error);
        Assert.Equal(10m, direct.Shares[0].Amount);
        Assert.Equal(30m, direct.Shares[1].Amount);

        var fixedPerJob = OverheadAllocationEngine.Allocate(CostAllocationMethods.FixedPerJob, 50m, null, null, inputs);
        Assert.True(fixedPerJob.Valid, fixedPerJob.Error);
        Assert.Equal(100m, fixedPerJob.TotalPool);
        Assert.All(fixedPerJob.Shares, s => Assert.Equal(50m, s.Amount));

        var volume = OverheadAllocationEngine.Allocate(CostAllocationMethods.ProductionVolume, null, 90m, null, inputs);
        Assert.True(volume.Valid, volume.Error);
        Assert.Equal(60m, volume.Shares[0].Amount);
        Assert.Equal(30m, volume.Shares[1].Amount);

        var operations = OverheadAllocationEngine.Allocate(CostAllocationMethods.ProductionOperations, 10m, null, null, inputs);
        Assert.True(operations.Valid, operations.Error);
        Assert.Equal(30m, operations.Shares[0].Amount);
        Assert.Equal(10m, operations.Shares[1].Amount);

        var missing = OverheadAllocationEngine.Allocate(CostAllocationMethods.LaborHours, null, null, null, [new OverheadBasisInput(Guid.NewGuid(), null, 0m, 0m, 0m, 0m, 0m)]);
        Assert.False(missing.Valid);
    }

    [Fact]
    public void Overhead_declarative_formula_uses_only_validated_factors_and_rejects_unknown_fields()
    {
        var inputs = new[]
        {
            new OverheadBasisInput(Guid.NewGuid(), null, 2m, 1m, 100m, 1m, 1m),
            new OverheadBasisInput(Guid.NewGuid(), null, 1m, 0m, 50m, 1m, 1m)
        };
        const string formula = """{"fixedAmount":10,"perUnitAmount":2,"weights":{"laborHours":3,"machineHours":1,"directCost":0.01}}""";
        var calculated = OverheadAllocationEngine.Allocate(CostAllocationMethods.DeclarativeFormula, null, null, formula, inputs);
        Assert.True(calculated.Valid, calculated.Error);
        // job1 score = 6 + 1 + 1 = 8 -> 10 + 16 = 26; job2 score = 3 + 0 + 0.5 = 3.5 -> 10 + 7 = 17
        Assert.Equal(26m, calculated.Shares[0].Amount);
        Assert.Equal(17m, calculated.Shares[1].Amount);
        var withPool = OverheadAllocationEngine.Allocate(CostAllocationMethods.DeclarativeFormula, null, 115m, formula, inputs);
        Assert.True(withPool.Valid);
        Assert.Equal(115m, withPool.Shares.Sum(s => s.Amount));
        var invalid = OverheadAllocationEngine.Allocate(CostAllocationMethods.DeclarativeFormula, null, null,
            """{"weights":{"arbitrarySql":1}}""", inputs);
        Assert.False(invalid.Valid);
        Assert.Contains("Unknown formula factor", invalid.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Variance_handles_over_under_equal_tolerance_zero_and_missing_baselines()
    {
        CostVarianceResult Compare(decimal? est, decimal? act, bool estAvail = true, bool actAvail = true,
            bool provisional = false, bool unconverted = false, bool pending = false, decimal tolerance = 5m) =>
            CostVarianceEngine.Compare(new CostVarianceInput(estAvail, est, "USD", actAvail, act, "USD",
                provisional, unconverted, pending, tolerance));

        Assert.Equal(CostVarianceOutcomes.OverEstimate, Compare(100m, 120m).Outcome);
        Assert.Equal(20m, Compare(100m, 120m).AbsoluteVariance);
        Assert.Equal(20m, Compare(100m, 120m).PercentageVariance);
        Assert.Equal(CostVarianceOutcomes.UnderBudget, Compare(100m, 80m).Outcome);
        Assert.Equal(CostVarianceOutcomes.OnEstimate, Compare(100m, 104m).Outcome);
        var zero = Compare(0m, 25m);
        Assert.Equal(CostVarianceOutcomes.NotComparable, zero.Outcome);
        Assert.Equal(25m, zero.AbsoluteVariance);
        Assert.Null(zero.PercentageVariance);
        Assert.Equal(CostVarianceOutcomes.MissingEstimate, Compare(null, 10m, estAvail: false).Outcome);
        Assert.Equal(CostVarianceOutcomes.MissingActualData, Compare(100m, null, actAvail: false).Outcome);
        Assert.Equal(CostVarianceOutcomes.Provisional, Compare(100m, 120m, provisional: true).Outcome);
        Assert.Equal(CostVarianceOutcomes.Provisional, Compare(100m, 120m, unconverted: true).Outcome);
        Assert.Equal(CostVarianceOutcomes.PendingFinalization, Compare(100m, 120m, pending: true).Outcome);
        Assert.Equal(CostVarianceOutcomes.OnEstimate, Compare(100m, 108m, tolerance: 10m).Outcome);
        Assert.Equal(CostVarianceOutcomes.OverEstimate, Compare(100m, 108m, tolerance: 5m).Outcome);
    }

    [Fact]
    public void Profitability_keeps_revenue_cost_margin_and_contribution_distinct()
    {
        var negative = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            true, 80m, "USD", true, true, 100m, "USD", 60m, true, 30m));
        Assert.Equal(20m, negative.GrossProfit);
        Assert.Equal(20m, negative.GrossMarginPercent);
        Assert.Equal(40m, negative.ContributionMargin);
        Assert.Equal(MarginCategories.BelowTarget, negative.MarginCategory);
        Assert.Equal(ProfitabilityBases.Finalized, negative.Basis);

        var healthy = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            true, 50m, "USD", false, true, 100m, "USD", null, false, 30m));
        Assert.Equal(50m, healthy.GrossProfit);
        Assert.Equal(50m, healthy.GrossMarginPercent);
        Assert.Null(healthy.ContributionMargin);
        Assert.Equal(MarginCategories.Healthy, healthy.MarginCategory);
        Assert.Equal(ProfitabilityBases.PreliminaryActual, healthy.Basis);
        Assert.Contains(healthy.Warnings, w => w.Contains("Preliminary", StringComparison.OrdinalIgnoreCase));

        var loss = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            true, 120m, "USD", true, true, 100m, "USD", 70m, true, 30m));
        Assert.Equal(-20m, loss.GrossProfit);
        Assert.Equal(MarginCategories.Negative, loss.MarginCategory);

        var zeroRevenue = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            true, 40m, "USD", true, true, 0m, "USD", 20m, true, 30m));
        Assert.Null(zeroRevenue.GrossMarginPercent);
        Assert.Equal(MarginCategories.Unavailable, zeroRevenue.MarginCategory);
        Assert.Equal(-40m, zeroRevenue.GrossProfit);
        Assert.Contains(zeroRevenue.Warnings, w => w.Contains("zero", StringComparison.OrdinalIgnoreCase));

        var missingRevenue = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            true, 40m, "USD", true, false, null, "USD", null, false, 30m, "No issued invoice exists."));
        Assert.Equal(MarginCategories.Unavailable, missingRevenue.MarginCategory);
        Assert.Equal(ProfitabilityBases.Unavailable, missingRevenue.Basis);
        Assert.Null(missingRevenue.GrossProfit);
        Assert.Contains("No issued invoice", missingRevenue.UnavailableReason);
    }

    [Fact]
    public void Variance_drivers_are_factual_category_differences_only()
    {
        var drivers = CostingVarianceDrivers.FromComponents(
            new Dictionary<string, decimal> { ["MAT-ZIRCONIA"] = 100m, ["LABOR-GENERAL"] = 50m },
            new Dictionary<string, decimal> { ["MAT-ZIRCONIA"] = 130m, ["LABOR-GENERAL"] = 50m, ["REWORK-MATERIAL"] = 20m });
        Assert.Equal(2, drivers.Count);
        Assert.Contains("MAT-ZIRCONIA", drivers[0]);
        Assert.Contains("REWORK-MATERIAL", drivers[1]);
        Assert.Contains("no estimate baseline", drivers[1], StringComparison.OrdinalIgnoreCase);
    }
}
