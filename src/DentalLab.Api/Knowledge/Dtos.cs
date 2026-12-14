// Batch85: knowledge request contracts (DTOs are NOT domain entities — mass
// assignment is allowlisted per endpoint by binding exactly these shapes).

namespace DentalLab.Api.Knowledge;

public sealed record CreateManufacturerRequest(
    string Name, string? TradingName, string? Country, string? Website,
    string? SupportChannel, string? ExternalId);

public sealed record UpdateManufacturerRequest(
    string Name, string? TradingName, string? Country, string? Website,
    string? SupportChannel, string? ExternalId, bool IsActive);

public sealed record CreateKnowledgeProductRequest(
    Guid ManufacturerId, string Name, string? Family, string? ProductCode,
    string? CatalogNumber, string? Category, string? Description,
    string? DeclaredForm, string? DeclaredDimensions, Guid? InternalItemId);

public sealed record UpdateKnowledgeProductRequest(
    string Name, string? Family, string? ProductCode,
    string? CatalogNumber, string? Category, string? Description,
    string? DeclaredForm, string? DeclaredDimensions, Guid? InternalItemId, bool IsActive);

public sealed record CreateTechDocRequest(
    string Title, string Type, string Access, Guid? SupersedesDocId);

public sealed record UpdateTechDocRequest(string Title, string Type, string Access);

public sealed record AddTechDocRevisionRequest(
    Guid? AssetId, string? ExternalUrl, string SourceType, string? SourceUrl,
    DateOnly? PublicationDate, string? Language, string? LicenseNote, string? Reason);

public sealed record SubmitTechDocRequest(Guid? ReviewerMembershipId);

public sealed record VerifyRevisionRequest(string Decision);

public sealed record SupersedeTechDocRequest(Guid SupersedingDocId);

public sealed record SetTechDocStepsRequest(List<string> Steps);

public sealed record AddTechDocLinkRequest(string TargetKind, Guid TargetId);
