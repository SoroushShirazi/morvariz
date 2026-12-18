// Module 08: EF Core implementation of CAPA persistence. Every query explicitly
// binds OrgId so misset tenant scope cannot cross organizations; updates use the
// same tracked-or-attach pattern as Module 07. RowVersion tokens enforce concurrency.

using DentalLab.Application.Capa.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Capa.Stores;

public sealed class EfCapaStore(OperationsDbContext db) : ICapaStore
{
    private void ApplyUpdate<T>(DbSet<T> set, T incoming, Func<T, object> keySelector) where T : class
    {
        var key = keySelector(incoming);
        var tracked = set.Local.FirstOrDefault(e => Equals(keySelector(e), key));
        if (tracked is not null && !ReferenceEquals(tracked, incoming))
        {
            db.Entry(tracked).CurrentValues.SetValues(incoming);
            if (db.Entry(tracked).State == EntityState.Unchanged)
                db.Entry(tracked).State = EntityState.Modified;
        }
        else if (db.Entry(incoming).State == EntityState.Detached)
        {
            set.Update(incoming);
        }
    }

    // ---- Settings / classifications / risk models ----
    public Task<CapaSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaSettings.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId, ct);
    public Task AddSettingsAsync(CapaSettings row, CancellationToken ct = default) { db.CapaSettings.Add(row); return Task.CompletedTask; }
    public Task UpdateSettingsAsync(CapaSettings row, CancellationToken ct = default) { ApplyUpdate(db.CapaSettings, row, x => x.OrgId); return Task.CompletedTask; }

    public Task<List<CapaClassification>> ListClassificationsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.CapaClassifications.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }
    public Task<CapaClassification?> GetClassificationAsync(Guid orgId, Guid classificationId, CancellationToken ct = default) =>
        db.CapaClassifications.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ClassificationId == classificationId, ct);
    public Task<CapaClassification?> GetClassificationByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.CapaClassifications.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == code, ct);
    public Task AddClassificationAsync(CapaClassification row, CancellationToken ct = default) { db.CapaClassifications.Add(row); return Task.CompletedTask; }
    public Task UpdateClassificationAsync(CapaClassification row, CancellationToken ct = default) { ApplyUpdate(db.CapaClassifications, row, x => x.ClassificationId); return Task.CompletedTask; }

    public Task<List<CapaRiskModel>> ListRiskModelsAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.CapaRiskModels.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.Code).ThenByDescending(x => x.Version).ToListAsync(ct);
    }
    public Task<CapaRiskModel?> GetRiskModelAsync(Guid orgId, Guid riskModelId, CancellationToken ct = default) =>
        db.CapaRiskModels.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.RiskModelId == riskModelId, ct);
    public Task<CapaRiskModel?> GetRiskModelByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.CapaRiskModels.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.Code == code)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task AddRiskModelAsync(CapaRiskModel row, CancellationToken ct = default) { db.CapaRiskModels.Add(row); return Task.CompletedTask; }
    public Task UpdateRiskModelAsync(CapaRiskModel row, CancellationToken ct = default) { ApplyUpdate(db.CapaRiskModels, row, x => x.RiskModelId); return Task.CompletedTask; }

    // ---- CAPA root ----
    public async Task<(List<CapaRecord> Items, int Total)> SearchCapasAsync(
        Guid orgId, string? query, string? status, string? classification, string? riskCategory,
        string? priority, Guid? ownerMembershipId, Guid? departmentOrgUnitId, Guid? workCenterId,
        Guid? branchId, string? sourceType, DateOnly? createdFrom, DateOnly? createdTo, DateOnly? dueFrom, DateOnly? dueTo,
        bool overdueOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.CapaRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (branchId.HasValue) q = q.Where(x => x.BranchId == null || x.BranchId == branchId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(x => x.Title.Contains(needle) || x.Reference.Contains(needle) || x.ClassificationCode.Contains(needle));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status, "Open", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => CapaStatuses.OpenStatuses.Contains(x.Status));
            else
            {
                var norm = CapaStatuses.All.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
                if (norm is null) q = q.Where(x => false);
                else q = q.Where(x => x.Status == norm);
            }
        }
        if (!string.IsNullOrWhiteSpace(classification))
        {
            var c = classification.Trim();
            q = q.Where(x => x.ClassificationCode == c);
        }
        if (!string.IsNullOrWhiteSpace(riskCategory))
        {
            var r = CapaRiskCategories.All.FirstOrDefault(x => string.Equals(x, riskCategory.Trim(), StringComparison.OrdinalIgnoreCase));
            if (r is null) q = q.Where(x => false);
            else q = q.Where(x => x.CurrentRiskCategory == r || (x.CurrentRiskCategory == null && x.InitialRiskCategory == r));
        }
        if (!string.IsNullOrWhiteSpace(priority))
        {
            var p = CapaPriorities.All.FirstOrDefault(x => string.Equals(x, priority.Trim(), StringComparison.OrdinalIgnoreCase));
            if (p is null) q = q.Where(x => false);
            else q = q.Where(x => x.Priority == p);
        }
        if (ownerMembershipId.HasValue) q = q.Where(x => x.OwnerMembershipId == ownerMembershipId);
        if (departmentOrgUnitId.HasValue) q = q.Where(x => x.DepartmentOrgUnitId == departmentOrgUnitId);
        if (workCenterId.HasValue) q = q.Where(x => x.WorkCenterId == workCenterId);
        if (!string.IsNullOrWhiteSpace(sourceType))
            q = q.Where(x => db.CapaSourceReferences.IgnoreQueryFilters()
                .Any(s => s.OrgId == orgId && s.CapaId == x.CapaId && s.SourceType == sourceType));
        if (createdFrom.HasValue)
        {
            var from = new DateTimeOffset(createdFrom.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(x => x.CreatedAtUtc >= from);
        }
        if (createdTo.HasValue)
        {
            var to = new DateTimeOffset(createdTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(x => x.CreatedAtUtc < to);
        }
        if (dueFrom.HasValue) q = q.Where(x => x.TargetCompletionDate >= dueFrom);
        if (dueTo.HasValue) q = q.Where(x => x.TargetCompletionDate <= dueTo);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (overdueOnly)
            q = q.Where(x => x.TargetCompletionDate != null && x.TargetCompletionDate < today
                && CapaStatuses.OpenStatuses.Contains(x.Status));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc)
            .ThenBy(x => x.CapaId)
            .Skip((Math.Max(1, page) - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }
    public Task<CapaRecord?> GetCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaRecords.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CapaId == capaId, ct);
    public Task<CapaRecord?> GetCapaByReferenceAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.CapaRecords.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Reference == reference, ct);
    public Task AddCapaAsync(CapaRecord row, CancellationToken ct = default) { db.CapaRecords.Add(row); return Task.CompletedTask; }
    public Task UpdateCapaAsync(CapaRecord row, CancellationToken ct = default) { ApplyUpdate(db.CapaRecords, row, x => x.CapaId); return Task.CompletedTask; }
    public Task<List<CapaRecord>> ListAllCapasAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

    public async Task<Dictionary<Guid, string>> GetMemberNamesAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default)
    {
        var ids = membershipIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        var members = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && ids.Contains(m.MembershipId)).ToListAsync(ct);
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var byUser = users.ToDictionary(u => u.Id);
        var result = new Dictionary<Guid, string>();
        foreach (var m in members)
        {
            byUser.TryGetValue(m.UserId, out var u);
            result[m.MembershipId] = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email
                : m.MembershipId.ToString("N")[..8];
        }
        return result;
    }

    public async Task<Dictionary<Guid, string>> GetCaseNumbersAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default)
    {
        var ids = caseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && ids.Contains(c.CaseId))
            .ToDictionaryAsync(c => c.CaseId, c => c.CaseNumber, ct);
    }

    public Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.OrgId == orgId && m.MembershipId == membershipId && m.Status == Domain.Identity.MembershipStatus.Active, ct);

    // ---- Problem statement, sources, related incidents, history, scope, impact ----
    public Task<CapaProblemStatement?> GetLatestProblemStatementAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaProblemStatements.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task<List<CapaProblemStatement>> ListProblemStatementsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaProblemStatements.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
    public Task AddProblemStatementAsync(CapaProblemStatement row, CancellationToken ct = default) { db.CapaProblemStatements.Add(row); return Task.CompletedTask; }

    public Task<List<CapaSourceReference>> ListSourcesAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaSourceReferences.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.LinkedAtUtc).ToListAsync(ct);
    public Task<List<CapaSourceReference>> ListSourcesForCapasAsync(Guid orgId, IReadOnlyCollection<Guid> capaIds, CancellationToken ct = default)
    {
        var ids = capaIds.Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<CapaSourceReference>());
        return db.CapaSourceReferences.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && ids.Contains(x.CapaId)).ToListAsync(ct);
    }
    public Task<CapaSourceReference?> GetSourceAsync(Guid orgId, Guid capaId, Guid sourceRefId, CancellationToken ct = default) =>
        db.CapaSourceReferences.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CapaId == capaId && x.SourceRefId == sourceRefId, ct);
    public Task AddSourceAsync(CapaSourceReference row, CancellationToken ct = default) { db.CapaSourceReferences.Add(row); return Task.CompletedTask; }
    public Task RemoveSourceAsync(CapaSourceReference row, CancellationToken ct = default)
    {
        var tracked = db.CapaSourceReferences.Local.FirstOrDefault(x => x.SourceRefId == row.SourceRefId);
        if (tracked is not null) db.CapaSourceReferences.Remove(tracked);
        else db.CapaSourceReferences.Remove(row);
        return Task.CompletedTask;
    }
    public async Task<CapaSourceConflict?> FindActiveCapaForSourceAsync(Guid orgId, string sourceType, Guid sourceId, Guid? excludeCapaId, CancellationToken ct = default)
    {
        var rows = await (from s in db.CapaSourceReferences.IgnoreQueryFilters()
                          join c in db.CapaRecords.IgnoreQueryFilters() on s.CapaId equals c.CapaId
                          where s.OrgId == orgId && c.OrgId == orgId && s.SourceType == sourceType && s.SourceId == sourceId
                                && (excludeCapaId == null || s.CapaId != excludeCapaId)
                                && CapaStatuses.OpenStatuses.Contains(c.Status)
                          orderby s.LinkedAtUtc descending
                          select new { c.CapaId, c.Reference, c.Status }).Take(1).ToListAsync(ct);
        var row = rows.FirstOrDefault();
        if (row is not null) return new CapaSourceConflict(row.CapaId, row.Reference, row.Status);
        // A suggested or confirmed related-incident link on an active CAPA also prevents accidental duplicate initiation.
        var related = await (from s in db.CapaRelatedIncidents.IgnoreQueryFilters()
                             join c in db.CapaRecords.IgnoreQueryFilters() on s.CapaId equals c.CapaId
                             where s.OrgId == orgId && c.OrgId == orgId && s.SourceType == sourceType
                                   && s.SourceId == sourceId && s.State != CapaRelatedIncidentStates.Rejected
                                   && (excludeCapaId == null || s.CapaId != excludeCapaId)
                                   && CapaStatuses.OpenStatuses.Contains(c.Status)
                             orderby s.CreatedAtUtc descending
                             select new { c.CapaId, c.Reference, c.Status }).Take(1).ToListAsync(ct);
        var rel = related.FirstOrDefault();
        return rel is null ? null : new CapaSourceConflict(rel.CapaId, rel.Reference, rel.Status);
    }

    public Task<List<CapaRelatedIncident>> ListRelatedIncidentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaRelatedIncidents.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<CapaRelatedIncident?> GetRelatedIncidentAsync(Guid orgId, Guid relationId, CancellationToken ct = default) =>
        db.CapaRelatedIncidents.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.RelationId == relationId, ct);
    public Task<CapaRelatedIncident?> FindRelatedIncidentAsync(Guid orgId, Guid capaId, string sourceType, Guid sourceId, CancellationToken ct = default) =>
        db.CapaRelatedIncidents.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CapaId == capaId
            && x.SourceType == sourceType && x.SourceId == sourceId, ct);
    public Task AddRelatedIncidentAsync(CapaRelatedIncident row, CancellationToken ct = default) { db.CapaRelatedIncidents.Add(row); return Task.CompletedTask; }
    public Task UpdateRelatedIncidentAsync(CapaRelatedIncident row, CancellationToken ct = default) { ApplyUpdate(db.CapaRelatedIncidents, row, x => x.RelationId); return Task.CompletedTask; }
    public Task<List<CapaRelatedIncident>> ListAllRecurrencesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaRelatedIncidents.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);

    public Task<List<CapaStatusHistory>> ListStatusHistoryAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaStatusHistories.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.HistoryId).ToListAsync(ct);
    public Task AddStatusHistoryAsync(CapaStatusHistory row, CancellationToken ct = default) { db.CapaStatusHistories.Add(row); return Task.CompletedTask; }
    public Task<List<CapaStatusHistory>> ListAllStatusHistoriesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaStatusHistories.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);

    public Task<List<CapaScopeAssessment>> ListScopeAssessmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaScopeAssessments.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
    public Task<CapaScopeAssessment?> GetLatestScopeAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaScopeAssessments.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task AddScopeAssessmentAsync(CapaScopeAssessment row, CancellationToken ct = default) { db.CapaScopeAssessments.Add(row); return Task.CompletedTask; }

    public Task<List<CapaImpactAssessment>> ListImpactsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaImpactAssessments.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
    public Task AddImpactAssessmentAsync(CapaImpactAssessment row, CancellationToken ct = default) { db.CapaImpactAssessments.Add(row); return Task.CompletedTask; }

    // ---- Containment ----
    public Task<List<CapaContainmentAction>> ListContainmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaContainmentActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<CapaContainmentAction?> GetContainmentAsync(Guid orgId, Guid containmentId, CancellationToken ct = default) =>
        db.CapaContainmentActions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ContainmentId == containmentId, ct);
    public Task AddContainmentAsync(CapaContainmentAction row, CancellationToken ct = default) { db.CapaContainmentActions.Add(row); return Task.CompletedTask; }
    public Task UpdateContainmentAsync(CapaContainmentAction row, CancellationToken ct = default) { ApplyUpdate(db.CapaContainmentActions, row, x => x.ContainmentId); return Task.CompletedTask; }
    public Task<List<CapaContainmentAction>> ListOpenContainmentsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaContainmentActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId
            && x.Status != CapaContainmentStatuses.Completed && x.Status != CapaContainmentStatuses.Released
            && x.Status != CapaContainmentStatuses.Rejected && x.Status != CapaContainmentStatuses.Superseded).ToListAsync(ct);
    public Task<List<CapaContainmentAction>> ListAllContainmentsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaContainmentActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<List<CapaContainmentAction>> ListDueContainmentReviewsAsync(Guid orgId, DateOnly today, CancellationToken ct = default) =>
        db.CapaContainmentActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId
            && (x.Status == CapaContainmentStatuses.Approved || x.Status == CapaContainmentStatuses.InProgress || x.Status == CapaContainmentStatuses.Completed)
            && x.NextReviewDate != null && x.NextReviewDate <= today).ToListAsync(ct);

    // ---- Risk assessments ----
    public Task<List<CapaRiskAssessment>> ListRiskAssessmentsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaRiskAssessments.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.AssessedAtUtc).ToListAsync(ct);
    public Task<CapaRiskAssessment?> GetRiskAssessmentAsync(Guid orgId, Guid assessmentId, CancellationToken ct = default) =>
        db.CapaRiskAssessments.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.AssessmentId == assessmentId, ct);
    public Task AddRiskAssessmentAsync(CapaRiskAssessment row, CancellationToken ct = default) { db.CapaRiskAssessments.Add(row); return Task.CompletedTask; }
    public Task UpdateRiskAssessmentAsync(CapaRiskAssessment row, CancellationToken ct = default) { ApplyUpdate(db.CapaRiskAssessments, row, x => x.AssessmentId); return Task.CompletedTask; }

    // ---- Investigation / participants / activities / findings ----
    public Task<List<CapaInvestigation>> ListInvestigationsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaInvestigations.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<List<CapaInvestigation>> ListAllInvestigationsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaInvestigations.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaInvestigation?> GetInvestigationAsync(Guid orgId, Guid investigationId, CancellationToken ct = default) =>
        db.CapaInvestigations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.InvestigationId == investigationId, ct);
    public Task<CapaInvestigation?> GetLatestInvestigationAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaInvestigations.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
    public Task AddInvestigationAsync(CapaInvestigation row, CancellationToken ct = default) { db.CapaInvestigations.Add(row); return Task.CompletedTask; }
    public Task UpdateInvestigationAsync(CapaInvestigation row, CancellationToken ct = default) { ApplyUpdate(db.CapaInvestigations, row, x => x.InvestigationId); return Task.CompletedTask; }

    public Task<List<CapaInvestigationParticipant>> ListParticipantsAsync(Guid orgId, Guid investigationId, CancellationToken ct = default) =>
        db.CapaInvestigationParticipants.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.InvestigationId == investigationId)
            .OrderBy(x => x.AddedAtUtc).ToListAsync(ct);
    public Task<CapaInvestigationParticipant?> GetParticipantAsync(Guid orgId, Guid participantId, CancellationToken ct = default) =>
        db.CapaInvestigationParticipants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ParticipantId == participantId, ct);
    public Task AddParticipantAsync(CapaInvestigationParticipant row, CancellationToken ct = default) { db.CapaInvestigationParticipants.Add(row); return Task.CompletedTask; }
    public Task RemoveParticipantAsync(CapaInvestigationParticipant row, CancellationToken ct = default)
    {
        var tracked = db.CapaInvestigationParticipants.Local.FirstOrDefault(x => x.ParticipantId == row.ParticipantId);
        if (tracked is not null) db.CapaInvestigationParticipants.Remove(tracked);
        else db.CapaInvestigationParticipants.Remove(row);
        return Task.CompletedTask;
    }

    public Task<List<CapaInvestigationActivity>> ListActivitiesAsync(Guid orgId, Guid investigationId, CancellationToken ct = default) =>
        db.CapaInvestigationActivities.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.InvestigationId == investigationId)
            .OrderBy(x => x.PerformedAtUtc).ToListAsync(ct);
    public Task AddActivityAsync(CapaInvestigationActivity row, CancellationToken ct = default) { db.CapaInvestigationActivities.Add(row); return Task.CompletedTask; }

    public Task<List<CapaFinding>> ListFindingsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaFindings.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<CapaFinding?> GetFindingAsync(Guid orgId, Guid findingId, CancellationToken ct = default) =>
        db.CapaFindings.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.FindingId == findingId, ct);
    public Task AddFindingAsync(CapaFinding row, CancellationToken ct = default) { db.CapaFindings.Add(row); return Task.CompletedTask; }
    public Task UpdateFindingAsync(CapaFinding row, CancellationToken ct = default) { ApplyUpdate(db.CapaFindings, row, x => x.FindingId); return Task.CompletedTask; }

    // ---- Evidence ----
    public Task<List<CapaEvidence>> ListEvidenceAsync(Guid orgId, Guid capaId, Guid? investigationId = null, Guid? actionId = null, CancellationToken ct = default)
    {
        var q = db.CapaEvidence.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId);
        if (investigationId.HasValue) q = q.Where(x => x.InvestigationId == investigationId);
        if (actionId.HasValue) q = q.Where(x => x.ActionId == actionId);
        return q.OrderBy(x => x.UploadedAtUtc).ToListAsync(ct);
    }
    public Task<CapaEvidence?> GetEvidenceAsync(Guid orgId, Guid evidenceId, CancellationToken ct = default) =>
        db.CapaEvidence.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.EvidenceId == evidenceId, ct);
    public Task<List<CapaEvidence>> ListEvidenceByIdsAsync(Guid orgId, IReadOnlyCollection<Guid> evidenceIds, CancellationToken ct = default)
    {
        var ids = evidenceIds.Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<CapaEvidence>());
        return db.CapaEvidence.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && ids.Contains(x.EvidenceId)).ToListAsync(ct);
    }
    public Task AddEvidenceAsync(CapaEvidence row, CancellationToken ct = default) { db.CapaEvidence.Add(row); return Task.CompletedTask; }
    public Task UpdateEvidenceAsync(CapaEvidence row, CancellationToken ct = default) { ApplyUpdate(db.CapaEvidence, row, x => x.EvidenceId); return Task.CompletedTask; }

    // ---- RCA analyses / root causes / contributing factors ----
    public Task<List<CapaRcaAnalysis>> ListAnalysesAsync(Guid orgId, Guid investigationId, CancellationToken ct = default) =>
        db.CapaRcaAnalyses.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.InvestigationId == investigationId)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<CapaRcaAnalysis?> GetAnalysisAsync(Guid orgId, Guid analysisId, CancellationToken ct = default) =>
        db.CapaRcaAnalyses.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.AnalysisId == analysisId, ct);
    public Task AddAnalysisAsync(CapaRcaAnalysis row, CancellationToken ct = default) { db.CapaRcaAnalyses.Add(row); return Task.CompletedTask; }
    public Task UpdateAnalysisAsync(CapaRcaAnalysis row, CancellationToken ct = default) { ApplyUpdate(db.CapaRcaAnalyses, row, x => x.AnalysisId); return Task.CompletedTask; }

    public Task<List<CapaRootCause>> ListRootCausesAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaRootCauses.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.ProposedAtUtc).ToListAsync(ct);
    public Task<CapaRootCause?> GetRootCauseAsync(Guid orgId, Guid rootCauseId, CancellationToken ct = default) =>
        db.CapaRootCauses.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.RootCauseId == rootCauseId, ct);
    public Task AddRootCauseAsync(CapaRootCause row, CancellationToken ct = default) { db.CapaRootCauses.Add(row); return Task.CompletedTask; }
    public Task UpdateRootCauseAsync(CapaRootCause row, CancellationToken ct = default) { ApplyUpdate(db.CapaRootCauses, row, x => x.RootCauseId); return Task.CompletedTask; }
    public Task<List<CapaRootCause>> ListAllRootCausesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaRootCauses.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);

    public Task<List<CapaContributingFactor>> ListContributingFactorsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaContributingFactors.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<List<CapaContributingFactor>> ListAllContributingFactorsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaContributingFactors.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaContributingFactor?> GetContributingFactorAsync(Guid orgId, Guid factorId, CancellationToken ct = default) =>
        db.CapaContributingFactors.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.FactorId == factorId, ct);
    public Task AddContributingFactorAsync(CapaContributingFactor row, CancellationToken ct = default) { db.CapaContributingFactors.Add(row); return Task.CompletedTask; }
    public Task UpdateContributingFactorAsync(CapaContributingFactor row, CancellationToken ct = default) { ApplyUpdate(db.CapaContributingFactors, row, x => x.FactorId); return Task.CompletedTask; }

    // ---- Actions / approvals / dependencies / history / extensions ----
    public Task<List<CapaAction>> ListActionsAsync(Guid orgId, Guid capaId, string? type = null, CancellationToken ct = default)
    {
        var q = db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId);
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(x => x.Type == type);
        return q.OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public Task<List<CapaAction>> ListActionsForCapasAsync(Guid orgId, IReadOnlyCollection<Guid> capaIds, CancellationToken ct = default)
    {
        var ids = capaIds.Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<CapaAction>());
        return db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && ids.Contains(x.CapaId)).ToListAsync(ct);
    }
    public Task<CapaAction?> GetActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default) =>
        db.CapaActions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ActionId == actionId, ct);
    public Task AddActionAsync(CapaAction row, CancellationToken ct = default) { db.CapaActions.Add(row); return Task.CompletedTask; }
    public Task UpdateActionAsync(CapaAction row, CancellationToken ct = default) { ApplyUpdate(db.CapaActions, row, x => x.ActionId); return Task.CompletedTask; }
    public Task<List<CapaAction>> ListAllActionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<List<CapaAction>> ListOpenActionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId
            && CapaActionStatuses.OpenStatuses.Contains(x.Status)).ToListAsync(ct);
    public Task<List<CapaActionApproval>> ListActionApprovalsAsync(Guid orgId, Guid actionId, CancellationToken ct = default) =>
        db.CapaActionApprovals.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.ActionId == actionId)
            .OrderBy(x => x.DecidedAtUtc).ToListAsync(ct);
    public Task<List<CapaActionApproval>> ListActionApprovalsForCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        (from a in db.CapaActionApprovals.IgnoreQueryFilters().AsNoTracking()
         join act in db.CapaActions.IgnoreQueryFilters() on a.ActionId equals act.ActionId
         where a.OrgId == orgId && act.OrgId == orgId && act.CapaId == capaId
         select a).ToListAsync(ct);
    public Task AddActionApprovalAsync(CapaActionApproval row, CancellationToken ct = default) { db.CapaActionApprovals.Add(row); return Task.CompletedTask; }
    public Task<List<CapaActionDependency>> ListDependenciesForCapaAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        (from d in db.CapaActionDependencies.IgnoreQueryFilters().AsNoTracking()
         join a in db.CapaActions.IgnoreQueryFilters() on d.ActionId equals a.ActionId
         where d.OrgId == orgId && a.OrgId == orgId && a.CapaId == capaId
         select d).ToListAsync(ct);
    public Task<List<CapaActionDependency>> ListDependenciesForActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default) =>
        db.CapaActionDependencies.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.ActionId == actionId).ToListAsync(ct);
    public Task<CapaActionDependency?> GetDependencyAsync(Guid orgId, Guid dependencyId, CancellationToken ct = default) =>
        db.CapaActionDependencies.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.DependencyId == dependencyId, ct);
    public Task AddDependencyAsync(CapaActionDependency row, CancellationToken ct = default) { db.CapaActionDependencies.Add(row); return Task.CompletedTask; }
    public Task RemoveDependencyAsync(CapaActionDependency row, CancellationToken ct = default)
    {
        var tracked = db.CapaActionDependencies.Local.FirstOrDefault(x => x.DependencyId == row.DependencyId);
        if (tracked is not null) db.CapaActionDependencies.Remove(tracked);
        else db.CapaActionDependencies.Remove(row);
        return Task.CompletedTask;
    }
    public Task<List<CapaActionHistory>> ListActionHistoryAsync(Guid orgId, Guid actionId, CancellationToken ct = default) =>
        db.CapaActionHistories.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.ActionId == actionId)
            .OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.HistoryId).ToListAsync(ct);
    public Task AddActionHistoryAsync(CapaActionHistory row, CancellationToken ct = default) { db.CapaActionHistories.Add(row); return Task.CompletedTask; }
    public Task<List<CapaDeadlineExtension>> ListDeadlineExtensionsAsync(Guid orgId, Guid actionId, CancellationToken ct = default) =>
        db.CapaDeadlineExtensions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.ActionId == actionId)
            .OrderBy(x => x.RequestedAtUtc).ToListAsync(ct);
    public Task<List<CapaDeadlineExtension>> ListAllDeadlineExtensionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaDeadlineExtensions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaDeadlineExtension?> GetDeadlineExtensionAsync(Guid orgId, Guid extensionId, CancellationToken ct = default) =>
        db.CapaDeadlineExtensions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ExtensionId == extensionId, ct);
    public Task AddDeadlineExtensionAsync(CapaDeadlineExtension row, CancellationToken ct = default) { db.CapaDeadlineExtensions.Add(row); return Task.CompletedTask; }
    public Task UpdateDeadlineExtensionAsync(CapaDeadlineExtension row, CancellationToken ct = default) { ApplyUpdate(db.CapaDeadlineExtensions, row, x => x.ExtensionId); return Task.CompletedTask; }

    // ---- Effectiveness / recurrence / closure / reopening / collaboration ----
    public Task<List<CapaEffectivenessPlan>> ListEffectivenessPlansAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaEffectivenessPlans.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<List<CapaEffectivenessPlan>> ListAllEffectivenessPlansAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaEffectivenessPlans.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaEffectivenessPlan?> GetEffectivenessPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.CapaEffectivenessPlans.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PlanId == planId, ct);
    public Task AddEffectivenessPlanAsync(CapaEffectivenessPlan row, CancellationToken ct = default) { db.CapaEffectivenessPlans.Add(row); return Task.CompletedTask; }
    public Task UpdateEffectivenessPlanAsync(CapaEffectivenessPlan row, CancellationToken ct = default) { ApplyUpdate(db.CapaEffectivenessPlans, row, x => x.PlanId); return Task.CompletedTask; }

    public Task<List<CapaEffectivenessCheck>> ListEffectivenessChecksAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaEffectivenessChecks.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<CapaEffectivenessCheck?> GetEffectivenessCheckAsync(Guid orgId, Guid checkId, CancellationToken ct = default) =>
        db.CapaEffectivenessChecks.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CheckId == checkId, ct);
    public Task AddEffectivenessCheckAsync(CapaEffectivenessCheck row, CancellationToken ct = default) { db.CapaEffectivenessChecks.Add(row); return Task.CompletedTask; }
    public Task UpdateEffectivenessCheckAsync(CapaEffectivenessCheck row, CancellationToken ct = default) { ApplyUpdate(db.CapaEffectivenessChecks, row, x => x.CheckId); return Task.CompletedTask; }
    public Task<List<CapaEffectivenessCheck>> ListAllEffectivenessChecksAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaEffectivenessChecks.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<List<CapaEffectivenessCheck>> ListPendingEffectivenessChecksAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaEffectivenessChecks.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId
            && (x.Status == "Draft" || x.Status == "Submitted")).ToListAsync(ct);

    public Task<List<CapaRecurrenceMonitor>> ListRecurrenceMonitorsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaRecurrenceMonitors.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<List<CapaRecurrenceMonitor>> ListAllRecurrenceMonitorsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaRecurrenceMonitors.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaRecurrenceMonitor?> GetRecurrenceMonitorAsync(Guid orgId, Guid monitorId, CancellationToken ct = default) =>
        db.CapaRecurrenceMonitors.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.MonitorId == monitorId, ct);
    public Task AddRecurrenceMonitorAsync(CapaRecurrenceMonitor row, CancellationToken ct = default) { db.CapaRecurrenceMonitors.Add(row); return Task.CompletedTask; }
    public Task UpdateRecurrenceMonitorAsync(CapaRecurrenceMonitor row, CancellationToken ct = default) { ApplyUpdate(db.CapaRecurrenceMonitors, row, x => x.MonitorId); return Task.CompletedTask; }
    public Task<List<CapaRecurrenceMonitor>> ListActiveRecurrenceMonitorsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaRecurrenceMonitors.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.Status == CapaRecurrenceMonitorStatuses.Active).ToListAsync(ct);

    public Task<List<CapaClosureDecision>> ListClosureDecisionsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaClosureDecisions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.RequestedAtUtc).ToListAsync(ct);
    public Task<List<CapaClosureDecision>> ListAllClosureDecisionsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaClosureDecisions.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);
    public Task<CapaClosureDecision?> GetClosureDecisionAsync(Guid orgId, Guid decisionId, CancellationToken ct = default) =>
        db.CapaClosureDecisions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.DecisionId == decisionId, ct);
    public Task<CapaClosureDecision?> GetPendingClosureAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaClosureDecisions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CapaId == capaId
            && x.Decision == CapaClosureDecisionTypes.Requested, ct);
    public Task AddClosureDecisionAsync(CapaClosureDecision row, CancellationToken ct = default) { db.CapaClosureDecisions.Add(row); return Task.CompletedTask; }
    public Task UpdateClosureDecisionAsync(CapaClosureDecision row, CancellationToken ct = default) { ApplyUpdate(db.CapaClosureDecisions, row, x => x.DecisionId); return Task.CompletedTask; }

    public Task<List<CapaReopeningRecord>> ListReopeningsAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaReopeningRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId)
            .OrderByDescending(x => x.ReopenedAtUtc).ToListAsync(ct);
    public Task AddReopeningAsync(CapaReopeningRecord row, CancellationToken ct = default) { db.CapaReopeningRecords.Add(row); return Task.CompletedTask; }
    public Task<List<CapaReopeningRecord>> ListAllReopeningsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CapaReopeningRecords.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).ToListAsync(ct);

    public Task<List<CapaCollaborationLink>> ListCollaborationLinksAsync(Guid orgId, Guid capaId, CancellationToken ct = default) =>
        db.CapaCollaborationLinks.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CapaId == capaId).ToListAsync(ct);
    public Task AddCollaborationLinkAsync(CapaCollaborationLink row, CancellationToken ct = default) { db.CapaCollaborationLinks.Add(row); return Task.CompletedTask; }
}
