// Phase 33 recall/trace facts derived from the stock ledger plus material issues.
// The ledger is the quantity source of truth: a Consume/Waste movement tied to a case
// proves exposure even when no MaterialIssue row exists (for example a consumed
// reservation). Issue/Return movements are deliberately not re-added here because
// every MaterialIssue already publishes those quantities, which keeps the two sources
// from double counting. Pure function: no I/O, unit-testable.

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory;

public sealed record LotTraceRollup(
    IReadOnlyList<Guid> CaseIds,
    IReadOnlyList<Guid> TaskIds,
    decimal Issued,
    decimal Consumed,
    decimal Returned,
    decimal Wasted);

public static class InventoryTraceRollup
{
    public static LotTraceRollup From(
        IEnumerable<StockMovement> movements,
        IEnumerable<MaterialIssueDetails> issues)
    {
        var caseIds = new List<Guid>();
        var caseSet = new HashSet<Guid>();
        var taskIds = new List<Guid>();
        var taskSet = new HashSet<Guid>();
        decimal issued = 0m, consumed = 0m, returned = 0m, wasted = 0m;

        foreach (var issue in issues)
        {
            issued += issue.Quantity;
            consumed += issue.ConsumedQuantity;
            returned += issue.ReturnedQuantity;
            wasted += issue.WastedQuantity;
            Add(issue.CaseId, caseSet, caseIds);
            Add(issue.TaskId, taskSet, taskIds);
        }

        foreach (var movement in movements)
        {
            Add(movement.CaseId, caseSet, caseIds);
            Add(movement.TaskId, taskSet, taskIds);
            switch (movement.Type)
            {
                // Quantities are stored signed; exposure is the absolute amount.
                case StockMovementType.Consume:
                    consumed += Math.Abs(movement.Quantity);
                    break;
                case StockMovementType.Waste:
                    wasted += Math.Abs(movement.Quantity);
                    break;
            }
        }

        return new LotTraceRollup(caseIds, taskIds, issued, consumed, returned, wasted);
    }

    private static void Add(Guid? id, HashSet<Guid> seen, List<Guid> ordered)
    {
        if (id.HasValue && seen.Add(id.Value)) ordered.Add(id.Value);
    }
}
