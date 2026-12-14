// Phase 34: deterministic material coverage policy. Source adapters gather
// authoritative inventory facts; this policy only classifies them.

namespace DentalLab.Application.ProductionExecution;

public sealed record MaterialCoverageInput(
    decimal RequiredQuantity, decimal StockAvailable, decimal ReservedForTask,
    decimal IssuedForTask, bool ItemFound, bool UnitMatches, bool LotTracked,
    string LotPolicy, int EligibleLotCount, bool ItemActive = true);

public sealed record MaterialCoverageResult(
    bool Covered, decimal Coverage, string Code, string Summary);

public static class MaterialReadinessPolicy
{
    public const string Covered = "Covered";
    public const string Shortage = "Shortage";
    public const string MissingItem = "MissingItem";
    public const string ItemInactive = "ItemInactive";
    public const string UnitMismatch = "UnitMismatch";
    public const string NoEligibleLot = "NoEligibleLot";

    public static MaterialCoverageResult Evaluate(MaterialCoverageInput input)
    {
        if (!input.ItemFound)
            return new(false, 0m, MissingItem,
                "The required inventory item no longer resolves in this organization.");
        if (!input.ItemActive)
            return new(false, 0m, ItemInactive,
                "The required inventory item is not active and cannot satisfy production demand.");
        if (!input.UnitMatches)
            return new(false, 0m, UnitMismatch,
                "The requirement unit does not match the inventory item unit; no conversion is applied.");
        var stock = Math.Max(0m, input.StockAvailable);
        var reserved = Math.Max(0m, input.ReservedForTask);
        var issued = Math.Max(0m, input.IssuedForTask);
        var coverage = decimal.Round(stock + reserved + issued, 4);
        var requiresEligibleLot = string.Equals(input.LotPolicy, "EligibleLot",
            StringComparison.OrdinalIgnoreCase);
        if (requiresEligibleLot && (!input.LotTracked || input.EligibleLotCount == 0)
            && reserved + issued <= 0m)
            return new(false, coverage, NoEligibleLot,
                "No accepted, unexpired, unblocked lot is available for this lot-controlled requirement.");
        if (coverage < input.RequiredQuantity)
            return new(false, coverage, Shortage,
                $"Coverage {coverage:0.####} is below the required {input.RequiredQuantity:0.####}.");
        return new(true, coverage, Covered,
            $"Coverage {coverage:0.####} satisfies the required {input.RequiredQuantity:0.####}.");
    }
}
