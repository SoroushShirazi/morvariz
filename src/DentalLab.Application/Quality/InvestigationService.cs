// Batch87: investigation + corrective action. Symptom (NCR) stays separate
// from confirmed cause; completion stays separate from verification.
// Verification requires a different person than the responsible one
// (segregation of duties) plus capa.manage.

using DentalLab.Application.Audit;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record InvestigationDetails(
    Guid InvestigationId, Guid NcrId, Guid OwnerMembershipId, string Status,
    DateTimeOffset StartedAtUtc, string? Findings, string? Cause, string CauseStatus,
    Guid? ReviewerMembershipId, DateTimeOffset? ClosedAtUtc,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record CorrectiveActionDetails(
    Guid ActionId, Guid InvestigationId, string Title, Guid ResponsibleMembershipId,
    DateOnly? DueDate, string Status, Guid? EvidenceAssetId, string? CompletionNote,
    string? VerificationResult, Guid? VerifiedByMembershipId, DateTimeOffset? VerifiedAtUtc,
    Guid? EffectivenessReviewId, string? EffectivenessResult, DateTimeOffset? EffectivenessReviewedAtUtc,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record CapaEffectivenessDetails(
    Guid ReviewId, Guid ActionId, string Method, DateOnly WindowStart, DateOnly WindowEnd,
    string Result, Guid? EvidenceAssetId, string Note, Guid ReviewerMembershipId,
    DateTimeOffset ReviewedAtUtc);

public sealed class InvestigationService(
    IQualityInvestigationStore investigations,
    ICorrectiveActionStore actions,
    ICapaEffectivenessReviewStore effectivenessReviews,
    INonconformanceStore ncrs,
    IMembershipStore memberships,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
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

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<Result<Nonconformance>> LoadNcrAsync(MembershipContext ctx, Guid ncrId, CancellationToken ct)
    {
        var ncr = await ncrs.GetAsync(ncrId, ct);
        if (ncr is null || ncr.OrgId != ctx.OrgId)
            return Result<Nonconformance>.Fail(Errors.NotFound("nonconformance", ncrId.ToString()));
        return Result<Nonconformance>.Ok(ncr);
    }

    private async Task<Result<Domain.Identity.Membership>> LoadActiveMemberAsync(
        MembershipContext ctx, Guid membershipId, string resource, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
            return Result<Domain.Identity.Membership>.Fail(Errors.Validation($"{resource} must be an active member of this organization."));
        return Result<Domain.Identity.Membership>.Ok(member);
    }

    public async Task<Result<InvestigationDetails>> GetByNcrAsync(
        MembershipContext ctx, Guid ncrId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<InvestigationDetails>.Fail(Errors.Forbidden());
        var loaded = await LoadNcrAsync(ctx, ncrId, ct);
        if (loaded.IsFailure) return Result<InvestigationDetails>.Fail(loaded.Error);
        var row = await investigations.GetByNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null)
            return Result<InvestigationDetails>.Fail(Errors.NotFound("investigation", ncrId.ToString()));
        return Result<InvestigationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<InvestigationDetails>> StartAsync(
        MembershipContext ctx, Guid ncrId, Guid? ownerId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InvestigationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InvestigationDetails>.Fail(writable.Error);
        var loaded = await LoadNcrAsync(ctx, ncrId, ct);
        if (loaded.IsFailure) return Result<InvestigationDetails>.Fail(loaded.Error);
        var ncr = loaded.Value;
        if (ncr.Status == NonconformanceStatus.Closed)
            return Result<InvestigationDetails>.Fail(Errors.Conflict("A closed record cannot gain an investigation."));
        if (await investigations.GetByNcrAsync(ctx.OrgId, ncrId, ct) is not null)
            return Result<InvestigationDetails>.Fail(Errors.Conflict("This nonconformance already has an investigation."));
        Guid ownerMembershipId = ctx.MembershipId;
        if (ownerId.HasValue)
        {
            var owner = await LoadActiveMemberAsync(ctx, ownerId.Value, "Owner", ct);
            if (owner.IsFailure) return Result<InvestigationDetails>.Fail(owner.Error);
            ownerMembershipId = owner.Value.MembershipId;
        }
        var row = new QualityInvestigation
        {
            InvestigationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            NcrId = ncrId,
            OwnerMembershipId = ownerMembershipId,
            Status = InvestigationStatus.Open,
            StartedAtUtc = clock.UtcNow,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await investigations.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InvestigationDetails>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.investigation.started",
            "nonconformance", ncrId.ToString(), "success", ct: ct);
        return Result<InvestigationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<InvestigationDetails>> UpdateFindingsAsync(
        MembershipContext ctx, Guid investigationId, string? findings, string? cause,
        string? causeStatus, Guid? reviewerId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InvestigationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InvestigationDetails>.Fail(writable.Error);
        var row = await investigations.GetAsync(investigationId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<InvestigationDetails>.Fail(Errors.NotFound("investigation", investigationId.ToString()));
        if (row.Status != InvestigationStatus.Open)
            return Result<InvestigationDetails>.Fail(Errors.Conflict("A closed investigation cannot be edited."));
        findings = BlankToNull(findings);
        if (findings is not null && findings.Length > 2000)
            return Result<InvestigationDetails>.Fail(Errors.Validation("Findings are limited to 2000 characters."));
        cause = BlankToNull(cause);
        if (cause is not null && cause.Length > 1000)
            return Result<InvestigationDetails>.Fail(Errors.Validation("Cause is limited to 1000 characters."));
        if (BlankToNull(causeStatus) is not null)
        {
            if (!Enum.TryParse<CauseStatus>(causeStatus, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                return Result<InvestigationDetails>.Fail(Errors.Validation("Unknown cause status."));
            row.CauseStatus = parsed;
        }
        if (cause is not null && row.CauseStatus == CauseStatus.Unknown)
            return Result<InvestigationDetails>.Fail(Errors.Validation(
                "Recording a cause requires setting its status to Possible or Confirmed — unknown causes are not causes."));
        if (reviewerId.HasValue)
        {
            var reviewer = await LoadActiveMemberAsync(ctx, reviewerId.Value, "Reviewer", ct);
            if (reviewer.IsFailure) return Result<InvestigationDetails>.Fail(reviewer.Error);
            row.ReviewerMembershipId = reviewer.Value.MembershipId;
        }
        if (findings is not null) row.Findings = findings;
        if (cause is not null) row.Cause = cause;
        await investigations.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InvestigationDetails>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.investigation.updated",
            "nonconformance", row.NcrId.ToString(), "success", ct: ct);
        return Result<InvestigationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<InvestigationDetails>> CloseAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<InvestigationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InvestigationDetails>.Fail(writable.Error);
        var row = await investigations.GetAsync(investigationId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<InvestigationDetails>.Fail(Errors.NotFound("investigation", investigationId.ToString()));
        if (row.Status != InvestigationStatus.Open)
            return Result<InvestigationDetails>.Fail(Errors.Conflict("The investigation is already closed."));
        if (string.IsNullOrWhiteSpace(row.Findings))
            return Result<InvestigationDetails>.Fail(Errors.Validation("Findings are required before closing."));
        if (row.CauseStatus != CauseStatus.Confirmed && !row.ReviewerMembershipId.HasValue)
            return Result<InvestigationDetails>.Fail(Errors.Validation(
                "A cause that is not confirmed requires reviewer sign-off before closing."));
        row.Status = InvestigationStatus.Closed;
        row.ClosedAtUtc = clock.UtcNow;
        await investigations.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<InvestigationDetails>.Fail(Errors.Conflict("Investigation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.investigation.closed",
            "nonconformance", row.NcrId.ToString(), "success", ct: ct);
        return Result<InvestigationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<CorrectiveActionDetails>> CreateActionAsync(
        MembershipContext ctx, Guid investigationId, string title, Guid responsibleId,
        DateOnly? dueDate, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CorrectiveActionDetails>.Fail(writable.Error);
        var row = await investigations.GetAsync(investigationId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("investigation", investigationId.ToString()));
        if (row.Status != InvestigationStatus.Open)
            return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Actions can only be added to an open investigation."));
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200)
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        var responsible = await LoadActiveMemberAsync(ctx, responsibleId, "Responsible", ct);
        if (responsible.IsFailure) return Result<CorrectiveActionDetails>.Fail(responsible.Error);
        if (dueDate.HasValue && dueDate.Value <= DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation("Due date must be in the future when set."));
        var action = new CorrectiveAction
        {
            ActionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            InvestigationId = investigationId,
            Title = title,
            ResponsibleMembershipId = responsible.Value.MembershipId,
            DueDate = dueDate,
            Status = CorrectiveActionStatus.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await actions.AddAsync(action, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.action.created",
            "nonconformance", row.NcrId.ToString(), "success", detail: title, ct: ct);
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<CorrectiveActionDetails>> CompleteActionAsync(
        MembershipContext ctx, Guid actionId, string note, Guid? evidenceAssetId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CorrectiveActionDetails>.Fail(writable.Error);
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("action", actionId.ToString()));
        if (action.Status != CorrectiveActionStatus.Open)
            return Result<CorrectiveActionDetails>.Fail(Errors.Conflict($"Only an open action can be completed (current: {action.Status})."));
        if (ctx.MembershipId != action.ResponsibleMembershipId)
        {
            var inv = await investigations.GetAsync(action.InvestigationId, ct);
            if (inv is null || (ctx.MembershipId != inv.OwnerMembershipId && !ctx.IsOwner))
                return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden("Only the responsible person or the investigation owner can complete this action."));
        }
        note = (note ?? string.Empty).Trim();
        if (note.Length is < 3 or > 1000)
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation("A completion note is required (3-1000 characters)."));
        if (evidenceAssetId.HasValue)
        {
            var asset = await assets.GetAsync(evidenceAssetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("asset", evidenceAssetId.Value.ToString()));
            var ncr = await ncrs.GetAsync((await investigations.GetAsync(action.InvestigationId, ct))!.NcrId, ct);
            if (ncr is null || !await caseAssets.ExistsAsync(ctx.OrgId, ncr.CaseId, evidenceAssetId.Value, ct))
                return Result<CorrectiveActionDetails>.Fail(Errors.Validation("Evidence must be a file linked to the action's case."));
        }
        action.CompletionNote = note;
        action.EvidenceAssetId = evidenceAssetId;
        action.Status = CorrectiveActionStatus.Completed;
        await actions.UpdateAsync(action, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.action.completed",
            "nonconformance", action.InvestigationId.ToString(), "success", ct: ct);
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<CorrectiveActionDetails>> VerifyActionAsync(
        MembershipContext ctx, Guid actionId, string result, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CorrectiveActionDetails>.Fail(writable.Error);
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("action", actionId.ToString()));
        if (action.Status != CorrectiveActionStatus.Completed)
            return Result<CorrectiveActionDetails>.Fail(Errors.Conflict($"Only a completed action can be verified (current: {action.Status})."));
        if (ctx.MembershipId == action.ResponsibleMembershipId)
            return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden("Verification requires a different person than the responsible one."));
        result = (result ?? string.Empty).Trim();
        if (result.Length is < 3 or > 1000)
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation("A verification result is required (3-1000 characters)."));
        action.VerificationResult = result;
        action.VerifiedByMembershipId = ctx.MembershipId;
        action.VerifiedAtUtc = clock.UtcNow;
        action.Status = CorrectiveActionStatus.Verified;
        await actions.UpdateAsync(action, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.action.verified",
            "nonconformance", action.InvestigationId.ToString(), "success", ct: ct);
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<CorrectiveActionDetails>> CloseActionAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CorrectiveActionDetails>.Fail(writable.Error);
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("action", actionId.ToString()));
        if (action.Status != CorrectiveActionStatus.Verified)
            return Result<CorrectiveActionDetails>.Fail(Errors.Conflict($"Only a verified action can be closed (current: {action.Status})."));
        if (action.EffectivenessResult != CapaEffectivenessResult.Effective)
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation(
                "Record an independent effectiveness review with result Effective before closing this action."));
        action.Status = CorrectiveActionStatus.Closed;
        await actions.UpdateAsync(action, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.action.closed",
            "nonconformance", action.InvestigationId.ToString(), "success", ct: ct);
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<CorrectiveActionDetails>> GetActionAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("quality.read"))
            return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("action", actionId.ToString()));
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<IReadOnlyList<CapaEffectivenessDetails>>> ListEffectivenessAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("quality.read"))
            return Result<IReadOnlyList<CapaEffectivenessDetails>>.Fail(Errors.Forbidden());
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CapaEffectivenessDetails>>.Fail(
                Errors.NotFound("action", actionId.ToString()));
        var rows = await effectivenessReviews.ListForActionAsync(ctx.OrgId, actionId, ct);
        return Result<IReadOnlyList<CapaEffectivenessDetails>>.Ok(rows.Select(ToEffectivenessDetails).ToList());
    }

    /// <summary>Records an independent effectiveness judgement. The plan/method and
    /// observation window are user-supplied; the platform does not invent an
    /// effectiveness threshold. The action must already be verified, and the
    /// reviewer must be independent of both the responsible person and the
    /// implementation verifier. Prior reviews are never overwritten.</summary>
    public async Task<Result<CorrectiveActionDetails>> SubmitEffectivenessAsync(
        MembershipContext ctx, Guid actionId, string method, DateOnly windowStart,
        DateOnly windowEnd, string result, Guid? evidenceAssetId, string note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CorrectiveActionDetails>.Fail(writable.Error);
        var action = await actions.GetAsync(actionId, ct);
        if (action is null || action.OrgId != ctx.OrgId)
            return Result<CorrectiveActionDetails>.Fail(Errors.NotFound("action", actionId.ToString()));
        if (action.Status != CorrectiveActionStatus.Verified)
            return Result<CorrectiveActionDetails>.Fail(Errors.Conflict(
                $"Effectiveness can only be reviewed for a verified action (current: {action.Status})."));
        if (ctx.MembershipId == action.ResponsibleMembershipId)
            return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden(
                "Effectiveness review requires a different person than the responsible one."));
        if (action.VerifiedByMembershipId.HasValue && action.VerifiedByMembershipId == ctx.MembershipId)
            return Result<CorrectiveActionDetails>.Fail(Errors.Forbidden(
                "Effectiveness review requires a different person than the implementation verifier."));

        method = BlankToNull(method) ?? string.Empty;
        if (method.Length is < 3 or > 1000)
            return Result<CorrectiveActionDetails>.Fail(
                Errors.Validation("An effectiveness method is required (3-1000 characters)."));
        note = BlankToNull(note) ?? string.Empty;
        if (note.Length is < 3 or > 2000)
            return Result<CorrectiveActionDetails>.Fail(
                Errors.Validation("An effectiveness note is required (3-2000 characters)."));
        if (windowEnd < windowStart)
            return Result<CorrectiveActionDetails>.Fail(
                Errors.Validation("The effectiveness window end cannot precede its start."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (windowEnd > today)
            return Result<CorrectiveActionDetails>.Fail(
                Errors.Validation("The effectiveness window must already have ended."));
        if (!Enum.TryParse<CapaEffectivenessResult>(result, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed))
            return Result<CorrectiveActionDetails>.Fail(Errors.Validation(
                "Result must be Effective, PartiallyEffective, Ineffective, or Inconclusive."));

        if (evidenceAssetId.HasValue)
        {
            var asset = await assets.GetAsync(evidenceAssetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<CorrectiveActionDetails>.Fail(
                    Errors.NotFound("asset", evidenceAssetId.Value.ToString()));
            var investigation = await investigations.GetAsync(action.InvestigationId, ct);
            var ncr = investigation is null ? null : await ncrs.GetAsync(investigation.NcrId, ct);
            if (ncr is null || !await caseAssets.ExistsAsync(ctx.OrgId, ncr.CaseId,
                    evidenceAssetId.Value, ct))
                return Result<CorrectiveActionDetails>.Fail(
                    Errors.Validation("Evidence must be a file linked to the action's case."));
        }

        var reviewedAt = clock.UtcNow;
        var review = new CapaEffectivenessReview
        {
            ReviewId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ActionId = actionId,
            Method = method,
            WindowStart = windowStart,
            WindowEnd = windowEnd,
            Result = parsed,
            EvidenceAssetId = evidenceAssetId,
            Note = note,
            ReviewerMembershipId = ctx.MembershipId,
            ReviewedAtUtc = reviewedAt
        };
        await effectivenessReviews.AddAsync(review, ct);
        action.EffectivenessResult = parsed;
        action.EffectivenessReviewId = review.ReviewId;
        action.EffectivenessReviewedAtUtc = reviewedAt;
        await actions.UpdateAsync(action, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CorrectiveActionDetails>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "quality.action.effectiveness-reviewed", "nonconformance",
            action.InvestigationId.ToString(), "success",
            detail: $"{parsed}: {method}", ct: ct);
        return Result<CorrectiveActionDetails>.Ok(ToActionDetails(action));
    }

    public async Task<Result<IReadOnlyList<CorrectiveActionDetails>>> ListActionsAsync(
        MembershipContext ctx, Guid investigationId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("quality.read"))
            return Result<IReadOnlyList<CorrectiveActionDetails>>.Fail(Errors.Forbidden());
        var inv = await investigations.GetAsync(investigationId, ct);
        if (inv is null || inv.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CorrectiveActionDetails>>.Fail(Errors.NotFound("investigation", investigationId.ToString()));
        var rows = await actions.ListForInvestigationAsync(ctx.OrgId, investigationId, ct);
        return Result<IReadOnlyList<CorrectiveActionDetails>>.Ok(rows.Select(ToActionDetails).ToList());
    }

    private static InvestigationDetails ToDetails(QualityInvestigation i) => new(
        i.InvestigationId, i.NcrId, i.OwnerMembershipId, i.Status.ToString(), i.StartedAtUtc,
        i.Findings, i.Cause, i.CauseStatus.ToString(), i.ReviewerMembershipId, i.ClosedAtUtc,
        i.CreatedByMembershipId, i.CreatedAtUtc);

    private static CorrectiveActionDetails ToActionDetails(CorrectiveAction a) => new(
        a.ActionId, a.InvestigationId, a.Title, a.ResponsibleMembershipId, a.DueDate,
        a.Status.ToString(), a.EvidenceAssetId, a.CompletionNote, a.VerificationResult,
        a.VerifiedByMembershipId, a.VerifiedAtUtc, a.EffectivenessReviewId,
        a.EffectivenessResult?.ToString(), a.EffectivenessReviewedAtUtc,
        a.CreatedByMembershipId, a.CreatedAtUtc);

    private static CapaEffectivenessDetails ToEffectivenessDetails(CapaEffectivenessReview r) => new(
        r.ReviewId, r.ActionId, r.Method, r.WindowStart, r.WindowEnd, r.Result.ToString(),
        r.EvidenceAssetId, r.Note, r.ReviewerMembershipId, r.ReviewedAtUtc);
}
