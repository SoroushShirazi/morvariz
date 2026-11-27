// Phase 35: inspection review. Recording a result and approving a result are
// separate acts. Approval never releases a product; product release is a
// separate quality decision.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Quality;

public sealed class InspectionReviewService(
    IQualityInspectionStore inspections,
    ICaseStore cases,
    IQualityTemplateRevisionStore revisions,
    IInspectionObservationStore observations,
    ICaseHistoryStore history,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<InspectionReviewItem>>> ListPendingAsync(
        MembershipContext ctx, int limit = 50, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<InspectionReviewItem>>.Fail(Errors.Forbidden());
        var cap = limit is < 1 or > 100 ? 50 : limit;
        var rows = await inspections.ListPendingReviewAsync(ctx.OrgId, cap, ct);
        var output = new List<InspectionReviewItem>();
        foreach (var row in rows)
        {
            var kase = await cases.GetAsync(row.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId) continue;
            output.Add(ToItem(row, kase.CaseNumber));
        }
        return Result<IReadOnlyList<InspectionReviewItem>>.Ok(output);
    }

    public async Task<Result<InspectionReviewItem>> ReviewAsync(
        MembershipContext ctx, Guid inspectionId, string decision, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<InspectionReviewItem>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionReviewItem>.Fail(writable.Error);
        var row = await inspections.GetAsync(inspectionId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<InspectionReviewItem>.Fail(Errors.NotFound("inspection", inspectionId.ToString()));
        if (row.ReviewStatus is InspectionReviewStatus.Approved or InspectionReviewStatus.Rejected)
            return Result<InspectionReviewItem>.Fail(Errors.Conflict(
                $"This inspection is already {row.ReviewStatus}."));
        var kase = await cases.GetAsync(row.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<InspectionReviewItem>.Fail(Errors.NotFound("case", row.CaseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && kase.BranchId != ctx.BranchId)
            return Result<InspectionReviewItem>.Fail(Errors.Forbidden());
        // SoD with owner break-glass: single-member labs must still be able to
        // release; owner self-approval is allowed but audited at the service
        // boundary by the caller (see DecideAsync audit). Multi-member orgs
        // should enforce independent review via policy, not a hard block here.
        if (ctx.MembershipId == row.InspectorMembershipId && !ctx.IsOwner)
            return Result<InspectionReviewItem>.Fail(Errors.Forbidden(
                "Independent review requires a reviewer other than the inspector."));
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > 1000 })
            return Result<InspectionReviewItem>.Fail(Errors.Validation("Review note is limited to 1000 characters."));

        InspectionReviewStatus next;
        if (string.Equals(decision, InspectionReviewDecisions.Approve, StringComparison.OrdinalIgnoreCase))
        {
            next = InspectionReviewStatus.Approved;
            var evidence = await CheckRequiredEvidenceAsync(ctx, row, ct);
            if (evidence.IsFailure) return Result<InspectionReviewItem>.Fail(evidence.Error);
        }
        else if (string.Equals(decision, InspectionReviewDecisions.Reject, StringComparison.OrdinalIgnoreCase))
        {
            if (note is null || note.Length < 3)
                return Result<InspectionReviewItem>.Fail(Errors.Validation("A rejection note is required (min 3 characters)."));
            next = InspectionReviewStatus.Rejected;
        }
        else if (string.Equals(decision, InspectionReviewDecisions.ChangesRequested, StringComparison.OrdinalIgnoreCase))
        {
            if (note is null || note.Length < 3)
                return Result<InspectionReviewItem>.Fail(Errors.Validation("A changes-requested note is required (min 3 characters)."));
            next = InspectionReviewStatus.ChangesRequested;
        }
        else
            return Result<InspectionReviewItem>.Fail(Errors.Validation(
                "Decision must be Approve, Reject, or ChangesRequested."));

        row.ReviewStatus = next;
        row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewedAtUtc = clock.UtcNow;
        row.ReviewNote = note;
        await inspections.UpdateAsync(row, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = row.CaseId,
            Action = next switch
            {
                InspectionReviewStatus.Approved => "case.qc-review-approved",
                InspectionReviewStatus.Rejected => "case.qc-review-rejected",
                _ => "case.qc-review-changes-requested"
            },
            ActorMembershipId = ctx.MembershipId,
            Detail = note ?? row.Verdict.ToString(), CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<InspectionReviewItem>.Fail(Errors.Conflict(
                "Inspection changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "quality.inspection.reviewed", "inspection", row.InspectionId.ToString(),
            "success", detail: next.ToString(), ct: ct);
        return Result<InspectionReviewItem>.Ok(ToItem(row, kase.CaseNumber));
    }

    private async Task<Result> CheckRequiredEvidenceAsync(
        MembershipContext ctx, QualityInspection inspection, CancellationToken ct)
    {
        var obs = await observations.ListForInspectionAsync(ctx.OrgId, inspection.InspectionId, ct);
        // Q-01: a Pass cannot be approved while any recorded observation failed,
        // even for legacy inspections without a pinned plan.
        if (inspection.Verdict == InspectionVerdict.Pass && obs.Any(o =>
                string.Equals(o.Result, "Fail", StringComparison.OrdinalIgnoreCase)))
            return Result.Fail(Errors.Validation(
                "The recorded Pass verdict conflicts with a recorded Fail observation."));
        if (!inspection.TemplateId.HasValue || !inspection.TemplateRevisionNumber.HasValue)
            return Result.Ok();
        var revs = await revisions.ListForTemplateAsync(ctx.OrgId, inspection.TemplateId.Value, ct);
        var revision = revs.FirstOrDefault(r => r.RevisionNumber == inspection.TemplateRevisionNumber.Value);
        if (revision is null)
            return Result.Fail(Errors.Validation("The pinned inspection template revision no longer resolves."));
        var parsed = TemplateItemParser.Parse(revision.ItemsJson);
        if (parsed.IsFailure) return Result.Fail(parsed.Error);
        var snapshots = obs.Select(o => new ObservationSnapshot(
            o.Item, o.ObservedValue, o.Unit, o.Result, o.EvidenceAssetId.HasValue)).ToList();
        var evaluation = InspectionCriteriaPolicy.Evaluate(parsed.Value, snapshots);
        if (evaluation.HasBlockingProblem)
            return Result.Fail(Errors.Validation(
                "The inspection plan is not complete: " +
                string.Join(" ", evaluation.Blockers.Take(5))));
        if (inspection.Verdict == InspectionVerdict.Pass && evaluation.HasFailure)
            return Result.Fail(Errors.Validation(
                "The recorded Pass verdict conflicts with one or more plan criteria. Record a corrected inspection result."));
        return Result.Ok();
    }

    private static InspectionReviewItem ToItem(QualityInspection row, string caseNumber) => new(
        row.InspectionId, row.CaseId, caseNumber, row.TaskId, row.Verdict.ToString(),
        row.Reason, row.TemplateId, row.TemplateRevisionNumber, row.ReviewStatus.ToString(),
        row.InspectorMembershipId, row.CreatedAtUtc, row.ReviewedByMembershipId,
        row.ReviewedAtUtc, row.ReviewNote);
}
