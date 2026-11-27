// Recall/trace rollup: affected cases and consumed quantities come from the ledger
// as well as MaterialIssue rows. A consumed reservation (Consume movement with a
// CaseId) must never be invisible to a recall even when no issue was recorded.

using DentalLab.Application.Inventory;
using DentalLab.Domain.Inventory;

namespace DentalLab.UnitTests;

public sealed class InventoryTraceRollupTests
{
    private static StockMovement Move(StockMovementType type, decimal quantity, Guid? caseId = null,
        Guid? taskId = null, Guid? reservationId = null) => new()
    {
        MovementId = Guid.NewGuid(), OrgId = Guid.NewGuid(), ItemId = Guid.NewGuid(),
        Type = type, Quantity = quantity, Unit = "g", CaseId = caseId, TaskId = taskId,
        ReservationId = reservationId, Lot = "LOT-1", CreatedAtUtc = DateTimeOffset.UnixEpoch
    };

    [Fact]
    public void Movement_seeded_consumption_is_reported_as_impact()
    {
        var caseId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var movements = new[]
        {
            Move(StockMovementType.Receipt, 100m),
            Move(StockMovementType.Reserve, 20m, caseId, taskId),
            Move(StockMovementType.Consume, -20m, caseId, taskId, Guid.NewGuid()),
        };

        var rollup = InventoryTraceRollup.From(movements, []);

        Assert.Equal(20m, rollup.Consumed);
        Assert.Equal(0m, rollup.Issued);
        Assert.Contains(caseId, rollup.CaseIds);
        Assert.Contains(taskId, rollup.TaskIds);
    }

    [Fact]
    public void Issue_rows_and_ledger_rows_do_not_double_count()
    {
        var issueCase = Guid.NewGuid();
        var movementCase = Guid.NewGuid();
        var issue = new MaterialIssueDetails(
            Guid.NewGuid(), Guid.NewGuid(), "SKU", "Item", null, "LOT-1", Guid.NewGuid(), "Rack",
            null, issueCase, "C-1", null, null, 30m, "g", "Issued", 2m, 1m, 0.5m, 26.5m,
            null, Guid.NewGuid(), DateTimeOffset.UnixEpoch, []);
        // Issue/Return movements mirror the MaterialIssue totals and must not be added
        // twice; only consumptions outside the issue pipeline add to impact.
        var movements = new[]
        {
            Move(StockMovementType.Issue, -30m, issueCase),
            Move(StockMovementType.Return, 1m, issueCase),
            Move(StockMovementType.Consume, -20m, movementCase, null, Guid.NewGuid()),
            Move(StockMovementType.Waste, -5m, movementCase),
        };

        var rollup = InventoryTraceRollup.From(movements, [issue]);

        Assert.Equal(30m, rollup.Issued);
        Assert.Equal(22m, rollup.Consumed);  // 2 issue consumption + 20 ledger consumption
        Assert.Equal(1m, rollup.Returned);
        Assert.Equal(5.5m, rollup.Wasted);   // 0.5 issue waste + 5 ledger waste
        Assert.Contains(issueCase, rollup.CaseIds);
        Assert.Contains(movementCase, rollup.CaseIds);
    }
}
