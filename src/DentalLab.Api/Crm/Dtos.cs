// M05: CRM + catalog request contracts (DTOs are NOT domain entities — mass assignment is
// allowlisted per endpoint by binding exactly these shapes).

namespace DentalLab.Api.Crm;

public sealed record CreateClinicRequest(
    string Name, string? ContactName, string? Email, string? Phone, string? Address,
    string? Preferences, bool ContactConsent, string? PreferredChannel);
// ExpectedRowVersion: optional base64 rowversion token emitted as `rowVersion` on the
// clinic read model (same RFC 4648 encoding as DesignEndpoints).
//   * omitted/blank  => accepted for backward compatibility (last write wins);
//   * stale/malformed => 409 conflict, never silently ignored;
//   * valid          => the UPDATE is guarded by that token (EF concurrency check).
public sealed record UpdateClinicRequest(
    string Name, string? ContactName, string? Email, string? Phone, string? Address,
    string? Preferences, bool ContactConsent, string? PreferredChannel,
    string? ExpectedRowVersion = null);
public sealed record DeactivateRequest(string Reason);
public sealed record CreateDentistRequest(
    string FullName, string? Email, string? Phone, string? Specialty);
public sealed record UpdateDentistRequest(
    string FullName, string? Email, string? Phone, string? Specialty, bool IsActive);
public sealed record ClinicQuery(string? Q, bool IncludeInactive, int Page, int PageSize);

public sealed record CreateCatalogItemRequest(
    string Code, string Name, string Category, string Unit,
    decimal BasePrice, string Currency, string? Description);
public sealed record UpdateCatalogItemRequest(
    string Name, string Category, string Unit,
    decimal BasePrice, string Currency, string? Description);
public sealed record CatalogQuery(string? Q, string? Category, bool IncludeInactive, int Page, int PageSize);

public sealed record CreatePriceListRequest(string Name, string Currency, DateOnly ValidFrom, DateOnly ValidTo,
    bool AllowOverlap = false);
public sealed record SetListPriceRequest(Guid ItemId, decimal UnitPrice);
public sealed record SetClinicOverrideRequest(Guid ItemId, decimal UnitPrice, string? Note);
