// Batch87: quality request contracts (DTOs are NOT domain entities — mass
// assignment is allowlisted per endpoint by binding exactly these shapes).

namespace DentalLab.Api.Quality;

public sealed record CreateTemplateRequest(string Title, string? Category, string? Stage);

public sealed record AddTemplateRevisionRequest(string? Title, string ItemsJson);

public sealed record SupersedeTemplateRequest(Guid SupersedingTemplateId);

public sealed record CreateNonconformanceRequest(
    Guid InspectionId, string? Category, string Title, string Description,
    Guid? EvidenceAssetId, Guid? TaskId, Guid? OperationId,
    Guid? EquipmentId, Guid? MaterialMovementId, string? OpKey);

public sealed record TransitionNonconformanceRequest(
    string ToStatus, Guid? OwnerId, string? ResolutionNote);

public sealed record LinkReworkRequest(Guid ReworkTaskId);

public sealed record StartInvestigationRequest(Guid? OwnerId);

public sealed record UpdateInvestigationRequest(
    string? Findings, string? Cause, string? CauseStatus, Guid? ReviewerId);

public sealed record CreateCorrectiveActionRequest(
    string Title, Guid ResponsibleId, DateOnly? DueDate);

public sealed record CompleteActionRequest(string Note, Guid? EvidenceAssetId);

public sealed record VerifyActionRequest(string Result);

// Phase 35: independent CAPA effectiveness review. Method and window are
// user-supplied; the platform supplies no effectiveness threshold.
public sealed record SubmitCapaEffectivenessRequest(
    string Method, DateOnly WindowStart, DateOnly WindowEnd, string Result,
    Guid? EvidenceAssetId, string Note);

public sealed record CreateHoldRequest(string ScopeKind, Guid ScopeId, string Reason);

public sealed record ReleaseHoldRequest(string ReleaseNote);

// Phase 35: inspection review and product quality release.
public sealed record ReviewInspectionRequest(string Decision, string? Note);

public sealed record RequestQualityReleaseRequest(string? Note);

public sealed record DecideQualityReleaseRequest(string Decision, string? Note);

public sealed record RestrictQualityReleaseRequest(string Reason);
