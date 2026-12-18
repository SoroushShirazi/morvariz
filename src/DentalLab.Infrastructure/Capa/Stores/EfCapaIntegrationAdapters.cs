// Module 08: Infrastructure adapters for CAPA. Source discovery reads the owning
// module's records (never copies them into editable CAPA tables). Change control
// verifies that the owning module reports the referenced configuration as
// approved/published/active; CAPA never writes those tables directly.

using System.Text.Json;
using DentalLab.Application.Capa.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Capa.Stores;

public sealed class EfCapaSourceResolver(OperationsDbContext db) : ICapaSourceResolver
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Ref(string prefix, Guid id) => $"{prefix}-{id:N}"[..Math.Min(prefix.Length + 9, prefix.Length + 1 + 8)].ToUpperInvariant();

    public async Task<CapaSourceCandidate?> ResolveAsync(Guid orgId, string sourceType, Guid sourceId, CancellationToken ct = default)
    {
        if (sourceId == Guid.Empty) return null;
        switch (sourceType)
        {
            case CapaSourceTypes.QualityPlanInspection:
            {
                var row = await db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.InspectionId == sourceId, ct);
                if (row is null || row.Status != Domain.Quality.QualityInspectionStatus.Failed) return null;
                var failed = await db.QualityPlanInspectionResults.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.InspectionId == sourceId && x.Status == "Fail").ToListAsync(ct);
                var severity = failed.Any(f => f.Criticality == "Critical") ? "Critical"
                    : failed.Any(f => f.Criticality == "Major") ? "Major" : "Minor";
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["stageCode"] = row.StageCode, ["caseId"] = row.CaseId.ToString(),
                    ["planVersionId"] = row.PlanVersionId.ToString(), ["decisionOutcome"] = row.DecisionOutcome
                };
                var summary = row.DecisionSummary ?? "Quality plan inspection failed.";
                var snapshot = JsonSerializer.Serialize(new
                {
                    inspectionId = row.InspectionId, caseId = row.CaseId, planId = row.PlanId,
                    planVersionId = row.PlanVersionId, templateVersionId = row.TemplateVersionId,
                    stageCode = row.StageCode, stageName = row.StageName, status = row.Status.ToString(),
                    decisionOutcome = row.DecisionOutcome, decisionSummary = summary,
                    failedCriteria = failed.Select(f => f.FieldCode).ToList(),
                    submittedAtUtc = row.SubmittedAtUtc, createdAtUtc = row.CreatedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.InspectionId, Ref("QPI", row.InspectionId),
                    $"Failed inspection — {row.StageName}", summary, row.CaseId, row.BranchId,
                    "InspectionFailure", severity, row.SubmittedAtUtc ?? row.CreatedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.QualityPlanNonconformance:
            {
                var row = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.NcrId == sourceId, ct);
                if (row is null) return null;
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["category"] = row.Category, ["severity"] = row.Severity,
                    ["caseId"] = row.CaseId.ToString(), ["inspectionId"] = row.InspectionId?.ToString() ?? ""
                };
                var snapshot = JsonSerializer.Serialize(new
                {
                    ncrId = row.NcrId, caseId = row.CaseId, inspectionId = row.InspectionId,
                    category = row.Category, severity = row.Severity, title = row.Title,
                    description = row.Description, status = row.Status.ToString(),
                    disposition = row.Disposition.ToString(), createdAtUtc = row.CreatedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.NcrId, Ref("NCR", row.NcrId), row.Title,
                    row.Description, row.CaseId, row.BranchId, row.Category, row.Severity, row.CreatedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.LegacyNonconformance:
            {
                var row = await db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.NcrId == sourceId, ct);
                if (row is null) return null;
                Guid? branchId = await db.Cases.IgnoreQueryFilters().AsNoTracking()
                    .Where(c => c.OrgId == orgId && c.CaseId == row.CaseId).Select(c => c.BranchId).FirstOrDefaultAsync(ct);
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["category"] = row.Category, ["caseId"] = row.CaseId.ToString(),
                    ["inspectionId"] = row.InspectionId.ToString()
                };
                var snapshot = JsonSerializer.Serialize(new
                {
                    ncrId = row.NcrId, caseId = row.CaseId, inspectionId = row.InspectionId,
                    category = row.Category, title = row.Title, description = row.Description,
                    status = row.Status.ToString(), createdAtUtc = row.CreatedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.NcrId, Ref("QNCR", row.NcrId), row.Title,
                    row.Description, row.CaseId, branchId, row.Category, null, row.CreatedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.EquipmentIncident:
            {
                var row = await db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.IncidentId == sourceId, ct);
                if (row is null) return null;
                var eqName = await db.Equipment.IgnoreQueryFilters().AsNoTracking()
                    .Where(e => e.OrgId == orgId && e.EquipmentId == row.EquipmentId).Select(e => e.Name).FirstOrDefaultAsync(ct);
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["equipmentId"] = row.EquipmentId.ToString(), ["symptomCategory"] = row.SymptomCategory
                };
                var summary = row.Description;
                var snapshot = JsonSerializer.Serialize(new
                {
                    incidentId = row.IncidentId, equipmentId = row.EquipmentId, equipmentName = eqName,
                    symptomCategory = row.SymptomCategory, description = row.Description,
                    severity = row.Severity.ToString(), status = row.Status.ToString(),
                    reportedAtUtc = row.ReportedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.IncidentId, Ref("EQINC", row.IncidentId),
                    $"Equipment incident — {row.SymptomCategory}", summary, null, row.BranchId,
                    row.SymptomCategory, row.Severity.ToString(), row.ReportedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.ProductionTask:
            {
                var row = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.TaskId == sourceId, ct);
                if (row is null) return null;
                var kase = await db.Cases.IgnoreQueryFilters().AsNoTracking()
                    .Where(c => c.OrgId == orgId && c.CaseId == row.CaseId).Select(c => new { c.BranchId, c.CaseNumber }).FirstOrDefaultAsync(ct);
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["caseId"] = row.CaseId.ToString(), ["kind"] = row.Kind.ToString(), ["status"] = row.Status.ToString()
                };
                var summary = row.StatusNote ?? $"Production task status: {row.Status}";
                var snapshot = JsonSerializer.Serialize(new
                {
                    taskId = row.TaskId, caseId = row.CaseId, title = row.Title, kind = row.Kind.ToString(),
                    status = row.Status.ToString(), priority = row.Priority.ToString(), dueDate = row.DueDate,
                    statusNote = row.StatusNote, createdAtUtc = row.CreatedAtUtc, completedAtUtc = row.CompletedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.TaskId, Ref("TASK", row.TaskId),
                    $"Production task — {row.Title}", summary, row.CaseId, kase?.BranchId,
                    row.Kind.ToString(), row.Priority.ToString(), row.CreatedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.CaseFeedback:
            {
                var row = await db.CaseFeedbacks.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.FeedbackId == sourceId, ct);
                if (row is null) return null;
                var branchId = await db.Cases.IgnoreQueryFilters().AsNoTracking()
                    .Where(c => c.OrgId == orgId && c.CaseId == row.CaseId).Select(c => c.BranchId).FirstOrDefaultAsync(ct);
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["caseId"] = row.CaseId.ToString(), ["score"] = row.Score.ToString()
                };
                var summary = row.Comment ?? $"Case feedback score {row.Score}/5";
                var snapshot = JsonSerializer.Serialize(new
                {
                    feedbackId = row.FeedbackId, caseId = row.CaseId, score = row.Score,
                    comment = row.Comment, createdAtUtc = row.CreatedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.FeedbackId, Ref("FB", row.FeedbackId),
                    $"Case feedback — score {row.Score}/5", summary, row.CaseId, branchId,
                    "Feedback", row.Score <= 2 ? "High" : row.Score == 3 ? "Moderate" : "Low",
                    row.CreatedAtUtc, dims, snapshot);
            }
            case CapaSourceTypes.InternalReview:
            {
                var row = await db.InternalReviews.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.OrgId == orgId && x.ReviewId == sourceId, ct);
                if (row is null) return null;
                var summary = row.Findings ?? row.ConclusionsOrEmpty() ?? row.Objective;
                var dims = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["scope"] = row.Scope, ["status"] = row.Status
                };
                var snapshot = JsonSerializer.Serialize(new
                {
                    reviewId = row.ReviewId, scope = row.Scope, objective = row.Objective,
                    findings = row.Findings, conclusion = row.Conclusion, status = row.Status,
                    createdAtUtc = row.CreatedAtUtc
                }, Json);
                return new CapaSourceCandidate(sourceType, row.ReviewId, Ref("REV", row.ReviewId),
                    $"Internal review — {row.Scope}", summary, null, null, row.Scope, null,
                    row.CreatedAtUtc, dims, snapshot);
            }
            default:
                return null;
        }
    }

    public async Task<IReadOnlyList<CapaSourceCandidate>> SearchAsync(
        Guid orgId, string? sourceType, string? query, int limit, CancellationToken ct = default)
    {
        var types = sourceType is null ? CapaSourceTypes.All.Where(t => t != CapaSourceTypes.Management).ToArray()
            : new[] { sourceType };
        var results = new List<CapaSourceCandidate>();
        foreach (var type in types)
        {
            var candidates = await CandidatesAsync(orgId, type, query, Math.Max(limit, 20), ct);
            results.AddRange(candidates);
            if (results.Count >= limit && sourceType is not null) break;
        }
        return results.Where(c => string.IsNullOrWhiteSpace(query)
                || c.Title.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
                || c.Reference.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
                || c.Summary.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.OccurredAtUtc ?? DateTimeOffset.MinValue).Take(limit).ToList();
    }

    private async Task<List<CapaSourceCandidate>> CandidatesAsync(
        Guid orgId, string type, string? query, int limit, CancellationToken ct)
    {
        var list = new List<CapaSourceCandidate>();
        switch (type)
        {
            case CapaSourceTypes.QualityPlanInspection:
            {
                var rows = await db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.Status == Domain.Quality.QualityInspectionStatus.Failed)
                    .OrderByDescending(x => x.SubmittedAtUtc ?? x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.InspectionId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.QualityPlanNonconformance:
            {
                var rows = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.NcrId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.LegacyNonconformance:
            {
                var rows = await db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.NcrId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.EquipmentIncident:
            {
                var rows = await db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.ReportedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.IncidentId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.ProductionTask:
            {
                var rows = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.TaskId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.CaseFeedback:
            {
                var rows = await db.CaseFeedbacks.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.FeedbackId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
            case CapaSourceTypes.InternalReview:
            {
                var rows = await db.InternalReviews.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, type, r.ReviewId, ct);
                    if (c is not null) list.Add(c);
                }
                break;
            }
        }
        return list;
    }

    public async Task<IReadOnlyList<CapaSourceCandidate>> SuggestRelatedAsync(
        Guid orgId, CapaSourceCandidate primary, CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow.AddDays(-365);
        var results = new List<CapaSourceCandidate>();
        switch (primary.SourceType)
        {
            case CapaSourceTypes.QualityPlanNonconformance:
            {
                var category = primary.Category;
                var severity = primary.Severity;
                var rows = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.NcrId != primary.SourceId && x.CreatedAtUtc >= cutoff
                        && ((category != null && x.Category == category) || (category == null && severity != null && x.Severity == severity)))
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.QualityPlanNonconformance, r.NcrId, ct);
                    if (c is null) continue;
                    results.Add(c with
                    {
                        Dimensions = new Dictionary<string, string> { ["category"] = r.Category, ["severity"] = r.Severity, ["similarity"] = "same category/severity" }
                    });
                }
                break;
            }
            case CapaSourceTypes.LegacyNonconformance:
            {
                var rows = await db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.NcrId != primary.SourceId && x.Category == primary.Category
                        && x.CreatedAtUtc >= cutoff)
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.LegacyNonconformance, r.NcrId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["category"] = r.Category, ["similarity"] = "same category" } });
                }
                break;
            }
            case CapaSourceTypes.QualityPlanInspection:
            {
                var stage = primary.Dimensions.TryGetValue("stageCode", out var s) ? s : null;
                var rows = await db.QualityPlanInspections.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.InspectionId != primary.SourceId
                        && x.Status == Domain.Quality.QualityInspectionStatus.Failed && x.CreatedAtUtc >= cutoff
                        && (stage == null || x.StageCode == stage))
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.QualityPlanInspection, r.InspectionId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["stageCode"] = r.StageCode, ["similarity"] = "same stage" } });
                }
                break;
            }
            case CapaSourceTypes.EquipmentIncident:
            {
                var equip = primary.Dimensions.TryGetValue("equipmentId", out var e) && Guid.TryParse(e, out var eid) ? eid : Guid.Empty;
                var category = primary.Category;
                var rows = await db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.IncidentId != primary.SourceId && x.ReportedAtUtc >= cutoff
                        && ((equip != Guid.Empty && x.EquipmentId == equip) || (category != null && x.SymptomCategory == category)))
                    .OrderByDescending(x => x.ReportedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.EquipmentIncident, r.IncidentId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["equipmentId"] = r.EquipmentId.ToString(), ["symptomCategory"] = r.SymptomCategory } });
                }
                break;
            }
            case CapaSourceTypes.ProductionTask:
            {
                var caseId = primary.CaseId ?? (primary.Dimensions.TryGetValue("caseId", out var cs) && Guid.TryParse(cs, out var cid) ? cid : Guid.Empty);
                if (caseId == Guid.Empty) break;
                var rows = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.TaskId != primary.SourceId && x.CaseId == caseId)
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.ProductionTask, r.TaskId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["caseId"] = caseId.ToString(), ["similarity"] = "same case" } });
                }
                break;
            }
            case CapaSourceTypes.CaseFeedback:
            {
                var caseId = primary.CaseId ?? (primary.Dimensions.TryGetValue("caseId", out var cs) && Guid.TryParse(cs, out var cid) ? cid : Guid.Empty);
                if (caseId == Guid.Empty) break;
                var rows = await db.CaseFeedbacks.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.FeedbackId != primary.SourceId && x.CaseId == caseId && x.Score <= 3)
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.CaseFeedback, r.FeedbackId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["caseId"] = caseId.ToString(), ["score"] = r.Score.ToString() } });
                }
                break;
            }
            case CapaSourceTypes.InternalReview:
            {
                var scope = primary.Category;
                var rows = await db.InternalReviews.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.OrgId == orgId && x.ReviewId != primary.SourceId && x.Scope == scope)
                    .OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var c = await ResolveAsync(orgId, CapaSourceTypes.InternalReview, r.ReviewId, ct);
                    if (c is not null) results.Add(c with { Dimensions = new Dictionary<string, string> { ["scope"] = r.Scope, ["similarity"] = "same scope" } });
                }
                break;
            }
        }
        return results;
    }
}

internal static class InternalReviewExtensions
{
    public static string? ConclusionsOrEmpty(this DentalLab.Domain.Governance.InternalReview row) =>
        string.IsNullOrWhiteSpace(row.Conclusion) ? row.FollowUp : row.Conclusion;
}

public sealed class EfCapaChangeControlVerifier(OperationsDbContext db) : ICapaChangeControlVerifier
{
    public async Task<CapaChangeVerification> VerifyAsync(
        Guid orgId, string changeType, Guid? targetId, string? targetReference, CancellationToken ct = default)
    {
        if (targetId is null && string.IsNullOrWhiteSpace(targetReference))
            return new(false, "MissingTarget", "Change target id or reference is required.", targetReference);
        switch (changeType)
        {
            case CapaChangeTypes.QualityPlan:
            {
                if (targetId is { } id)
                {
                    var version = await db.QualityPlanVersions.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.PlanVersionId == id, ct);
                    if (version is not null && version.Status == Domain.Quality.QualityPlanStatus.Published)
                        return new(true, "Published", $"Quality plan version {version.VersionNumber} is Published.", version.PlanVersionId.ToString());
                    var plan = await db.QualityPlans.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.PlanId == id, ct);
                    if (plan is not null && plan.Status == Domain.Quality.QualityPlanStatus.Published)
                        return new(true, "Published", $"Quality plan {plan.Code} is Published.", plan.Code);
                }
                return new(false, "NotPublished", "Owning Quality module does not report the targeted plan/version as Published.", targetReference);
            }
            case CapaChangeTypes.InspectionTemplate:
            {
                if (targetId is { } id)
                {
                    var version = await db.QualityInspectionTemplateVersions.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.TemplateVersionId == id, ct);
                    if (version is not null && version.Status == Domain.Quality.QualityInspectionTemplateStatus.Published)
                        return new(true, "Published", $"Inspection template version {version.VersionNumber} is Published.", version.TemplateVersionId.ToString());
                    var template = await db.QualityInspectionTemplates.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.TemplateId == id, ct);
                    if (template is not null && template.Status == Domain.Quality.QualityInspectionTemplateStatus.Published)
                        return new(true, "Published", $"Inspection template {template.Code} is Published.", template.Code);
                }
                return new(false, "NotPublished", "Owning Quality module does not report the targeted inspection template/version as Published.", targetReference);
            }
            case CapaChangeTypes.ProductionRouting:
            {
                if (targetId is { } id)
                {
                    var version = await db.ProductionRoutingVersions.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.VersionId == id, ct);
                    if (version is not null && version.Status == Domain.Scheduling.ProductionRoutingStatuses.Published)
                        return new(true, "Published", $"Production routing version {version.VersionNumber} is Published.", version.VersionId.ToString());
                    var routing = await db.ProductionRoutings.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.RoutingId == id, ct);
                    if (routing is not null && routing.Status == Domain.Scheduling.ProductionRoutingStatuses.Published && routing.CurrentPublishedVersionId.HasValue)
                        return new(true, "Published", $"Production routing {routing.Code} has a published current version.", routing.Code);
                }
                return new(false, "NotPublished", "Owning Production module does not report the targeted routing/version as Published.", targetReference);
            }
            case CapaChangeTypes.WorkforceQualification:
            {
                if (targetId is { } id)
                {
                    var requirement = await db.QualificationRequirements.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.RequirementId == id && x.IsActive, ct);
                    if (requirement is not null)
                        return new(true, "Active", $"Qualification requirement '{requirement.Name}' is active in Module 06.", requirement.Name);
                    var certType = await db.CertificationTypes.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.CertificationTypeId == id && x.IsActive, ct);
                    if (certType is not null)
                        return new(true, "Active", $"Certification type '{certType.Name}' is active in Module 06.", certType.Code);
                    var cert = await db.TechnicianCertifications.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.CertificationId == id, ct);
                    var today = DateOnly.FromDateTime(DateTime.UtcNow);
                    if (cert is not null && cert.Status == Domain.Workforce.CertificationStatuses.Verified
                        && (cert.ExpiryDate is null || cert.ExpiryDate >= today))
                        return new(true, "Verified", "Technician certification is Verified and unexpired in Module 06.", cert.CertificateNumber ?? cert.CertificationId.ToString());
                }
                return new(false, "NotActive", "Owning Workforce module does not report the targeted qualification/certification as active and verified.", targetReference);
            }
            case CapaChangeTypes.EquipmentConfiguration:
            {
                if (targetId is { } id)
                {
                    var equipment = await db.Equipment.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.EquipmentId == id, ct);
                    if (equipment is not null && equipment.Status != Domain.Equipment.EquipmentStatus.Retired
                        && equipment.Lifecycle != Domain.Equipment.EquipmentLifecycle.Retired)
                        return new(true, "Active", $"Equipment '{equipment.Name}' is registered and not retired in Equipment module.", equipment.Name);
                }
                return new(false, "NotActive", "Owning Equipment module does not report the targeted equipment as registered and not retired.", targetReference);
            }
            case CapaChangeTypes.Documentation:
            {
                if (targetId is { } id)
                {
                    var doc = await db.TechDocuments.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.DocId == id, ct);
                    if (doc is not null && doc.Status is Domain.Knowledge.TechDocStatus.Approved or Domain.Knowledge.TechDocStatus.Released)
                        return new(true, doc.Status.ToString(), $"Document '{doc.Title}' is {doc.Status} in Knowledge module.", doc.Title);
                }
                return new(false, "NotApproved", "Owning Knowledge module does not report the targeted document as Approved or Released.", targetReference);
            }
            case CapaChangeTypes.Workflow:
            {
                if (targetId is { } id)
                {
                    var version = await db.WorkflowVersions.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.WorkflowVersionId == id, ct);
                    if (version is not null && version.Status == Domain.Workflows.WorkflowVersionStatus.Published)
                        return new(true, "Published", "Workflow version is Published.", version.WorkflowVersionId.ToString());
                    var def = await db.WorkflowDefinitions.IgnoreQueryFilters().AsNoTracking()
                        .FirstOrDefaultAsync(x => x.OrgId == orgId && x.WorkflowDefinitionId == id, ct);
                    if (def is not null && def.IsActive && def.PublishedVersionId.HasValue)
                        return new(true, "Published", $"Workflow '{def.Name}' has a published version.", def.Name);
                }
                return new(false, "NotPublished", "Owning Workflow module does not report the targeted workflow/version as Published.", targetReference);
            }
            case CapaChangeTypes.Other:
                return new(false, "UnsupportedOwner", "Other change targets have no owning-module verifier; use a supported change type or document a manual verification policy.", targetReference);
            default:
                return new(false, "UnknownChangeType", "Unknown change type.", targetReference);
        }
    }
}
