// Phase 33: authorized disposal of physical stock from a lot at a location.
// Disposal posts a negative Waste movement in the existing ledger and records
// the reason/process reference. It never edits a balance field.

namespace DentalLab.Domain.Inventory;

public sealed class InventoryDisposal
{
    public Guid DisposalId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public Guid LocationId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public string Reason { get; set; } = string.Empty;
    public string? ProcessReference { get; set; }
    public string? Notes { get; set; }
    public Guid? MovementId { get; set; }
    public string? OpKey { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
