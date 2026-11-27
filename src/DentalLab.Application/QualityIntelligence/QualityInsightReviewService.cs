// MP26: human review of an analytical insight. Reviewing or dismissing an
// insight never releases a hold, closes an NCR, changes rework, or alters an
// inspection. NCR/action links are validated within the same organization.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.QualityIntelligence.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.QualityIntelligence;

public sealed class QualityInsightReviewService(
    QualityPatternService patterns,
    IQualityInsightStore insights,
    INonconformanceStore ncrs,
    ICorrectiveActionStore actions,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int LookupDays = 365;

    public async Task<Result<QualityInsightReviewResult>> ReviewAsync(
        MembershipContext ctx, QualityInsightReviewRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect"))
            return Result<QualityInsightReviewResult>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null)
            return Result<QualityInsightReviewResult>.Fail(
                Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<QualityInsightReviewResult>.Fail(
                Errors.Forbidden("This organization is suspended; insight review is read-only."));

        if (!Enum.TryParse<QualityInsightState>(request.State, ignoreCase: true, out var state)
            || !Enum.IsDefined(state))
            return Result<QualityInsightReviewResult>.Fail(
                Errors.Validation("Review state must be Reviewed, Investigating, or Dismissed."));
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 2000 })
            return Result<QualityInsightReviewResult>.Fail(
                Errors.Validation("Review note is limited to 2000 characters."));
        if (state == QualityInsightState.Dismissed && (note is null || note.Length < 3))
            return Result<QualityInsightReviewResult>.Fail(
                Errors.Validation("Dismissal requires a short reason."));

        if (request.LinkedNcrId.HasValue)
        {
            var ncr = await ncrs.GetAsync(request.LinkedNcrId.Value, ct);
            if (ncr is null || ncr.OrgId != ctx.OrgId)
                return Result<QualityInsightReviewResult>.Fail(
                    Errors.NotFound("nonconformance", request.LinkedNcrId.Value.ToString()));
        }
        if (request.LinkedActionId.HasValue)
        {
            var action = await actions.GetAsync(request.LinkedActionId.Value, ct);
            if (action is null || action.OrgId != ctx.OrgId)
                return Result<QualityInsightReviewResult>.Fail(
                    Errors.NotFound("corrective-action", request.LinkedActionId.Value.ToString()));
        }

        var report = await patterns.GetReportAsync(ctx, LookupDays, ct);
        if (report.IsFailure)
            return Result<QualityInsightReviewResult>.Fail(report.Error!);
        var insight = report.Value.Insights.FirstOrDefault(i =>
            string.Equals(i.InsightKey, request.InsightKey, StringComparison.Ordinal));
        if (insight is null)
            return Result<QualityInsightReviewResult>.Fail(Errors.Conflict(
                "The analytical pattern is not present in the current data window; refresh before reviewing."));

        var now = clock.UtcNow;
        var evidenceJson = JsonSerializer.Serialize(new
        {
            insight.OccurrenceCount,
            insight.AffectedCases,
            insight.Denominator,
            insight.Rate,
            insight.MethodVersion,
            WindowDays = LookupDays,
            Evidence = insight.Evidence.Select(e => new
            {
                e.Type, e.Id, e.CaseId, e.CaseNumber, e.Label, e.OccurredAtUtc,
            }),
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (evidenceJson.Length > 7900) evidenceJson = evidenceJson[..7900];

        var existing = await insights.GetByKeyAsync(ctx.OrgId, request.InsightKey, ct);
        QualityInsight row;
        if (existing is null)
        {
            row = new QualityInsight
            {
                InsightId = Guid.NewGuid(), OrgId = ctx.OrgId,
                InsightKey = request.InsightKey, Kind = insight.Kind,
                ScopeLabel = insight.ScopeLabel, MethodVersion = insight.MethodVersion,
                State = state, Note = note,
                LinkedNcrId = request.LinkedNcrId, LinkedActionId = request.LinkedActionId,
                EvidenceJson = evidenceJson,
                FirstDetectedAtUtc = now, LastDetectedAtUtc = now,
                CreatedByMembershipId = ctx.MembershipId,
                UpdatedByMembershipId = ctx.MembershipId, UpdatedAtUtc = now,
            };
            await insights.AddAsync(row, ct);
        }
        else
        {
            existing.Kind = insight.Kind;
            existing.ScopeLabel = insight.ScopeLabel;
            existing.MethodVersion = insight.MethodVersion;
            existing.State = state;
            existing.Note = note;
            existing.LinkedNcrId = request.LinkedNcrId;
            existing.LinkedActionId = request.LinkedActionId;
            existing.EvidenceJson = evidenceJson;
            existing.LastDetectedAtUtc = now;
            existing.UpdatedByMembershipId = ctx.MembershipId;
            existing.UpdatedAtUtc = now;
            await insights.UpdateAsync(existing, ct);
            row = existing;
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<QualityInsightReviewResult>.Fail(
                Errors.Conflict("Insight review changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "quality.insight-reviewed", "quality-insight", row.InsightId.ToString(),
            "success", detail: $"{row.Kind};state={state}", ct: ct);
        return Result<QualityInsightReviewResult>.Ok(new QualityInsightReviewResult(
            row.InsightId, row.InsightKey, row.State.ToString(), row.Note,
            row.LinkedNcrId, row.LinkedActionId,
            row.FirstDetectedAtUtc, row.UpdatedAtUtc));
    }
}
