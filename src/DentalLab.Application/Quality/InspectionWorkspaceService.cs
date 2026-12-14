// Phase 35: inspection execution workspace. Criteria come from the pinned,
// released template revision; observations are append-only source results.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Quality;

public sealed record TemplateItemView(
    string? Code, string Text, string ResultType, string? Unit, decimal? Min, decimal? Max,
    IReadOnlyList<string> AllowedValues, string? Method, string? Source,
    bool Required, bool RequiresEvidence);

public sealed record InspectionWorkspaceDetails(
    Guid InspectionId, Guid CaseId, string CaseNumber, Guid? TaskId, string Verdict,
    string? Reason, string ReviewStatus, Guid? TemplateId, int? TemplateRevisionNumber,
    Guid InspectorMembershipId, DateTimeOffset CreatedAtUtc,
    Guid? ReviewedByMembershipId, DateTimeOffset? ReviewedAtUtc, string? ReviewNote,
    IReadOnlyList<TemplateItemView> Criteria,
    IReadOnlyList<ObservationDetails> Observations,
    IReadOnlyList<CriterionEvaluation> Evaluations,
    bool HasBlockingProblem, bool HasFailure);

public sealed class InspectionWorkspaceService(
    IQualityInspectionStore inspections,
    ICaseStore cases,
    IQualityTemplateRevisionStore revisions,
    IInspectionObservationStore observations)
{
    public async Task<Result<InspectionWorkspaceDetails>> GetAsync(
        MembershipContext ctx, Guid caseId, Guid inspectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<InspectionWorkspaceDetails>.Fail(Errors.Forbidden());
        var inspection = await inspections.GetAsync(inspectionId, ct);
        if (inspection is null || inspection.OrgId != ctx.OrgId || inspection.CaseId != caseId)
            return Result<InspectionWorkspaceDetails>.Fail(
                Errors.NotFound("inspection", inspectionId.ToString()));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<InspectionWorkspaceDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<InspectionWorkspaceDetails>.Fail(Errors.Forbidden());

        var criteria = new List<TemplateItemView>();
        var evaluations = new List<CriterionEvaluation>();
        if (inspection.TemplateId.HasValue && inspection.TemplateRevisionNumber.HasValue)
        {
            var rows = await revisions.ListForTemplateAsync(ctx.OrgId,
                inspection.TemplateId.Value, ct);
            var revision = rows.FirstOrDefault(r =>
                r.RevisionNumber == inspection.TemplateRevisionNumber.Value);
            if (revision is null)
                return Result<InspectionWorkspaceDetails>.Fail(Errors.Validation(
                    "The pinned inspection template revision no longer resolves."));
            var parsed = TemplateItemParser.Parse(revision.ItemsJson);
            if (parsed.IsFailure) return Result<InspectionWorkspaceDetails>.Fail(parsed.Error);
            criteria.AddRange(parsed.Value.Select(i => new TemplateItemView(
                i.Code, i.Text, i.ResultType, i.Unit, i.Min, i.Max,
                i.AllowedValues ?? [], i.Method, i.Source, i.Required, i.RequiresEvidence)));
            var obs = await observations.ListForInspectionAsync(ctx.OrgId, inspectionId, ct);
            evaluations.AddRange(InspectionCriteriaPolicy.Evaluate(parsed.Value,
                obs.Select(o => new ObservationSnapshot(o.Item, o.ObservedValue, o.Unit,
                    o.Result, o.EvidenceAssetId.HasValue)).ToList()).Criteria);
        }
        var observationRows = await observations.ListForInspectionAsync(ctx.OrgId, inspectionId, ct);
        var result = new InspectionWorkspaceDetails(
            inspection.InspectionId, inspection.CaseId, kase.CaseNumber, inspection.TaskId,
            inspection.Verdict.ToString(), inspection.Reason, inspection.ReviewStatus.ToString(),
            inspection.TemplateId, inspection.TemplateRevisionNumber,
            inspection.InspectorMembershipId, inspection.CreatedAtUtc,
            inspection.ReviewedByMembershipId, inspection.ReviewedAtUtc, inspection.ReviewNote,
            criteria, observationRows.Select(ToDetails).ToList(), evaluations,
            evaluations.Any(e => e.Status is CriterionStatus.Missing or CriterionStatus.Invalid),
            evaluations.Any(e => e.Status == CriterionStatus.Fail));
        return Result<InspectionWorkspaceDetails>.Ok(result);
    }

    private static ObservationDetails ToDetails(InspectionObservation o) => new(
        o.ObservationId, o.InspectionId, o.Item, o.ObservedValue, o.Unit, o.Reference,
        o.Result, o.EvidenceAssetId, o.InspectorMembershipId, o.CreatedAtUtc);
}
