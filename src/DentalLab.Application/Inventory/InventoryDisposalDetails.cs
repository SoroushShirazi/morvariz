// Phase 33 disposal read contract.

namespace DentalLab.Application.Inventory;

public sealed record InventoryDisposalDetails(
    Guid DisposalId, Guid ItemId, Guid? LotId, Guid LocationId, string LocationName,
    decimal Quantity, string Unit, string Reason, string? ProcessReference,
    string? Notes, Guid? MovementId, Guid ActorMembershipId, DateTimeOffset CreatedAtUtc);
