// Module 10 unit rules: effective expiry (opened package), traceability
// classification and availability/selection arithmetic.

using DentalLab.Application.Inventory;
using DentalLab.Domain.Inventory;

namespace DentalLab.UnitTests;

public sealed class InventoryAdvancedRulesTests
{
    [Fact]
    public void Effective_expiry_prefers_earlier_opened_usable_until_and_falls_back_to_expiry()
    {
        var lot = new InventoryLot { LotId = Guid.NewGuid(), ExpiryDate = new DateOnly(2027, 1, 10) };
        Assert.Equal(new DateOnly(2027, 1, 10), InventoryAdvancedRules.EffectiveExpiry(lot));
        lot.UsableUntilDate = new DateOnly(2027, 1, 5);
        Assert.Equal(new DateOnly(2027, 1, 5), InventoryAdvancedRules.EffectiveExpiry(lot));
        lot.UsableUntilDate = new DateOnly(2027, 2, 1); // never extends beyond original expiry by service; raw rule keeps date
        Assert.Equal(new DateOnly(2027, 2, 1), InventoryAdvancedRules.EffectiveExpiry(lot));
    }

    [Fact]
    public void Traceability_status_distinguishes_missing_receipt_partial_and_complete_provenance()
    {
        var missing = new InventoryLot { LotId = Guid.NewGuid(), ReceiptMovementId = null, ManufacturerLot = "M-1" };
        Assert.Equal("MissingSourceReference", InventoryAdvancedRules.ClassifyLotTraceability(missing));
        var partial = new InventoryLot { LotId = Guid.NewGuid(), ReceiptMovementId = Guid.NewGuid() };
        Assert.Equal("PartiallyTraceable", InventoryAdvancedRules.ClassifyLotTraceability(partial));
        var complete = new InventoryLot { LotId = Guid.NewGuid(), ReceiptMovementId = Guid.NewGuid(), ManufacturerLot = "M-1" };
        Assert.Equal("Complete", InventoryAdvancedRules.ClassifyLotTraceability(complete));
        var supplierOnly = new InventoryLot { LotId = Guid.NewGuid(), ReceiptMovementId = Guid.NewGuid(), SupplierLot = "S-1" };
        Assert.Equal("Complete", InventoryAdvancedRules.ClassifyLotTraceability(supplierOnly));
    }

    [Theory]
    [InlineData(100, 20, 10, true, false, 70)]
    [InlineData(100, 20, 10, false, false, 0)]
    [InlineData(100, 20, 10, true, true, 0)]
    [InlineData(10, 40, 0, true, false, 0)]
    public void Available_quantity_subtracts_reservations_and_quarantine_and_blocks_ineligible_stock(
        decimal onHand, decimal reserved, decimal quarantined, bool eligible, bool quarantineLocation, decimal expected)
    {
        Assert.Equal(expected, InventoryAdvancedRules.AvailableQuantity(onHand, reserved, quarantined, eligible, quarantineLocation));
    }

    [Fact]
    public void Allocation_preview_consumes_oldest_eligible_candidates_first_and_reports_shortage()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        var candidates = new List<(Guid, decimal)> { (a, 5m), (b, 0m), (c, 4m) };
        var result = InventoryAdvancedRules.PreviewAllocation(candidates, 7m);
        Assert.Equal(2, result.Count);
        Assert.Equal((a, 5m), result[0]);
        Assert.Equal((c, 2m), result[1]);
        Assert.Equal(3m, 12m - InventoryAdvancedRules.PreviewAllocation(candidates, 12m).Sum(x => x.Item2));
        Assert.Empty(InventoryAdvancedRules.PreviewAllocation(candidates, 0m));
    }
}
