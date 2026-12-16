// MP22: intake review orchestration over a Submitted Case. The reviewer can
// confirm/correct/reject extracted candidates, apply verified scalar values and
// edited lines through CaseService.CorrectSubmittedIntakeAsync, request
// clarification, and accept/reject through the existing case workflow.

using System.Globalization;
using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Intake.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Intake;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Intake;

public sealed class IntakeReviewService(
    CaseService cases,
    ICaseStore caseStore,
    ICaseIntakeStore store,
    DigitalAssetService files,
    IntakeExtractionService extraction,
    IntakeValidationService validation,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IntakeQueuePage>> ListAsync(
        MembershipContext ctx, string? query, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IntakeQueuePage>.Fail(Errors.Forbidden());
        var outcome = await cases.SearchAsync(
            ctx, query, status ?? "Submitted", null, null, false, "newest",
            page <= 0 ? 1 : page, pageSize is < 1 or > 100 ? 30 : pageSize, ct: ct);
        if (outcome.IsFailure) return Result<IntakeQueuePage>.Fail(outcome.Error!);
        var items = outcome.Value.Items;
        var ids = items.Select(c => c.CaseId).ToList();
        var summaries = await store.SummariesAsync(ctx.OrgId, ids, ct);
        var reviews = (await store.ListReviewsAsync(ctx.OrgId, ids, ct))
            .ToDictionary(r => r.CaseId, r => r);
        var mapped = items.Select(c =>
        {
            var s = summaries.GetValueOrDefault(c.CaseId) ?? new IntakeSummaryCounts(0, 0, 0, 0);
            var review = reviews.GetValueOrDefault(c.CaseId);
            return new IntakeQueueItem(
                c.CaseId, c.CaseNumber, c.ClinicName, c.PatientRef, c.Status, c.Priority,
                c.DueDate, c.SubmittedAtUtc ?? c.CreatedAtUtc, c.LineCount, s.Documents, s.Candidates,
                s.Conflicts, s.OpenClarifications, review?.Status ?? IntakeReviewStatuses.New);
        }).ToList();
        return Result<IntakeQueuePage>.Ok(new IntakeQueuePage(
            mapped, outcome.Value.Total, page <= 0 ? 1 : page,
            pageSize is < 1 or > 100 ? 30 : pageSize));
    }

    public async Task<Result<IntakeDetail>> GetAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IntakeDetail>.Fail(Errors.Forbidden());
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result<IntakeDetail>.Fail(caseResult.Error!);
        var kase = caseResult.Value;
        var lines = await cases.ListLinesAsync(ctx, caseId, ct);
        if (lines.IsFailure) return Result<IntakeDetail>.Fail(lines.Error!);
        IReadOnlyList<CaseAssetDetails> assets = [];
        if (ctx.Has("assets.read"))
        {
            var list = await files.ListForCaseAsync(ctx, caseId, ct);
            if (list.IsSuccess) assets = list.Value;
        }
        var docs = await store.ListDocumentsAsync(ctx.OrgId, caseId, ct);
        var candidates = await store.ListCandidatesAsync(ctx.OrgId, caseId, ct);
        var clarifications = await store.ListClarificationsAsync(ctx.OrgId, caseId, ct);
        var review = await store.GetReviewAsync(ctx.OrgId, caseId, ct);
        var docsById = docs.ToDictionary(d => d.AssetId, d => d);
        var docViews = docs.Select(ToView).ToList();
        var candidateViews = candidates.Select(c => ToView(c,
            c.SourceAssetId is not null && docsById.TryGetValue(c.SourceAssetId.Value, out var doc)
                ? doc.FileName : null)).ToList();
        var clarViews = clarifications.Select(ToView).ToList();

        var duplicates = new List<IntakeDuplicateView>();
        var open = await caseStore.ListOpenByClinicPatientAsync(
            ctx.OrgId, kase.ClinicId, kase.PatientRef, ct);
        foreach (var other in open.Where(c => c.CaseId != caseId).Take(10))
            duplicates.Add(new IntakeDuplicateView(
                other.CaseId, other.CaseNumber, other.Status.ToString(), other.CreatedAtUtc));

        var findings = validation.Build(kase, lines.Value, docViews, candidateViews, clarViews, duplicates.Count);
        if (kase.Status is "Accepted" or "Rejected")
            findings = findings.Where(f => !f.NeedsReview).ToList();
        var derivedStatus = kase.Status == "Accepted"
            ? IntakeReviewStatuses.Accepted
            : kase.Status == "Rejected"
                ? IntakeReviewStatuses.Rejected
                : validation.ReviewStatus(docViews, candidateViews, clarViews);

        return Result<IntakeDetail>.Ok(new IntakeDetail(
            kase, lines.Value, assets, docViews, candidateViews, findings, clarViews, duplicates,
            derivedStatus, review?.LastProcessedAtUtc,
            new IntakePermissions(
                CanReview: ctx.Has("cases.update"),
                CanAccept: ctx.Has("orders.approve"),
                CanClarify: ctx.Has("cases.update"),
                CanViewAssets: ctx.Has("assets.read"),
                CanDownloadAssets: ctx.Has("assets.download"))));
    }

    public async Task<Result> AnalyzeAsync(
        MembershipContext ctx, Guid caseId, bool reprocess, CancellationToken ct = default) =>
        await extraction.AnalyzeAsync(ctx, caseId, reprocess, ct);

    public async Task<Result> ReviewCandidateAsync(
        MembershipContext ctx, Guid caseId, Guid candidateId,
        IntakeCandidateDecision decision, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result.Fail(caseResult.Error!);
        if (caseResult.Value.Status != "Submitted")
            return Result.Fail(Errors.Conflict("Candidate review applies only to Submitted cases."));
        var candidate = await store.GetCandidateAsync(ctx.OrgId, caseId, candidateId, ct);
        if (candidate is null) return Result.Fail(Errors.NotFound("intake candidate", candidateId.ToString()));
        var action = (decision.Action ?? "").Trim().ToLowerInvariant();
        if (candidate.FieldKey == "unmapped" && action is not ("reject" or "unknown"))
            return Result.Fail(Errors.Validation(
                "Unmapped evidence has no target case field; reject it or mark it unknown."));
        var now = clock.UtcNow;
        switch (action)
        {
            case "confirm":
                candidate.Status = IntakeCandidateStatuses.Verified;
                candidate.ProposedValue = candidate.NormalizedValue ?? candidate.ProposedValue;
                break;
            case "correct":
                var value = (decision.Value ?? string.Empty).Trim();
                if (value.Length is < 1 or > 300)
                    return Result.Fail(Errors.Validation("A corrected value of 1-300 characters is required."));
                candidate.Status = IntakeCandidateStatuses.Corrected;
                candidate.ProposedValue = value;
                // NormalizedValue is the extracted candidate and is preserved;
                // the human correction lives in ProposedValue/ReviewNote/audit.
                break;
            case "reject":
                candidate.Status = IntakeCandidateStatuses.Rejected;
                break;
            case "unknown":
                candidate.Status = IntakeCandidateStatuses.Unknown;
                candidate.ProposedValue = null;
                break;
            default:
                return Result.Fail(Errors.Validation("Action must be confirm, correct, reject or unknown."));
        }
        candidate.ReviewedByMembershipId = ctx.MembershipId;
        candidate.ReviewedAtUtc = now;
        candidate.ReviewNote = string.IsNullOrWhiteSpace(decision.Note)
            ? null : AiRedaction.Truncate(decision.Note, 500);
        await store.UpdateCandidateAsync(candidate, ct);

        var superseded = 0;
        if (action is "confirm" or "correct" or "unknown" && candidate.FieldKey != "unmapped")
        {
            var all = await store.ListCandidatesAsync(ctx.OrgId, caseId, ct);
            foreach (var other in all.Where(c => c.CandidateId != candidate.CandidateId
                && c.FieldKey == candidate.FieldKey
                && c.Status is IntakeCandidateStatuses.Proposed or IntakeCandidateStatuses.Conflict
                    or IntakeCandidateStatuses.Match
                && !string.Equals(c.NormalizedValue, candidate.ProposedValue, StringComparison.Ordinal)))
            {
                other.Status = IntakeCandidateStatuses.Rejected;
                other.ReviewedByMembershipId = ctx.MembershipId;
                other.ReviewedAtUtc = now;
                other.ReviewNote = "Superseded by the reviewer's selected value.";
                await store.UpdateCandidateAsync(other, ct);
                superseded++;
            }
        }

        await RefreshReviewStatusAsync(ctx, caseId, now, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Intake changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-candidate-reviewed", "case", caseId.ToString(), "success",
            detail: $"candidate={candidateId};action={action};superseded={superseded}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> ApplyAsync(
        MembershipContext ctx, Guid caseId, IntakeApplyRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result.Fail(caseResult.Error!);
        var kase = caseResult.Value;
        if (kase.Status != "Submitted")
            return Result.Fail(Errors.Conflict("Intake corrections apply only to Submitted cases."));
        var lines = await cases.ListLinesAsync(ctx, caseId, ct);
        if (lines.IsFailure) return Result.Fail(lines.Error!);
        var candidates = await store.ListCandidatesAsync(ctx.OrgId, caseId, ct);
        string? Latest(string field) => candidates
            .Where(c => c.FieldKey == field
                && c.Status is IntakeCandidateStatuses.Verified or IntakeCandidateStatuses.Corrected)
            .OrderByDescending(c => c.ReviewedAtUtc)
            .Select(c => c.ProposedValue)
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        var patientRef = request.PatientRef is not null
            ? request.PatientRef
            : Latest("patientRef") ?? kase.PatientRef;
        var priority = request.Priority is not null
            ? request.Priority
            : Latest("priority") ?? kase.Priority;
        var notes = request.Notes is not null
            ? request.Notes
            : Latest("notes") ?? kase.Notes;
        DateOnly? dueDate;
        if (request.ClearDueDate)
            dueDate = null;
        else if (request.DueDate is not null)
            dueDate = request.DueDate;
        else
        {
            var dueCandidate = Latest("dueDate");
            if (dueCandidate is null)
            {
                dueDate = kase.DueDate;
            }
            else
            {
                if (!DateOnly.TryParseExact(dueCandidate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var parsed))
                    return Result.Fail(Errors.Validation("The verified due date is not a valid yyyy-MM-dd value."));
                dueDate = parsed;
            }
        }

        IReadOnlyList<CaseLineInput> lineInputs;
        if (request.Lines is { Count: > 0 })
            lineInputs = request.Lines;
        else
            lineInputs = lines.Value.Select(l => new CaseLineInput(
                l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
                l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
                l.ProsthesisGroupId, l.UnitRole)).ToList();

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Intake review correction"
            : request.Reason.Trim();
        var normalizedPriority = Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var parsedPriority)
            ? parsedPriority.ToString()
            : priority;
        var now = clock.UtcNow;
        if (request.PatientRef is not null)
            await SupersedeFieldAsync(ctx, caseId, "patientRef", patientRef.Trim(), now, ct);
        if (request.Priority is not null)
            await SupersedeFieldAsync(ctx, caseId, "priority", normalizedPriority, now, ct);
        if (request.Notes is not null)
            await SupersedeFieldAsync(ctx, caseId, "notes", (notes ?? "").Trim(), now, ct);
        if (request.ClearDueDate || request.DueDate is not null)
            await SupersedeFieldAsync(ctx, caseId, "dueDate",
                dueDate?.ToString("yyyy-MM-dd"), now, ct);

        var corrected = await cases.CorrectSubmittedIntakeAsync(
            ctx, caseId, patientRef, priority, dueDate, notes, lineInputs, reason, ct);
        if (corrected.IsFailure) return corrected;

        await RefreshReviewStatusAsync(ctx, caseId, clock.UtcNow, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Intake changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-applied", "case", caseId.ToString(), "success",
            detail: $"lines={lineInputs.Count}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IntakeClarificationView>> ClarifyAsync(
        MembershipContext ctx, Guid caseId, IntakeClarifyRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<IntakeClarificationView>.Fail(Errors.Forbidden());
        var question = (request.Question ?? string.Empty).Trim();
        if (question.Length is < 3 or > 2000)
            return Result<IntakeClarificationView>.Fail(
                Errors.Validation("A clarification question of 3-2000 characters is required."));
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result<IntakeClarificationView>.Fail(caseResult.Error!);
        if (caseResult.Value.Status != "Submitted")
            return Result<IntakeClarificationView>.Fail(Errors.Conflict("Clarification applies only to Submitted cases."));
        var now = clock.UtcNow;
        var clarification = new CaseIntakeClarification
        {
            ClarificationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            FieldKeys = AiRedaction.Truncate(request.FieldKeys ?? "general", 400),
            Question = question,
            Status = IntakeClarificationStatuses.Open,
            AskedByMembershipId = ctx.MembershipId,
            AskedAtUtc = now,
        };
        await store.AddClarificationAsync(clarification, ct);
        var review = await store.GetOrCreateReviewAsync(ctx.OrgId, caseId, now, ct);
        review.Status = IntakeReviewStatuses.Clarification;
        review.UpdatedAtUtc = now;
        await store.UpdateReviewAsync(review, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<IntakeClarificationView>.Fail(Errors.Conflict("Intake changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-clarification-requested", "case", caseId.ToString(), "success",
            detail: $"fields={clarification.FieldKeys}", ct: ct);
        return Result<IntakeClarificationView>.Ok(ToView(clarification));
    }

    public async Task<Result> ResolveClarificationAsync(
        MembershipContext ctx, Guid caseId, Guid clarificationId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var clarification = await store.GetClarificationAsync(ctx.OrgId, caseId, clarificationId, ct);
        if (clarification is null)
            return Result.Fail(Errors.NotFound("clarification", clarificationId.ToString()));
        if (clarification.Status != IntakeClarificationStatuses.Answered)
            return Result.Fail(Errors.Conflict("Only an answered clarification can be resolved."));
        clarification.Status = IntakeClarificationStatuses.Resolved;
        clarification.ResolvedByMembershipId = ctx.MembershipId;
        clarification.ResolvedAtUtc = clock.UtcNow;
        await store.UpdateClarificationAsync(clarification, ct);
        await RefreshReviewStatusAsync(ctx, caseId, clock.UtcNow, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Intake changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-clarification-resolved", "case", caseId.ToString(), "success",
            detail: clarificationId.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> AcceptAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("orders.approve")) return Result.Fail(Errors.Forbidden());
        var candidates = await store.ListCandidatesAsync(ctx.OrgId, caseId, ct);
        if (candidates.Any(c => c.Status == IntakeCandidateStatuses.Conflict))
            return Result.Fail(Errors.Conflict(
                "Resolve document conflicts before accepting the intake."));
        var clarifications = await store.ListClarificationsAsync(ctx.OrgId, caseId, ct);
        if (clarifications.Any(c => c.Status is IntakeClarificationStatuses.Open
            or IntakeClarificationStatuses.Answered))
            return Result.Fail(Errors.Conflict(
                "Resolve open clarifications before accepting the intake."));
        var accepted = await cases.AcceptAsync(ctx, caseId, ct);
        if (accepted.IsFailure) return accepted;
        var review = await store.GetOrCreateReviewAsync(ctx.OrgId, caseId, clock.UtcNow, ct);
        review.Status = IntakeReviewStatuses.Accepted;
        review.ReviewedByMembershipId = ctx.MembershipId;
        review.ReviewedAtUtc = clock.UtcNow;
        review.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateReviewAsync(review, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-accepted", "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RejectAsync(
        MembershipContext ctx, Guid caseId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("orders.approve")) return Result.Fail(Errors.Forbidden());
        var rejected = await cases.RejectAsync(ctx, caseId, reason, ct);
        if (rejected.IsFailure) return rejected;
        var review = await store.GetOrCreateReviewAsync(ctx.OrgId, caseId, clock.UtcNow, ct);
        review.Status = IntakeReviewStatuses.Rejected;
        review.ReviewedByMembershipId = ctx.MembershipId;
        review.ReviewedAtUtc = clock.UtcNow;
        review.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateReviewAsync(review, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-rejected", "case", caseId.ToString(), "success", reason: reason, ct: ct);
        return Result.Ok();
    }

    private async Task SupersedeFieldAsync(
        MembershipContext ctx, Guid caseId, string field, string? selectedValue,
        DateTimeOffset now, CancellationToken ct)
    {
        var candidates = await store.ListCandidatesAsync(ctx.OrgId, caseId, ct);
        foreach (var candidate in candidates.Where(c => c.FieldKey == field))
        {
            var value = candidate.ProposedValue ?? candidate.NormalizedValue;
            var matches = string.Equals(value, selectedValue, StringComparison.Ordinal);
            if (matches)
            {
                if (candidate.Status is IntakeCandidateStatuses.Rejected
                    or IntakeCandidateStatuses.Unknown)
                    continue;
                if (candidate.Status is IntakeCandidateStatuses.Verified
                    or IntakeCandidateStatuses.Corrected)
                    continue;
                candidate.Status = IntakeCandidateStatuses.Verified;
                candidate.ReviewNote = "Confirmed by the reviewer's direct header entry.";
            }
            else
            {
                if (candidate.Status is IntakeCandidateStatuses.Rejected
                    or IntakeCandidateStatuses.Unknown)
                    continue;
                candidate.Status = IntakeCandidateStatuses.Rejected;
                candidate.ReviewNote = "Superseded by the reviewer's direct header entry.";
            }
            candidate.ReviewedByMembershipId = ctx.MembershipId;
            candidate.ReviewedAtUtc = now;
            await store.UpdateCandidateAsync(candidate, ct);
        }
    }

    private async Task RefreshReviewStatusAsync(
        MembershipContext ctx, Guid caseId, DateTimeOffset now, CancellationToken ct)
    {
        var docs = (await store.ListDocumentsAsync(ctx.OrgId, caseId, ct)).Select(ToView).ToList();
        var candidates = (await store.ListCandidatesAsync(ctx.OrgId, caseId, ct))
            .Select(c => ToView(c, null)).ToList();
        var clarifications = (await store.ListClarificationsAsync(ctx.OrgId, caseId, ct))
            .Select(ToView).ToList();
        var review = await store.GetOrCreateReviewAsync(ctx.OrgId, caseId, now, ct);
        review.Status = validation.ReviewStatus(docs, candidates, clarifications);
        review.LastProcessedAtUtc ??= now;
        review.UpdatedAtUtc = now;
        await store.UpdateReviewAsync(review, ct);
    }

    private static IntakeDocumentView ToView(CaseIntakeDocument d) =>
        new(d.DocumentId, d.AssetId, d.FileName, d.ContentType, d.SizeBytes,
            d.ProcessingStatus, d.ExtractionMethod, d.ProcessedAtUtc);

    private static IntakeCandidateView ToView(CaseIntakeCandidate c, string? sourceFileName) =>
        new(c.CandidateId, c.FieldKey, c.SourceType, c.SourceAssetId, sourceFileName,
            c.SourceText, c.OriginalValue, c.NormalizedValue, c.ProposedValue,
            c.Status, c.ReviewNote, c.ReviewedAtUtc);

    private static IntakeClarificationView ToView(CaseIntakeClarification c) =>
        new(c.ClarificationId, c.FieldKeys, c.Question, c.Status, c.Response,
            c.AskedAtUtc, c.AnsweredAtUtc, c.ResolvedAtUtc);
}

public sealed class PortalIntakeService(
    ICaseStore cases,
    ICaseIntakeStore store,
    ICustomerAccountStore customerAccounts,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private async Task<Result> EnsurePortalReadAsync(MembershipContext ctx, Guid clinicId, bool write, CancellationToken ct)
    {
        var status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
            return Result.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        if (write && !CustomerAccountPolicy.AllowsPortalWrite(status))
            return Result.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        return Result.Ok();
    }

    public async Task<Result<PortalIntakeView>> GetMyAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<PortalIntakeView>.Fail(Errors.Forbidden());
        var gate = await EnsurePortalReadAsync(ctx, ctx.PortalClinicId.Value, write: false, ct);
        if (gate.IsFailure) return Result<PortalIntakeView>.Fail(gate.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result<PortalIntakeView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var clarifications = (await store.ListClarificationsAsync(ctx.OrgId, caseId, ct))
            .Select(c => new IntakeClarificationView(c.ClarificationId, c.FieldKeys, c.Question,
                c.Status, c.Response, c.AskedAtUtc, c.AnsweredAtUtc, c.ResolvedAtUtc)).ToList();
        var review = await store.GetReviewAsync(ctx.OrgId, caseId, ct);
        return Result<PortalIntakeView>.Ok(new PortalIntakeView(
            kase.CaseId, kase.CaseNumber, kase.Status.ToString(),
            review?.Status ?? IntakeReviewStatuses.New, clarifications));
    }

    public async Task<Result> RespondAsync(
        MembershipContext ctx, Guid caseId, Guid clarificationId, string response,
        CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result.Fail(Errors.Forbidden());
        var gate = await EnsurePortalReadAsync(ctx, ctx.PortalClinicId.Value, write: true, ct);
        if (gate.IsFailure) return Result.Fail(gate.Error);
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status is CaseStatus.Completed or CaseStatus.Cancelled or CaseStatus.Rejected)
            return Result.Fail(Errors.Conflict("This case is closed; clarifications can no longer be answered."));
        var clarification = await store.GetClarificationAsync(ctx.OrgId, caseId, clarificationId, ct);
        if (clarification is null)
            return Result.Fail(Errors.NotFound("clarification", clarificationId.ToString()));
        if (clarification.Status != IntakeClarificationStatuses.Open)
            return Result.Fail(Errors.Conflict("This clarification is no longer open."));
        var body = (response ?? string.Empty).Trim();
        if (body.Length is < 3 or > 4000)
            return Result.Fail(Errors.Validation("A response of 3-4000 characters is required."));
        clarification.Response = body;
        clarification.Status = IntakeClarificationStatuses.Answered;
        clarification.AnsweredByMembershipId = ctx.MembershipId;
        clarification.AnsweredAtUtc = clock.UtcNow;
        await store.UpdateClarificationAsync(clarification, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Clarification changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-clarification-answered", "case", caseId.ToString(), "success",
            detail: clarificationId.ToString(), ct: ct);
        return Result.Ok();
    }
}
