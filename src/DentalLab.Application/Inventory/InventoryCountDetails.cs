// Phase 33 Stage 6 read contracts. Expected quantities are hidden for blind
// counts until the session enters review, so the counter cannot read the answer
// from the API.

namespace DentalLab.Application.Inventory;

public sealed record InventoryCountSummary(
    Guid CountId, Guid? BranchId, Guid LocationId, string LocationName,
    Guid? ItemId, string? ItemSku, string? ItemName, Guid? LotId, string? LotNumber,
    string Scope, bool BlindCount, string Status, string? Notes,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? CompletedAtUtc, int LineCount, int CountedLineCount);

public sealed record InventoryCountLineDetails(
    Guid LineId, Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber,
    decimal? ExpectedQuantity, decimal? CountedQuantity, decimal? Variance, string Unit,
    string? Reason, Guid? CountedByMembershipId, DateTimeOffset? CountedAtUtc,
    Guid? AdjustmentMovementId);

public sealed record InventoryCountDetails(
    Guid CountId, Guid? BranchId, Guid LocationId, string LocationName,
    Guid? ItemId, string? ItemSku, string? ItemName, Guid? LotId, string? LotNumber,
    string Scope, bool BlindCount, string Status, string? Notes,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? CompletedAtUtc, bool ExpectedHidden,
    IReadOnlyList<InventoryCountLineDetails> Lines, DateTimeOffset CalculatedAtUtc);
