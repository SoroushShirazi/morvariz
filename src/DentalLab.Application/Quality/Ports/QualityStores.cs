// Batch87: quality ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality.Ports;

public interface IQualityTemplateStore
{
    Task<QualityTemplate?> GetAsync(Guid templateId, CancellationToken ct = default);
    Task<QualityTemplate?> GetByTitleAsync(Guid orgId, string title, CancellationToken ct = default);
    Task<List<QualityTemplate>> SearchAsync(Guid orgId, string? query, string? category, int cap, CancellationToken ct = default);
    Task AddAsync(QualityTemplate template, CancellationToken ct = default);
    Task UpdateAsync(QualityTemplate template, CancellationToken ct = default);
}

public interface IQualityTemplateRevisionStore
{
    Task<QualityTemplateRevision?> GetAsync(Guid revisionId, CancellationToken ct = default);
    Task<List<QualityTemplateRevision>> ListForTemplateAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task AddAsync(QualityTemplateRevision revision, CancellationToken ct = default);
}

public interface INonconformanceStore
{
    Task<Nonconformance?> GetAsync(Guid ncrId, CancellationToken ct = default);
    Task<Nonconformance?> GetByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<List<Nonconformance>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<Nonconformance>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<Nonconformance>> ListForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default);
    Task AddAsync(Nonconformance ncr, CancellationToken ct = default);
    Task UpdateAsync(Nonconformance ncr, CancellationToken ct = default);
}

public interface IQualityInvestigationStore
{
    Task<QualityInvestigation?> GetAsync(Guid investigationId, CancellationToken ct = default);
    Task<QualityInvestigation?> GetByNcrAsync(Guid orgId, Guid ncrId, CancellationToken ct = default);
    Task AddAsync(QualityInvestigation investigation, CancellationToken ct = default);
    Task UpdateAsync(QualityInvestigation investigation, CancellationToken ct = default);
}

public interface ICorrectiveActionStore
{
    Task<CorrectiveAction?> GetAsync(Guid actionId, CancellationToken ct = default);
    Task<List<CorrectiveAction>> ListForInvestigationAsync(Guid orgId, Guid investigationId, CancellationToken ct = default);
    Task<List<CorrectiveAction>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(CorrectiveAction action, CancellationToken ct = default);
    Task UpdateAsync(CorrectiveAction action, CancellationToken ct = default);
}

public interface ICapaEffectivenessReviewStore
{
    Task<CapaEffectivenessReview?> GetAsync(Guid reviewId, CancellationToken ct = default);
    Task<List<CapaEffectivenessReview>> ListForActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task AddAsync(CapaEffectivenessReview review, CancellationToken ct = default);
}

public interface IQualityHoldStore
{
    Task<QualityHold?> GetAsync(Guid holdId, CancellationToken ct = default);
    Task<List<QualityHold>> ListActiveForScopeAsync(Guid orgId, HoldScopeKind kind, Guid scopeId, CancellationToken ct = default);
    Task<List<QualityHold>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(QualityHold hold, CancellationToken ct = default);
    Task UpdateAsync(QualityHold hold, CancellationToken ct = default);
}
