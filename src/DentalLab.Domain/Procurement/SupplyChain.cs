// Batch90: supplier product mapping + receiving discrepancies. Explicit links
// only — never silent code matching; discrepancies record observations.

namespace DentalLab.Domain.Procurement;

public static class SupplierCategory
{
    public const string Manufacturer = "Manufacturer";
    public const string Distributor = "Distributor";
    public const string Reseller = "Reseller";
    public const string Service = "Service";
    public const string Logistics = "Logistics";

    public static readonly string[] All = [Manufacturer, Distributor, Reseller, Service, Logistics];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public static class SupplierApproval
{
    public const string Unreviewed = "Unreviewed";
    public const string Approved = "Approved";
    public const string Blocked = "Blocked";

    public static readonly string[] All = [Unreviewed, Approved, Blocked];
}

/// <summary>Explicit supplier-code ↔ internal-item (/manufacturer product) map.
/// The supplier code is the vendor's own reference, stored verbatim.</summary>
public sealed class SupplierProduct
{
    public Guid SupplierProductId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string SupplierCode { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? OrderingUnit { get; set; }
    public string? PackSize { get; set; }
    public string? Currency { get; set; }
    public decimal? LastPrice { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class DiscrepancyKind
{
    public const string Short = "Short";
    public const string Over = "Over";
    public const string Damaged = "Damaged";
    public const string MissingDoc = "MissingDoc";
    public const string WrongRef = "WrongRef";
    public const string UnknownBatch = "UnknownBatch";
    public const string ExpiryMismatch = "ExpiryMismatch";
    public const string QuantityMismatch = "QuantityMismatch";

    public static readonly string[] All = [Short, Over, Damaged, MissingDoc, WrongRef, UnknownBatch, ExpiryMismatch, QuantityMismatch];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

/// <summary>Recorded receiving observation. Evidence only — never an accusation,
/// never an automatic release decision.</summary>
public sealed class ReceivingDiscrepancy
{
    public Guid DiscrepancyId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OrderId { get; set; }
    public Guid LineId { get; set; }
    public Guid? MovementId { get; set; }
    public string Kind { get; set; } = DiscrepancyKind.QuantityMismatch;
    public string Observed { get; set; } = string.Empty;
    public string? Expected { get; set; }
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
