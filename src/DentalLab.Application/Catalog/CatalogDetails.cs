// M05: shared read models for catalog/pricing screens (service-owned shapes, not HTTP contracts).

namespace DentalLab.Application.Catalog;

public sealed record CatalogItemDetails(
    Guid ItemId, string Code, string Name, string Category, string Unit,
    decimal BasePrice, string Currency, string? Description, bool IsActive);

public sealed record CatalogItemPage(IReadOnlyList<CatalogItemDetails> Items, int Total);

/// <summary>Phase 45: clinic-safe catalog row for the dentist portal.
/// No prices, currencies, or descriptions — laboratory commercial data stays internal.</summary>
public sealed record PortalCatalogItem(
    Guid ItemId, string Code, string Name, string Category, string Unit);

public sealed record PriceListDetails(
    Guid ListId, string Name, string Currency, DateOnly ValidFrom, DateOnly ValidTo, bool IsActive);

public sealed record PriceListItemDetails(Guid ItemId, string ItemCode, string ItemName, decimal UnitPrice);

public sealed record ClinicOverrideDetails(Guid ClinicId, Guid ItemId, string ItemCode, string ItemName, decimal UnitPrice, string? Note);

/// <summary>Effective price with basis (REQ-CRM-02): quotes must show list+override provenance.</summary>
public sealed record EffectivePrice(
    Guid ItemId, decimal UnitPrice, string Currency, string Basis, Guid? ListId, bool FromOverride);
