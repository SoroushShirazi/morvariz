// Module 07: advanced quality plan persistence + Module 06 inspector
// qualification provider ports. Services own business rules; Infrastructure
// owns EF/SQL and the workforce qualification bridge.

using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality.Ports;

public sealed record QualityCaseContextFacts(
    Guid CaseId, string CaseNumber, string CaseStatus, Guid? BranchId,
    IReadOnlyList<string> ProductCategories, IReadOnlyList<string> RestorationTypes,
    IReadOnlyList<string> Materials, IReadOnlyList<string> ImplantSystems,
    IReadOnlyList<string> ProcessKeys, IReadOnlyList<Guid> WorkcellIds,
    IReadOnlyList<string> EquipmentCategories);

public sealed record QualityInspectorRequirement(
    Guid? SkillId, int? MinLevelOrdinal, Guid? CertificationTypeId,
    Guid? WorkcenterRequirementId, string? RequiredPermission);

public sealed record QualityInspectorEligibility(
    bool Eligible, string Summary, IReadOnlyList<string> ReasonCodes, string? ProfileVersionHash);

public interface IQualityInspectorQualificationProvider
{
    Task<QualityInspectorEligibility> EvaluateAsync(
        Guid orgId, Guid membershipId, QualityInspectorRequirement requirement,
        DateTimeOffset atUtc, CancellationToken ct = default);
}

public interface IAdvancedQualityStore
{
    Task<QualityProgramSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddSettingsAsync(QualityProgramSettings row, CancellationToken ct = default);
    Task UpdateSettingsAsync(QualityProgramSettings row, CancellationToken ct = default);

    Task<List<QualityStage>> ListStagesAsync(Guid orgId, bool includeInactive = true, CancellationToken ct = default);
    Task<QualityStage?> GetStageAsync(Guid orgId, Guid stageId, CancellationToken ct = default);
    Task<QualityStage?> GetStageByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<List<QualityStageDependency>> ListStageDependenciesAsync(Guid orgId, CancellationToken ct = default);
    Task<List<QualityStageDependency>> ListStageDependenciesForStageAsync(Guid orgId, Guid stageId, CancellationToken ct = default);
    Task<QualityStageDependency?> GetStageDependencyAsync(Guid orgId, Guid stageId, Guid prerequisiteStageId, CancellationToken ct = default);
    Task AddStageAsync(QualityStage row, CancellationToken ct = default);
    Task UpdateStageAsync(QualityStage row, CancellationToken ct = default);
    Task AddStageDependencyAsync(QualityStageDependency row, CancellationToken ct = default);
    Task RemoveStageDependencyAsync(QualityStageDependency row, CancellationToken ct = default);

    Task<List<QualityInspectionTemplate>> ListTemplatesAsync(Guid orgId, string? query, string? status, CancellationToken ct = default);
    Task<QualityInspectionTemplate?> GetTemplateAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<QualityInspectionTemplate?> GetTemplateByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<List<QualityInspectionTemplateVersion>> ListTemplateVersionsAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<QualityInspectionTemplateVersion?> GetTemplateVersionAsync(Guid orgId, Guid templateVersionId, CancellationToken ct = default);
    Task AddTemplateAsync(QualityInspectionTemplate row, CancellationToken ct = default);
    Task UpdateTemplateAsync(QualityInspectionTemplate row, CancellationToken ct = default);
    Task AddTemplateVersionAsync(QualityInspectionTemplateVersion row, CancellationToken ct = default);
    Task UpdateTemplateVersionAsync(QualityInspectionTemplateVersion row, CancellationToken ct = default);

    Task<List<QualityPlan>> ListPlansAsync(Guid orgId, string? query, string? status, CancellationToken ct = default);
    Task<QualityPlan?> GetPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task<QualityPlan?> GetPlanByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<List<QualityPlanVersion>> ListPlanVersionsAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task<QualityPlanVersion?> GetPlanVersionAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default);
    Task<List<QualityPlanVersion>> ListPublishedPlanVersionsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<QualityPlanApplicabilityRule>> ListPlanRulesAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default);
    Task AddPlanAsync(QualityPlan row, CancellationToken ct = default);
    Task UpdatePlanAsync(QualityPlan row, CancellationToken ct = default);
    Task AddPlanVersionAsync(QualityPlanVersion row, CancellationToken ct = default);
    Task UpdatePlanVersionAsync(QualityPlanVersion row, CancellationToken ct = default);
    Task AddPlanRuleAsync(QualityPlanApplicabilityRule row, CancellationToken ct = default);
    Task RemovePlanRulesAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default);

    Task<(List<QualityPlanInspection> Items, int Total)> SearchInspectionsAsync(
        Guid orgId, Guid? caseId, Guid? assignedTo, Guid? planVersionId, string? status,
        string? stageCode, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int page, int pageSize,
        CancellationToken ct = default);
    Task<List<QualityPlanInspection>> ListInspectionsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<QualityPlanInspection>> ListInspectionsByOriginalAsync(Guid orgId, Guid originalInspectionId, CancellationToken ct = default);
    Task<List<QualityPlanInspection>> ListInspectionsForAnalyticsAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
    Task<QualityPlanInspection?> GetInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task<QualityPlanInspection?> FindInspectionByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task AddInspectionAsync(QualityPlanInspection row, CancellationToken ct = default);
    Task UpdateInspectionAsync(QualityPlanInspection row, CancellationToken ct = default);
    Task<List<QualityPlanInspectionResult>> ListResultsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task AddResultAsync(QualityPlanInspectionResult row, CancellationToken ct = default);
    Task UpdateResultAsync(QualityPlanInspectionResult row, CancellationToken ct = default);
    Task RemoveResultsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task<List<QualityPlanInspectionEvidence>> ListEvidenceAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task<QualityPlanInspectionEvidence?> GetEvidenceAsync(Guid orgId, Guid evidenceId, CancellationToken ct = default);
    Task AddEvidenceAsync(QualityPlanInspectionEvidence row, CancellationToken ct = default);
    Task<List<QualityInspectionAssignmentHistory>> ListAssignmentsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task AddAssignmentHistoryAsync(QualityInspectionAssignmentHistory row, CancellationToken ct = default);

    Task<(List<QualityPlanNonconformance> Items, int Total)> SearchNcrsAsync(
        Guid orgId, Guid? caseId, Guid? inspectionId, string? status, string? severity,
        int page, int pageSize, CancellationToken ct = default);
    Task<QualityPlanNonconformance?> GetNcrAsync(Guid orgId, Guid ncrId, CancellationToken ct = default);
    Task<QualityPlanNonconformance?> FindNcrByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<List<QualityPlanNonconformance>> ListNcrsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<QualityPlanNonconformance>> ListNcrsForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task<List<QualityPlanNonconformance>> ListNcrsForAnalyticsAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
    Task AddNcrAsync(QualityPlanNonconformance row, CancellationToken ct = default);
    Task UpdateNcrAsync(QualityPlanNonconformance row, CancellationToken ct = default);

    Task<(List<QualityPlanHold> Items, int Total)> SearchHoldsAsync(
        Guid orgId, Guid? caseId, string? status, bool blockingOnly, int page, int pageSize, CancellationToken ct = default);
    Task<QualityPlanHold?> GetHoldAsync(Guid orgId, Guid holdId, CancellationToken ct = default);
    Task<QualityPlanHold?> FindBlockingHoldForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task<List<QualityPlanHold>> ListBlockingHoldsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<QualityPlanHold>> ListAllBlockingHoldsAsync(Guid orgId, CancellationToken ct = default);
    Task AddHoldAsync(QualityPlanHold row, CancellationToken ct = default);
    Task UpdateHoldAsync(QualityPlanHold row, CancellationToken ct = default);

    Task<QualityCaseContextFacts?> LoadCaseContextAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetMemberNamesAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetCaseNumbersAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default);
}
