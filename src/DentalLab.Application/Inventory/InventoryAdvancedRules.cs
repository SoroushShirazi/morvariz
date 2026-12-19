// Module 10: pure inventory rules for effective expiry, traceability classification
// and availability/selection arithmetic. No I/O; unit-testable.

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory;

public static class InventoryAdvancedRules
{
    public static DateOnly? EffectiveExpiry(InventoryLot lot) => lot.UsableUntilDate ?? lot.ExpiryDate;

    public static string ClassifyLotTraceability(InventoryLot lot)
    {
        if (lot.ReceiptMovementId is null) return "MissingSourceReference";
        if (string.IsNullOrWhiteSpace(lot.ManufacturerLot) && string.IsNullOrWhiteSpace(lot.SupplierLot))
            return "PartiallyTraceable";
        return "Complete";
    }

    public static decimal AvailableQuantity(decimal onHand, decimal reserved, decimal quarantined,
        bool lotEligible, bool locationQuarantine)
    {
        if (!lotEligible || locationQuarantine) return 0m;
        return Math.Max(0m, onHand - Math.Max(0m, reserved) - Math.Max(0m, quarantined));
    }

    public static IReadOnlyList<(Guid LotId, decimal Quantity)> PreviewAllocation(
        IReadOnlyList<(Guid LotId, decimal Available)> orderedCandidates, decimal required)
    {
        var result = new List<(Guid, decimal)>();
        var remaining = Math.Max(0m, required);
        foreach (var c in orderedCandidates)
        {
            if (remaining <= 0m) break;
            var take = Math.Min(remaining, Math.Max(0m, c.Available));
            if (take <= 0m) continue;
            result.Add((c.LotId, take));
            remaining -= take;
        }
        return result;
    }
}
