// Phase 34: material coverage policy tests. Source facts come from Inventory;
// this policy only classifies coverage and never creates stock.

using DentalLab.Application.ProductionExecution;

namespace DentalLab.UnitTests;

public sealed class MaterialReadinessPolicyTests
{
    private static MaterialCoverageInput Input(decimal required, decimal stock,
        decimal reserved = 0m, decimal issued = 0m, bool itemFound = true,
        bool unitMatches = true, bool lotTracked = false, string lotPolicy = "Any",
        int eligibleLots = 0) =>
        new(required, stock, reserved, issued, itemFound, unitMatches, lotTracked,
            lotPolicy, eligibleLots);

    [Fact]
    public void Stock_above_requirement_is_covered()
    {
        var result = MaterialReadinessPolicy.Evaluate(Input(10m, 12m));
        Assert.True(result.Covered);
        Assert.Equal(MaterialReadinessPolicy.Covered, result.Code);
        Assert.Equal(12m, result.Coverage);
    }

    [Fact]
    public void Reservation_and_issue_commitments_count_toward_coverage()
    {
        var result = MaterialReadinessPolicy.Evaluate(Input(20m, 5m, reserved: 10m, issued: 5m));
        Assert.True(result.Covered);
        Assert.Equal(20m, result.Coverage);
    }

    [Fact]
    public void Shortage_is_not_covered()
    {
        var result = MaterialReadinessPolicy.Evaluate(Input(20m, 5m, reserved: 3m));
        Assert.False(result.Covered);
        Assert.Equal(MaterialReadinessPolicy.Shortage, result.Code);
    }

    [Fact]
    public void Missing_item_and_unit_mismatch_are_blocking()
    {
        Assert.Equal(MaterialReadinessPolicy.MissingItem,
            MaterialReadinessPolicy.Evaluate(Input(1m, 1m, itemFound: false)).Code);
        Assert.Equal(MaterialReadinessPolicy.UnitMismatch,
            MaterialReadinessPolicy.Evaluate(Input(1m, 1m, unitMatches: false)).Code);
    }

    [Fact]
    public void Inactive_item_is_blocking()
    {
        var result = MaterialReadinessPolicy.Evaluate(Input(10m, 10m, itemFound: true)
            with { ItemActive = false });
        Assert.False(result.Covered);
        Assert.Equal(MaterialReadinessPolicy.ItemInactive, result.Code);
    }

    [Fact]
    public void Eligible_lot_policy_requires_an_eligible_lot_unless_committed()
    {
        var noLot = MaterialReadinessPolicy.Evaluate(Input(10m, 10m,
            lotTracked: true, lotPolicy: "EligibleLot", eligibleLots: 0));
        Assert.False(noLot.Covered);
        Assert.Equal(MaterialReadinessPolicy.NoEligibleLot, noLot.Code);

        var committed = MaterialReadinessPolicy.Evaluate(Input(10m, 0m, reserved: 10m,
            lotTracked: true, lotPolicy: "EligibleLot", eligibleLots: 0));
        Assert.True(committed.Covered);

        var lotPresent = MaterialReadinessPolicy.Evaluate(Input(10m, 10m,
            lotTracked: true, lotPolicy: "EligibleLot", eligibleLots: 2));
        Assert.True(lotPresent.Covered);

        var notLotTracked = MaterialReadinessPolicy.Evaluate(Input(10m, 10m,
            lotTracked: false, lotPolicy: "EligibleLot", eligibleLots: 0));
        Assert.False(notLotTracked.Covered);
        Assert.Equal(MaterialReadinessPolicy.NoEligibleLot, notLotTracked.Code);
    }
}
