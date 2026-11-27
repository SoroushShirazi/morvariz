// Batch85: technical knowledge directory. Manufacturers and products are
// organization-curated identity records — names are stored verbatim, never
// invented, never verified by the system. Verification applies to
// DOCUMENTS (see TechDocument), not to the existence of a manufacturer.

namespace DentalLab.Domain.Knowledge;

public sealed class Manufacturer
{
    public Guid ManufacturerId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Display name as entered by the organization.</summary>
    public string Name { get; set; } = string.Empty;
    public string? TradingName { get; set; }
    public string? Country { get; set; }
    public string? Website { get; set; }
    public string? SupportChannel { get; set; }
    /// <summary>Organization's own identifier for this manufacturer, if any.</summary>
    public string? ExternalId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class KnowledgeProduct
{
    public Guid ProductId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ManufacturerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Family { get; set; }
    public string? ProductCode { get; set; }
    public string? CatalogNumber { get; set; }
    /// <summary>Free category label (material, component, equipment accessory...).
    /// No clinical taxonomy is enforced.</summary>
    public string Category { get; set; } = "General";
    public string? Description { get; set; }
    /// <summary>Declared form/dimensions, verbatim from the manufacturer where known.</summary>
    public string? DeclaredForm { get; set; }
    public string? DeclaredDimensions { get; set; }
    /// <summary>Internal inventory identity, if the org stocks this product.</summary>
    public Guid? InternalItemId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
