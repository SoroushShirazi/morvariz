// Batch86: integration request contracts (DTOs are NOT domain entities — mass
// assignment is allowlisted per endpoint by binding exactly these shapes.
// No secret values exist anywhere in this surface: CredentialRef is a name.

namespace DentalLab.Api.Integration;

public sealed record RegisterConnectorRequest(
    string Name, string? Vendor, string Category, string Kind,
    string? ConfigJson, string? AuthMethod, string? CredentialRef, Guid? EquipmentId);

public sealed record UpdateConnectorRequest(
    string Name, string? Vendor, string Category,
    string? ConfigJson, string AuthMethod, string? CredentialRef, Guid? EquipmentId);

public sealed record SetConnectorStatusRequest(bool Enable);

public sealed record SubmitJobRequest(
    Guid ConnectorId, string Operation, string IdempotencyKey,
    Guid? CaseId, Guid? AssetId, Guid? HandoffId);

public sealed record CreateExportPackageRequest(
    Guid CaseId, Guid HandoffId, Guid ConnectorId);

public sealed record ValidateImportRequest(
    Guid CaseId, Guid AssetId, Guid? ConnectorId);
