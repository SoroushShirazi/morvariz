// Module 08: CAPA persistence and cross-module integration ports.
// Application owns these seams; Infrastructure implements EF queries and
// read-only validation against owning modules (no direct writes outside CAPA).

using DentalLab.Domain.Capa;

namespace DentalLab.Application.Capa.Ports;

public sealed record CapaSourceCandidate(
    string SourceType,
    Guid SourceId,
    string Reference,
    string Title,
    string Summary,
    Guid? CaseId,
    Guid? BranchId,
    string? Category,
    string? Severity,
    DateTimeOffset? OccurredAtUtc,
    IReadOnlyDictionary<string, string> Dimensions,
    string SnapshotJson);

public sealed record CapaSourceConflict(Guid CapaId, string Reference, string Status);

public sealed record CapaChangeVerification(
    bool Verified, string Status, string Summary, string? TargetReference);

public interface ICapaSourceResolver
{
    Task<CapaSourceCandidate?> ResolveAsync(
        Guid orgId, string sourceType, Guid sourceId, CancellationToken ct = default);
    Task<IReadOnlyList<CapaSourceCandidate>> SearchAsync(
        Guid orgId, string? sourceType, string? query, int limit, CancellationToken ct = default);
    Task<IReadOnlyList<CapaSourceCandidate>> SuggestRelatedAsync(
        Guid orgId, CapaSourceCandidate primary, CancellationToken ct = default);
}

public interface ICapaChangeControlVerifier
{
    Task<CapaChangeVerification> VerifyAsync(
        Guid orgId, string changeType, Guid? targetId, string? targetReference, CancellationToken ct = default);
}

public interface ICapaStore
{
    // Settings / catalog / risk models
    Task<CapaSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddSettingsAsync(CapaSettings row, CancellationToken ct = default);
    Task UpdateSettingsAsync(CapaSettings row, CancellationToken ct = default);

    Task<List<CapaClassification>> ListClassificationsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default);
    Task<CapaClassification?> GetClassificationAsync(Guid orgId, Guid classificationId, CancellationToken ct = default);
    Task<CapaClassification?> GetClassificationByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddClassificationAsync(CapaClassification row, CancellationToken ct = default);
    Task UpdateClassificationAsync(CapaClassification row, CancellationToken ct = default);

    Task<List<CapaRiskModel>> ListRiskModelsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default);
    Task<CapaRiskModel?> GetRiskModelAsync(Guid orgId, Guid riskModelId, CancellationToken ct = default);
    Task<CapaRiskModel?> GetRiskModelByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddRiskModelAsync(CapaRiskModel row, CancellationToken ct = default);
    Task UpdateRiskModelAsync(CapaRiskModel row, CancellationToken ct = default);

    // CAPA root + directory
    Task<(List<CapaRecord> Items, int Total)> SearchCapasAsync(
        Guid orgId, string? query, string? status, string? classification, string? riskCategory,
        string? priority, Guid? ownerMembershipId, Guid? departmentOrgUnitId, Guid? workCenterId,
        Guid? branchId, string? sourceType, DateOnly? createdFrom, DateOnly? createdTo, DateOnly? dueFrom, DateOnly? dueTo,
        bool overdueOnly, int page, int pageSize, CancellationToken ct = default);
    Task<CapaRecord?> GetCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaRecord?> GetCapaByReferenceAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddCapaAsync(CapaRecord row, CancellationToken ct = default);
    Task UpdateCapaAsync(CapaRecord row, CancellationToken ct = default);
    Task<List<CapaRecord>> ListAllCapasAsync(Guid orgId, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetMemberNamesAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetCaseNumbersAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default);
    Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);

    // Problem statement, sources, related incidents, history, scope, impact
    Task<CapaProblemStatement?> GetLatestProblemStatementAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaProblemStatement>> ListProblemStatementsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddProblemStatementAsync(CapaProblemStatement row, CancellationToken ct = default);

    Task<List<CapaSourceReference>> ListSourcesAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaSourceReference>> ListSourcesForCapasAsync(Guid orgId, IReadOnlyCollection<Guid> capaIds, CancellationToken ct = default);
    Task<CapaSourceReference?> GetSourceAsync(Guid orgId, Guid capaId, Guid sourceRefId, CancellationToken ct = default);
    Task AddSourceAsync(CapaSourceReference row, CancellationToken ct = default);
    Task RemoveSourceAsync(CapaSourceReference row, CancellationToken ct = default);
    Task<CapaSourceConflict?> FindActiveCapaForSourceAsync(
        Guid orgId, string sourceType, Guid sourceId, Guid? excludeCapaId, CancellationToken ct = default);

    Task<List<CapaRelatedIncident>> ListRelatedIncidentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaRelatedIncident?> GetRelatedIncidentAsync(Guid orgId, Guid relationId, CancellationToken ct = default);
    Task<CapaRelatedIncident?> FindRelatedIncidentAsync(Guid orgId, Guid capaId, string sourceType, Guid sourceId, CancellationToken ct = default);
    Task AddRelatedIncidentAsync(CapaRelatedIncident row, CancellationToken ct = default);
    Task UpdateRelatedIncidentAsync(CapaRelatedIncident row, CancellationToken ct = default);
    Task<List<CapaRelatedIncident>> ListAllRecurrencesAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaStatusHistory>> ListStatusHistoryAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddStatusHistoryAsync(CapaStatusHistory row, CancellationToken ct = default);
    Task<List<CapaStatusHistory>> ListAllStatusHistoriesAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaScopeAssessment>> ListScopeAssessmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaScopeAssessment?> GetLatestScopeAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddScopeAssessmentAsync(CapaScopeAssessment row, CancellationToken ct = default);

    Task<List<CapaImpactAssessment>> ListImpactsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddImpactAssessmentAsync(CapaImpactAssessment row, CancellationToken ct = default);

    // Containment
    Task<List<CapaContainmentAction>> ListContainmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaContainmentAction?> GetContainmentAsync(Guid orgId, Guid containmentId, CancellationToken ct = default);
    Task AddContainmentAsync(CapaContainmentAction row, CancellationToken ct = default);
    Task UpdateContainmentAsync(CapaContainmentAction row, CancellationToken ct = default);
    Task<List<CapaContainmentAction>> ListOpenContainmentsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CapaContainmentAction>> ListAllContainmentsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CapaContainmentAction>> ListDueContainmentReviewsAsync(Guid orgId, DateOnly today, CancellationToken ct = default);

    // Risk assessments
    Task<List<CapaRiskAssessment>> ListRiskAssessmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaRiskAssessment?> GetRiskAssessmentAsync(Guid orgId, Guid assessmentId, CancellationToken ct = default);
    Task AddRiskAssessmentAsync(CapaRiskAssessment row, CancellationToken ct = default);
    Task UpdateRiskAssessmentAsync(CapaRiskAssessment row, CancellationToken ct = default);

    // Investigation / participants / activities / findings
    Task<List<CapaInvestigation>> ListInvestigationsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaInvestigation>> ListAllInvestigationsAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaInvestigation?> GetInvestigationAsync(Guid orgId, Guid investigationId, CancellationToken ct = default);
    Task<CapaInvestigation?> GetLatestInvestigationAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddInvestigationAsync(CapaInvestigation row, CancellationToken ct = default);
    Task UpdateInvestigationAsync(CapaInvestigation row, CancellationToken ct = default);

    Task<List<CapaInvestigationParticipant>> ListParticipantsAsync(Guid orgId, Guid investigationId, CancellationToken ct = default);
    Task<CapaInvestigationParticipant?> GetParticipantAsync(Guid orgId, Guid participantId, CancellationToken ct = default);
    Task AddParticipantAsync(CapaInvestigationParticipant row, CancellationToken ct = default);
    Task RemoveParticipantAsync(CapaInvestigationParticipant row, CancellationToken ct = default);

    Task<List<CapaInvestigationActivity>> ListActivitiesAsync(Guid orgId, Guid investigationId, CancellationToken ct = default);
    Task AddActivityAsync(CapaInvestigationActivity row, CancellationToken ct = default);

    Task<List<CapaFinding>> ListFindingsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaFinding?> GetFindingAsync(Guid orgId, Guid findingId, CancellationToken ct = default);
    Task AddFindingAsync(CapaFinding row, CancellationToken ct = default);
    Task UpdateFindingAsync(CapaFinding row, CancellationToken ct = default);

    // Evidence
    Task<List<CapaEvidence>> ListEvidenceAsync(Guid orgId, Guid capaId, Guid? investigationId = null, Guid? actionId = null, CancellationToken ct = default);
    Task<CapaEvidence?> GetEvidenceAsync(Guid orgId, Guid evidenceId, CancellationToken ct = default);
    Task<List<CapaEvidence>> ListEvidenceByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> evidenceIds, CancellationToken ct = default);
    Task AddEvidenceAsync(CapaEvidence row, CancellationToken ct = default);
    Task UpdateEvidenceAsync(CapaEvidence row, CancellationToken ct = default);

    // RCA analyses / root causes / contributing factors
    Task<List<CapaRcaAnalysis>> ListAnalysesAsync(Guid orgId, Guid investigationId, CancellationToken ct = default);
    Task<CapaRcaAnalysis?> GetAnalysisAsync(Guid orgId, Guid analysisId, CancellationToken ct = default);
    Task AddAnalysisAsync(CapaRcaAnalysis row, CancellationToken ct = default);
    Task UpdateAnalysisAsync(CapaRcaAnalysis row, CancellationToken ct = default);

    Task<List<CapaRootCause>> ListRootCausesAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaRootCause?> GetRootCauseAsync(Guid orgId, Guid rootCauseId, CancellationToken ct = default);
    Task AddRootCauseAsync(CapaRootCause row, CancellationToken ct = default);
    Task UpdateRootCauseAsync(CapaRootCause row, CancellationToken ct = default);
    Task<List<CapaRootCause>> ListAllRootCausesAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaContributingFactor>> ListContributingFactorsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaContributingFactor>> ListAllContributingFactorsAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaContributingFactor?> GetContributingFactorAsync(Guid orgId, Guid factorId, CancellationToken ct = default);
    Task AddContributingFactorAsync(CapaContributingFactor row, CancellationToken ct = default);
    Task UpdateContributingFactorAsync(CapaContributingFactor row, CancellationToken ct = default);

    // Actions / approvals / dependencies / history / extensions
    Task<List<CapaAction>> ListActionsAsync(Guid orgId, Guid capaId, string? type = null, CancellationToken ct = default);
    Task<List<CapaAction>> ListActionsForCapasAsync(Guid orgId, IReadOnlyCollection<Guid> capaIds, CancellationToken ct = default);
    Task<CapaAction?> GetActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task AddActionAsync(CapaAction row, CancellationToken ct = default);
    Task UpdateActionAsync(CapaAction row, CancellationToken ct = default);
    Task<List<CapaAction>> ListAllActionsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CapaAction>> ListOpenActionsAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CapaActionApproval>> ListActionApprovalsAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task<List<CapaActionApproval>> ListActionApprovalsForCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddActionApprovalAsync(CapaActionApproval row, CancellationToken ct = default);
    Task<List<CapaActionDependency>> ListDependenciesForCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaActionDependency>> ListDependenciesForActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task<CapaActionDependency?> GetDependencyAsync(Guid orgId, Guid dependencyId, CancellationToken ct = default);
    Task AddDependencyAsync(CapaActionDependency row, CancellationToken ct = default);
    Task RemoveDependencyAsync(CapaActionDependency row, CancellationToken ct = default);
    Task<List<CapaActionHistory>> ListActionHistoryAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task AddActionHistoryAsync(CapaActionHistory row, CancellationToken ct = default);
    Task<List<CapaDeadlineExtension>> ListDeadlineExtensionsAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task<List<CapaDeadlineExtension>> ListAllDeadlineExtensionsAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaDeadlineExtension?> GetDeadlineExtensionAsync(Guid orgId, Guid extensionId, CancellationToken ct = default);
    Task AddDeadlineExtensionAsync(CapaDeadlineExtension row, CancellationToken ct = default);
    Task UpdateDeadlineExtensionAsync(CapaDeadlineExtension row, CancellationToken ct = default);

    // Effectiveness / recurrence / closure / reopening / collaboration
    Task<List<CapaEffectivenessPlan>> ListEffectivenessPlansAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaEffectivenessPlan>> ListAllEffectivenessPlansAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaEffectivenessPlan?> GetEffectivenessPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task AddEffectivenessPlanAsync(CapaEffectivenessPlan row, CancellationToken ct = default);
    Task UpdateEffectivenessPlanAsync(CapaEffectivenessPlan row, CancellationToken ct = default);

    Task<List<CapaEffectivenessCheck>> ListEffectivenessChecksAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<CapaEffectivenessCheck?> GetEffectivenessCheckAsync(Guid orgId, Guid checkId, CancellationToken ct = default);
    Task AddEffectivenessCheckAsync(CapaEffectivenessCheck row, CancellationToken ct = default);
    Task UpdateEffectivenessCheckAsync(CapaEffectivenessCheck row, CancellationToken ct = default);
    Task<List<CapaEffectivenessCheck>> ListAllEffectivenessChecksAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CapaEffectivenessCheck>> ListPendingEffectivenessChecksAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaRecurrenceMonitor>> ListRecurrenceMonitorsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaRecurrenceMonitor>> ListAllRecurrenceMonitorsAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaRecurrenceMonitor?> GetRecurrenceMonitorAsync(Guid orgId, Guid monitorId, CancellationToken ct = default);
    Task AddRecurrenceMonitorAsync(CapaRecurrenceMonitor row, CancellationToken ct = default);
    Task UpdateRecurrenceMonitorAsync(CapaRecurrenceMonitor row, CancellationToken ct = default);
    Task<List<CapaRecurrenceMonitor>> ListActiveRecurrenceMonitorsAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaClosureDecision>> ListClosureDecisionsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task<List<CapaClosureDecision>> ListAllClosureDecisionsAsync(Guid orgId, CancellationToken ct = default);
    Task<CapaClosureDecision?> GetClosureDecisionAsync(Guid orgId, Guid decisionId, CancellationToken ct = default);
    Task<CapaClosureDecision?> GetPendingClosureAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddClosureDecisionAsync(CapaClosureDecision row, CancellationToken ct = default);
    Task UpdateClosureDecisionAsync(CapaClosureDecision row, CancellationToken ct = default);

    Task<List<CapaReopeningRecord>> ListReopeningsAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddReopeningAsync(CapaReopeningRecord row, CancellationToken ct = default);
    Task<List<CapaReopeningRecord>> ListAllReopeningsAsync(Guid orgId, CancellationToken ct = default);

    Task<List<CapaCollaborationLink>> ListCollaborationLinksAsync(Guid orgId, Guid capaId, CancellationToken ct = default);
    Task AddCollaborationLinkAsync(CapaCollaborationLink row, CancellationToken ct = default);
}
