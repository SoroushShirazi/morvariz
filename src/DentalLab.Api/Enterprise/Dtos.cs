// Batch88: enterprise request contracts (DTOs are NOT domain entities — mass
// assignment is allowlisted per endpoint by binding exactly these shapes).

namespace DentalLab.Api.Enterprise;

public sealed record CreateWorkcellRequest(
    string Name, string? Code, string? Category, Guid? BranchId);

public sealed record SetWorkcellStatusRequest(bool Enable);

public sealed record LinkWorkcellEquipmentRequest(Guid EquipmentId);

public sealed record AssignCaseBranchRequest(Guid? BranchId, string Reason);

public sealed record CreateLocationFullRequest(string Name, string? Code, Guid? BranchId);

public sealed record SetLocationBranchRequest(Guid? BranchId);

public sealed record CreateAgreementRequest(
    string Reference, DateOnly? ValidFrom, DateOnly? ValidTo, string? Notes);

public sealed record SetAgreementActiveRequest(bool IsActive);

// Feature 43: transfer acceptance decisions.
public sealed record TransferDecisionRequest(string Reason);
