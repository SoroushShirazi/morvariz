// Batch84: per-item QC observations on an inspection. Append-only evidence:
// measured values are preserved separately from evaluation. No tolerance
// tables, no clinical conclusions — the inspector's words, verbatim.

using System.Globalization;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record ObservationDetails(
    Guid ObservationId, Guid InspectionId, string Item, string ObservedValue,
    string? Unit, string? Reference, string? Result, Guid? EvidenceAssetId,
    Guid InspectorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class QualityObservationService(
    IInspectionObservationStore observations,
    IQualityInspectionStore inspections,
    IQualityTemplateRevisionStore templateRevisions,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    public async Task<Result<IReadOnlyList<ObservationDetails>>> ListAsync(
        MembershipContext ctx, Guid caseId, Guid inspectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<ObservationDetails>>.Fail(Errors.Forbidden());
        var inspection = await inspections.GetAsync(inspectionId, ct);
        if (inspection is null || inspection.OrgId != ctx.OrgId || inspection.CaseId != caseId)
            return Result<IReadOnlyList<ObservationDetails>>.Fail(Errors.NotFound("inspection", inspectionId.ToString()));
        var rows = await observations.ListForInspectionAsync(ctx.OrgId, inspectionId, ct);
        return Result<IReadOnlyList<ObservationDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ObservationDetails>> AddAsync(
        MembershipContext ctx, Guid caseId, Guid inspectionId, string item, string observedValue,
        string? unit, string? reference, string? result, Guid? evidenceAssetId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<ObservationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ObservationDetails>.Fail(writable.Error);
        var inspection = await inspections.GetAsync(inspectionId, ct);
        if (inspection is null || inspection.OrgId != ctx.OrgId || inspection.CaseId != caseId)
            return Result<ObservationDetails>.Fail(Errors.NotFound("inspection", inspectionId.ToString()));
        // Q-01: a reviewed result is immutable evidence. A new observation after
        // approval would silently invalidate the review (and could flip a Pass
        // to Fail while readiness still trusted the verdict), so refuse it
        // instead of mutating evidence a release decision already rests on.
        if (inspection.ReviewStatus is InspectionReviewStatus.Approved or InspectionReviewStatus.Rejected)
            return Result<ObservationDetails>.Fail(Errors.Conflict(
                $"This inspection was already reviewed ({inspection.ReviewStatus}); its observations are immutable. Record a new inspection instead."));
        item = (item ?? string.Empty).Trim();
        if (item.Length is < 1 or > 120)
            return Result<ObservationDetails>.Fail(Errors.Validation("Observation item is required (1-120 characters)."));
        observedValue = (observedValue ?? string.Empty).Trim();
        if (observedValue.Length is < 1 or > 200)
            return Result<ObservationDetails>.Fail(Errors.Validation("Observed value is required (1-200 characters)."));
        unit = (unit ?? string.Empty).Trim();
        if (unit.Length > 16)
            return Result<ObservationDetails>.Fail(Errors.Validation("Unit is limited to 16 characters."));
        reference = (reference ?? string.Empty).Trim();
        if (reference.Length > 200) reference = reference[..200];
        result = (result ?? string.Empty).Trim();
        if (result.Length > 0 && result is not ("Pass" or "Fail" or "Info"))
            return Result<ObservationDetails>.Fail(Errors.Validation("Result must be Pass, Fail, or Info when provided."));

        // Phase 35: an inspection pinned to a released template must record
        // results against that plan's characteristics. Free-form observations
        // remain valid for legacy/unplanned inspections.
        if (inspection.TemplateId.HasValue || inspection.TemplateRevisionNumber.HasValue)
        {
            if (!inspection.TemplateId.HasValue || !inspection.TemplateRevisionNumber.HasValue)
                return Result<ObservationDetails>.Fail(Errors.Validation(
                    "The inspection's template reference is incomplete."));
            var revisions = await templateRevisions.ListForTemplateAsync(ctx.OrgId,
                inspection.TemplateId.Value, ct);
            var revision = revisions.FirstOrDefault(r =>
                r.RevisionNumber == inspection.TemplateRevisionNumber.Value);
            if (revision is null)
                return Result<ObservationDetails>.Fail(Errors.Validation(
                    "The pinned inspection template revision no longer resolves."));
            var parsed = TemplateItemParser.Parse(revision.ItemsJson);
            if (parsed.IsFailure) return Result<ObservationDetails>.Fail(parsed.Error);
            var criterion = parsed.Value.FirstOrDefault(x =>
                string.Equals(x.Code, item, StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Text, item, StringComparison.OrdinalIgnoreCase));
            if (criterion is null)
                return Result<ObservationDetails>.Fail(Errors.Validation(
                    "Observation item is not a characteristic in the pinned inspection plan."));
            var type = criterion.ResultType.ToLowerInvariant();
            unit = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
            if (type == "numeric")
            {
                observedValue = InspectionCriteriaPolicy.NormalizeNumber(observedValue);
                if (!decimal.TryParse(observedValue, NumberStyles.Number,
                        CultureInfo.InvariantCulture, out var measured))
                    return Result<ObservationDetails>.Fail(Errors.Validation(
                        "Numeric observed value must be a valid decimal number."));
                if (string.IsNullOrWhiteSpace(criterion.Unit)
                    || !string.Equals(criterion.Unit, unit, StringComparison.OrdinalIgnoreCase))
                    return Result<ObservationDetails>.Fail(Errors.Validation(
                        $"Observed unit must be '{criterion.Unit}' for this criterion."));
                var below = criterion.Min.HasValue && measured < criterion.Min.Value;
                var above = criterion.Max.HasValue && measured > criterion.Max.Value;
                var computed = below || above ? "Fail" : "Pass";
                if (result.Length > 0 && result != computed)
                    return Result<ObservationDetails>.Fail(Errors.Validation(
                        "The supplied result contradicts the measured value."));
                result = computed;
            }
            else if (type == "categorical")
            {
                var allowed = criterion.AllowedValues ?? [];
                var ok = allowed.Any(a => string.Equals(a, observedValue,
                    StringComparison.OrdinalIgnoreCase));
                var computed = ok ? "Pass" : "Fail";
                if (result.Length > 0 && result != computed)
                    return Result<ObservationDetails>.Fail(Errors.Validation(
                        "The supplied result contradicts the allowed values."));
                result = computed;
            }
            else if (type == "check")
            {
                if (result is not ("Pass" or "Fail"))
                    return Result<ObservationDetails>.Fail(Errors.Validation(
                        "A Pass or Fail result is required for this check."));
            }
        }
        if (evidenceAssetId.HasValue)
        {
            var asset = await assets.GetAsync(evidenceAssetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<ObservationDetails>.Fail(Errors.NotFound("asset", evidenceAssetId.Value.ToString()));
            if (!await caseAssets.ExistsAsync(ctx.OrgId, inspection.CaseId, evidenceAssetId.Value, ct))
                return Result<ObservationDetails>.Fail(Errors.Validation(
                    "Evidence must be a file linked to the inspection's case."));
        }
        var row = new InspectionObservation
        {
            ObservationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            InspectionId = inspectionId,
            Item = item,
            ObservedValue = observedValue,
            Unit = string.IsNullOrEmpty(unit) ? null : unit,
            Reference = string.IsNullOrEmpty(reference) ? null : reference,
            Result = string.IsNullOrEmpty(result) ? null : result,
            EvidenceAssetId = evidenceAssetId,
            InspectorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await observations.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ObservationDetails>.Fail(Errors.Conflict("Observation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "qc.observation.added",
            "inspection", inspectionId.ToString(), "success", detail: item, ct: ct);
        return Result<ObservationDetails>.Ok(ToDetails(row));
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static ObservationDetails ToDetails(InspectionObservation o) => new(
        o.ObservationId, o.InspectionId, o.Item, o.ObservedValue, o.Unit, o.Reference,
        o.Result, o.EvidenceAssetId, o.InspectorMembershipId, o.CreatedAtUtc);
}
