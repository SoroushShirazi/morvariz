// Phase 34: production material requirements. These are planned quantity facts
// owned by production/planning, not reservations, issues or stock balances.

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Cases;

public sealed record CreateMaterialRequirementInput(
    Guid ItemId, decimal Quantity, string? Unit, string? LotPolicy, string? Notes);

public sealed record MaterialRequirementView(
    Guid RequirementId, Guid TaskId, Guid CaseId, Guid ItemId, string Sku, string ItemName,
    string ItemUnit, decimal Quantity, string Unit, string LotPolicy, string Status,
    string? Notes, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CancelledAtUtc, string? CancelReason);
