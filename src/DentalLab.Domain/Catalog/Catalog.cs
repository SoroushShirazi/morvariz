// M05: work-type catalog + effective-dated price lists + clinic overrides
// (REQ-PRC-01/02/04, REQ-CRM-02). Retire-never-delete: items flip IsActive, rows stay so old
// quotes reprint identically. Single active window per org is enforced by the pricing service.
// REQ-PRC-03 discount-approval routing needs quotes (M06/M15) — recorded, not built here.

namespace DentalLab.Domain.Catalog;

public sealed class CatalogItem
{
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Human code, unique per org (e.g. ZIR-CRWN).</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = "unit";
    public decimal BasePrice { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PriceList
{
    public Guid ListId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PriceListItem
{
    public Guid ListId { get; set; }
    public Guid ItemId { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class ClinicPriceOverride
{
    public Guid ClinicId { get; set; }
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
