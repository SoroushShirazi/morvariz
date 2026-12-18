// Module 07: EF implementation of advanced quality plan persistence.

using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Scheduling;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Quality.Stores;

public sealed class EfAdvancedQualityStore(OperationsDbContext db) : IAdvancedQualityStore
{
    private void ApplyUpdate<T>(DbSet<T> set, T incoming, Func<T, object> keySelector, EntityState updateState = EntityState.Modified)
        where T : class
    {
        var key = keySelector(incoming);
        var tracked = set.Local.FirstOrDefault(e => Equals(keySelector(e), key));
        if (tracked is not null && !ReferenceEquals(tracked, incoming))
        {
            db.Entry(tracked).CurrentValues.SetValues(incoming);
            if (db.Entry(tracked).State == EntityState.Unchanged)
                db.Entry(tracked).State = updateState;
        }
        else if (db.Entry(incoming).State == EntityState.Detached)
        {
            set.Update(incoming);
        }
    }

    public Task<QualityProgramSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.QualityProgramSettings.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId, ct);

    public Task AddSettingsAsync(QualityProgramSettings row, CancellationToken ct = default)
    {
        db.QualityProgramSettings.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateSettingsAsync(QualityProgramSettings row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityProgramSettings, row, x => x.OrgId);
        return Task.CompletedTask;
    }

    public Task<List<QualityStage>> ListStagesAsync(Guid orgId, bool includeInactive = true, CancellationToken ct = default)
    {
        var q = db.QualityStages.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (!includeInactive) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.Sequence).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task<QualityStage?> GetStageAsync(Guid orgId, Guid stageId, CancellationToken ct = default) =>
        db.QualityStages.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.StageId == stageId, ct);

    public Task<QualityStage?> GetStageByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.QualityStages.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == code, ct);

    public Task<List<QualityStageDependency>> ListStageDependenciesAsync(Guid orgId, CancellationToken ct = default) =>
        db.QualityStageDependencies.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);

    public Task<List<QualityStageDependency>> ListStageDependenciesForStageAsync(Guid orgId, Guid stageId, CancellationToken ct = default) =>
        db.QualityStageDependencies.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.StageId == stageId).ToListAsync(ct);

    public Task<QualityStageDependency?> GetStageDependencyAsync(Guid orgId, Guid stageId, Guid prerequisiteStageId, CancellationToken ct = default) =>
        db.QualityStageDependencies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.OrgId == orgId && x.StageId == stageId && x.PrerequisiteStageId == prerequisiteStageId, ct);

    public Task AddStageAsync(QualityStage row, CancellationToken ct = default)
    {
        db.QualityStages.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateStageAsync(QualityStage row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityStages, row, x => x.StageId);
        return Task.CompletedTask;
    }

    public Task AddStageDependencyAsync(QualityStageDependency row, CancellationToken ct = default)
    {
        db.QualityStageDependencies.Add(row);
        return Task.CompletedTask;
    }

    public Task RemoveStageDependencyAsync(QualityStageDependency row, CancellationToken ct = default)
    {
        var tracked = db.QualityStageDependencies.Local.FirstOrDefault(x => x.DependencyId == row.DependencyId);
        if (tracked is not null) db.QualityStageDependencies.Remove(tracked);
        else db.QualityStageDependencies.Remove(row);
        return Task.CompletedTask;
    }

    public Task<List<QualityInspectionTemplate>> ListTemplatesAsync(Guid orgId, string? query, string? status, CancellationToken ct = default)
    {
        var q = db.QualityInspectionTemplates.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(x => x.Name.Contains(needle) || x.Code.Contains(needle));
        }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityInspectionTemplateStatus>(status, true, out var parsed))
            q = q.Where(x => x.Status == parsed);
        return q.OrderBy(x => x.Name).ThenBy(x => x.Code).Take(200).ToListAsync(ct);
    }

    public Task<QualityInspectionTemplate?> GetTemplateAsync(Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.QualityInspectionTemplates.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.TemplateId == templateId, ct);

    public Task<QualityInspectionTemplate?> GetTemplateByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.QualityInspectionTemplates.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == code, ct);

    public Task<List<QualityInspectionTemplateVersion>> ListTemplateVersionsAsync(Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.QualityInspectionTemplateVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.TemplateId == templateId).OrderBy(x => x.VersionNumber).ToListAsync(ct);

    public Task<QualityInspectionTemplateVersion?> GetTemplateVersionAsync(Guid orgId, Guid templateVersionId, CancellationToken ct = default) =>
        db.QualityInspectionTemplateVersions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.TemplateVersionId == templateVersionId, ct);

    public Task AddTemplateAsync(QualityInspectionTemplate row, CancellationToken ct = default)
    {
        db.QualityInspectionTemplates.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateTemplateAsync(QualityInspectionTemplate row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityInspectionTemplates, row, x => x.TemplateId);
        return Task.CompletedTask;
    }

    public Task AddTemplateVersionAsync(QualityInspectionTemplateVersion row, CancellationToken ct = default)
    {
        db.QualityInspectionTemplateVersions.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateTemplateVersionAsync(QualityInspectionTemplateVersion row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityInspectionTemplateVersions, row, x => x.TemplateVersionId);
        return Task.CompletedTask;
    }

    public Task<List<QualityPlan>> ListPlansAsync(Guid orgId, string? query, string? status, CancellationToken ct = default)
    {
        var q = db.QualityPlans.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(x => x.Name.Contains(needle) || x.Code.Contains(needle));
        }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityPlanStatus>(status, true, out var parsed))
            q = q.Where(x => x.Status == parsed);
        return q.OrderBy(x => x.Name).ThenBy(x => x.Code).Take(200).ToListAsync(ct);
    }

    public Task<QualityPlan?> GetPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.QualityPlans.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PlanId == planId, ct);

    public Task<QualityPlan?> GetPlanByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.QualityPlans.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == code, ct);

    public Task<List<QualityPlanVersion>> ListPlanVersionsAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.QualityPlanVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.PlanId == planId).OrderBy(x => x.VersionNumber).ToListAsync(ct);

    public Task<QualityPlanVersion?> GetPlanVersionAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default) =>
        db.QualityPlanVersions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PlanVersionId == planVersionId, ct);

    public Task<List<QualityPlanVersion>> ListPublishedPlanVersionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.QualityPlanVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.Status == QualityPlanStatus.Published)
            .OrderByDescending(x => x.Priority).ThenBy(x => x.PlanId).ToListAsync(ct);

    public Task<List<QualityPlanApplicabilityRule>> ListPlanRulesAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default) =>
        db.QualityPlanApplicabilityRules.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.PlanVersionId == planVersionId).OrderBy(x => x.RuleKind).ThenBy(x => x.RuleId).ToListAsync(ct);

    public Task AddPlanAsync(QualityPlan row, CancellationToken ct = default)
    {
        db.QualityPlans.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdatePlanAsync(QualityPlan row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlans, row, x => x.PlanId);
        return Task.CompletedTask;
    }

    public Task AddPlanVersionAsync(QualityPlanVersion row, CancellationToken ct = default)
    {
        db.QualityPlanVersions.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdatePlanVersionAsync(QualityPlanVersion row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlanVersions, row, x => x.PlanVersionId);
        return Task.CompletedTask;
    }

    public Task AddPlanRuleAsync(QualityPlanApplicabilityRule row, CancellationToken ct = default)
    {
        db.QualityPlanApplicabilityRules.Add(row);
        return Task.CompletedTask;
    }

    public async Task RemovePlanRulesAsync(Guid orgId, Guid planVersionId, CancellationToken ct = default)
    {
        var rows = await db.QualityPlanApplicabilityRules.IgnoreQueryFilters()
            .Where(x => x.OrgId == orgId && x.PlanVersionId == planVersionId).ToListAsync(ct);
        if (rows.Count > 0) db.QualityPlanApplicabilityRules.RemoveRange(rows);
    }

    public async Task<(List<QualityPlanInspection> Items, int Total)> SearchInspectionsAsync(
        Guid orgId, Guid? caseId, Guid? assignedTo, Guid? planVersionId, string? status,
        string? stageCode, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        if (assignedTo.HasValue) q = q.Where(x => x.AssignedInspectorMembershipId == assignedTo || x.InspectorMembershipId == assignedTo);
        if (planVersionId.HasValue) q = q.Where(x => x.PlanVersionId == planVersionId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityInspectionStatus>(status, true, out var parsedStatus))
            q = q.Where(x => x.Status == parsedStatus);
        else if (string.Equals(status, "AwaitingReview", StringComparison.OrdinalIgnoreCase))
            q = q.Where(x => x.Status == QualityInspectionStatus.UnderReview || x.Status == QualityInspectionStatus.Submitted);
        else if (string.Equals(status, "Incomplete", StringComparison.OrdinalIgnoreCase))
            q = q.Where(x => x.Status == QualityInspectionStatus.Draft || x.Status == QualityInspectionStatus.Assigned || x.Status == QualityInspectionStatus.InProgress);
        if (!string.IsNullOrWhiteSpace(stageCode)) q = q.Where(x => x.StageCode == stageCode);
        if (fromUtc.HasValue) q = q.Where(x => x.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) q = q.Where(x => x.CreatedAtUtc <= toUtc.Value);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.InspectionId)
            .Skip((Math.Max(1, page) - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<QualityPlanInspection>> ListInspectionsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.CaseId == caseId)
            .OrderBy(x => x.StageSequence).ThenByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityPlanInspection>> ListInspectionsByOriginalAsync(Guid orgId, Guid originalInspectionId, CancellationToken ct = default) =>
        db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.OriginalInspectionId == originalInspectionId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityPlanInspection>> ListInspectionsForAnalyticsAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default) =>
        db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc <= toUtc)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<QualityPlanInspection?> GetInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityPlanInspections.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.InspectionId == inspectionId, ct);

    public Task<QualityPlanInspection?> FindInspectionByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OpKey == opKey, ct);

    public Task AddInspectionAsync(QualityPlanInspection row, CancellationToken ct = default)
    {
        db.QualityPlanInspections.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateInspectionAsync(QualityPlanInspection row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlanInspections, row, x => x.InspectionId);
        return Task.CompletedTask;
    }

    public Task<List<QualityPlanInspectionResult>> ListResultsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityPlanInspectionResults.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.InspectionId == inspectionId).OrderBy(x => x.FieldCode).ToListAsync(ct);

    public Task AddResultAsync(QualityPlanInspectionResult row, CancellationToken ct = default)
    {
        db.QualityPlanInspectionResults.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateResultAsync(QualityPlanInspectionResult row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlanInspectionResults, row, x => x.ResultId);
        return Task.CompletedTask;
    }

    public async Task RemoveResultsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default)
    {
        var rows = await db.QualityPlanInspectionResults.IgnoreQueryFilters()
            .Where(x => x.OrgId == orgId && x.InspectionId == inspectionId).ToListAsync(ct);
        if (rows.Count > 0) db.QualityPlanInspectionResults.RemoveRange(rows);
    }

    public Task<List<QualityPlanInspectionEvidence>> ListEvidenceAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityPlanInspectionEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.InspectionId == inspectionId).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<QualityPlanInspectionEvidence?> GetEvidenceAsync(Guid orgId, Guid evidenceId, CancellationToken ct = default) =>
        db.QualityPlanInspectionEvidence.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == orgId && x.EvidenceId == evidenceId, ct);

    public Task AddEvidenceAsync(QualityPlanInspectionEvidence row, CancellationToken ct = default)
    {
        db.QualityPlanInspectionEvidence.Add(row);
        return Task.CompletedTask;
    }

    public Task<List<QualityInspectionAssignmentHistory>> ListAssignmentsAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityInspectionAssignmentHistories.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.InspectionId == inspectionId).OrderBy(x => x.OccurredAtUtc).ToListAsync(ct);

    public Task AddAssignmentHistoryAsync(QualityInspectionAssignmentHistory row, CancellationToken ct = default)
    {
        db.QualityInspectionAssignmentHistories.Add(row);
        return Task.CompletedTask;
    }

    public async Task<(List<QualityPlanNonconformance> Items, int Total)> SearchNcrsAsync(
        Guid orgId, Guid? caseId, Guid? inspectionId, string? status, string? severity,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        if (inspectionId.HasValue) q = q.Where(x => x.InspectionId == inspectionId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityPlanNonconformanceStatus>(status, true, out var parsed))
            q = q.Where(x => x.Status == parsed);
        if (!string.IsNullOrWhiteSpace(severity)) q = q.Where(x => x.Severity == severity);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.NcrId)
            .Skip((Math.Max(1, page) - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<QualityPlanNonconformance?> GetNcrAsync(Guid orgId, Guid ncrId, CancellationToken ct = default) =>
        db.QualityPlanNonconformances.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.NcrId == ncrId, ct);

    public Task<QualityPlanNonconformance?> FindNcrByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OpKey == opKey, ct);

    public Task<List<QualityPlanNonconformance>> ListNcrsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.CaseId == caseId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityPlanNonconformance>> ListNcrsForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.InspectionId == inspectionId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityPlanNonconformance>> ListNcrsForAnalyticsAsync(Guid orgId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default) =>
        db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc <= toUtc).ToListAsync(ct);

    public Task AddNcrAsync(QualityPlanNonconformance row, CancellationToken ct = default)
    {
        db.QualityPlanNonconformances.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateNcrAsync(QualityPlanNonconformance row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlanNonconformances, row, x => x.NcrId);
        return Task.CompletedTask;
    }

    public async Task<(List<QualityPlanHold> Items, int Total)> SearchHoldsAsync(
        Guid orgId, Guid? caseId, string? status, bool blockingOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.QualityPlanHolds.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        if (blockingOnly)
            q = q.Where(x => x.Status != QualityPlanHoldStatus.Released && x.Status != QualityPlanHoldStatus.Cancelled);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityPlanHoldStatus>(status, true, out var parsed))
            q = q.Where(x => x.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.HoldId)
            .Skip((Math.Max(1, page) - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<QualityPlanHold?> GetHoldAsync(Guid orgId, Guid holdId, CancellationToken ct = default) =>
        db.QualityPlanHolds.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.HoldId == holdId, ct);

    public Task<QualityPlanHold?> FindBlockingHoldForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.QualityPlanHolds.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.InspectionId == inspectionId
            && x.Status != QualityPlanHoldStatus.Released && x.Status != QualityPlanHoldStatus.Cancelled, ct);

    public Task<List<QualityPlanHold>> ListBlockingHoldsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.QualityPlanHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.CaseId == caseId
                && x.Status != QualityPlanHoldStatus.Released && x.Status != QualityPlanHoldStatus.Cancelled)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityPlanHold>> ListAllBlockingHoldsAsync(Guid orgId, CancellationToken ct = default) =>
        db.QualityPlanHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId
                && x.Status != QualityPlanHoldStatus.Released && x.Status != QualityPlanHoldStatus.Cancelled)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public Task AddHoldAsync(QualityPlanHold row, CancellationToken ct = default)
    {
        db.QualityPlanHolds.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateHoldAsync(QualityPlanHold row, CancellationToken ct = default)
    {
        ApplyUpdate(db.QualityPlanHolds, row, x => x.HoldId);
        return Task.CompletedTask;
    }

    public async Task<QualityCaseContextFacts?> LoadCaseContextAsync(Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var kase = await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.CaseId == caseId, ct);
        if (kase is null) return null;
        var lines = await db.CaseLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.CaseId == caseId).ToListAsync(ct);
        var catalogIds = lines.Select(l => l.CatalogItemId).Distinct().ToList();
        var catalog = catalogIds.Count == 0 ? [] : await db.CatalogItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && catalogIds.Contains(i.ItemId)).ToListAsync(ct);
        var tasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.CaseId == caseId).Select(t => t.TaskId).ToListAsync(ct);
        var operations = tasks.Count == 0 ? [] : await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && tasks.Contains(o.TaskId)).ToListAsync(ct);
        var equipmentIds = operations.Where(o => o.EquipmentId.HasValue).Select(o => o.EquipmentId!.Value).Distinct().ToList();
        var equipmentCategories = equipmentIds.Count == 0 ? [] : await db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && equipmentIds.Contains(e.EquipmentId) && e.Category != null)
            .Select(e => e.Category!).Distinct().ToListAsync(ct);
        var details = tasks.Count == 0 ? [] : await db.TaskPlanningDetails.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && tasks.Contains(d.TaskId)).ToListAsync(ct);
        var productCategories = catalog.Select(c => c.Category).Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var restorationTypes = catalog.Select(c => c.Category).Concat(catalog.Select(c => c.Name))
            .Concat(lines.Select(l => l.UnitRole ?? string.Empty))
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var materials = lines.Select(l => l.Material ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var implants = lines.Select(l => l.ImplantSystem ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var processKeys = operations.Select(o => o.Type).Where(s => !string.IsNullOrWhiteSpace(s))
            .Concat(details.Select(d => d.OperationKey ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)))
            .Concat(details.Select(d => d.OperationName ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)))
            .Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var workcells = details.Where(d => d.RequiredWorkcellId.HasValue).Select(d => d.RequiredWorkcellId!.Value)
            .Distinct().ToList();
        return new QualityCaseContextFacts(kase.CaseId, kase.CaseNumber, kase.Status.ToString(), kase.BranchId,
            productCategories, restorationTypes, materials, implants, processKeys, workcells, equipmentCategories);
    }

    public async Task<Dictionary<Guid, string>> GetMemberNamesAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default)
    {
        var ids = membershipIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        var members = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && ids.Contains(m.MembershipId)).ToListAsync(ct);
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var byUser = users.ToDictionary(u => u.Id);
        var result = new Dictionary<Guid, string>();
        foreach (var m in members)
        {
            byUser.TryGetValue(m.UserId, out var u);
            var display = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email
                : m.MembershipId.ToString("N")[..8];
            result[m.MembershipId] = display;
        }
        return result;
    }

    public async Task<Dictionary<Guid, string>> GetCaseNumbersAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default)
    {
        var ids = caseIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && ids.Contains(c.CaseId))
            .ToDictionaryAsync(c => c.CaseId, c => c.CaseNumber, ct);
    }
}
