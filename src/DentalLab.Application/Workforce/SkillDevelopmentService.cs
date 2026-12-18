// Module 06: lightweight competency development plans and milestones.
// A plan records intent, mentorship and progress evidence; completing a plan
// never verifies a skill — verified qualification still flows only through the
// competency assessment/verification workflow.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class SkillDevelopmentService(
    IWorkforceManagementStore store,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IAuditWriter audit,
    IClock clock)
{
    private const string QualificationNote =
        "Completing a development plan does not verify a qualification; verified competency requires the assessment/verification workflow.";

    private async Task<Dictionary<int, string>> LevelNamesAsync(Guid orgId, CancellationToken ct)
    {
        var frameworks = await store.ListProficiencyFrameworksAsync(orgId, ct);
        var levels = await store.ListProficiencyLevelsAsync(orgId, null, ct);
        var fw = frameworks.FirstOrDefault(f => f.IsDefault && f.IsActive)?.FrameworkId ?? frameworks.FirstOrDefault()?.FrameworkId;
        return levels.Where(l => l.IsActive && (fw == null || l.FrameworkId == fw))
            .GroupBy(l => l.Ordinal).ToDictionary(g => g.Key, g => g.First().Name);
    }

    private static string? LevelName(IReadOnlyDictionary<int, string> levels, int? ordinal) => ordinal switch
    {
        null => null,
        _ when levels.TryGetValue(ordinal.Value, out var n) => n,
        1 => "Awareness", 2 => "Basic", 3 => "Intermediate", 4 => "Advanced", 5 => "Expert",
        _ => $"Level {ordinal}"
    };

    private static Result RequireManage(MembershipContext ctx) =>
        ctx.Has("workforce.development.manage") ? Result.Ok() : Result.Fail(Errors.Forbidden());

    private async Task<DevelopmentPlanView> BuildViewAsync(
        MembershipContext ctx, SkillDevelopmentPlan plan, WorkforceRoster roster,
        Dictionary<Guid, Skill> skills, IReadOnlyDictionary<int, string> levels, DateOnly today, CancellationToken ct)
    {
        var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var comp = await store.GetMemberSkillAsync(ctx.OrgId, plan.MembershipId, plan.TargetSkillId, ct);
        if (comp is null && roster.MemberSkills.Count > 0)
            comp = roster.MemberSkills.FirstOrDefault(s => s.MembershipId == plan.MembershipId && s.SkillId == plan.TargetSkillId);
        var effective = comp is null ? "NoDeclaredSkill" : WorkforceSupport.EffectiveCompetencyStatus(comp, clock.UtcNow);
        var milestones = (await store.ListMilestonesAsync(ctx.OrgId, plan.PlanId, ct)).Select(m =>
        {
            var overdue = m.Status != DevelopmentMilestoneStatuses.Completed && m.DueDate is { } d && d < today;
            return new DevelopmentMilestoneView(m.MilestoneId, m.PlanId, m.Title, m.DueDate, m.Status, overdue,
                m.EvidenceNote, m.EvidenceDocumentId,
                m.CompletedAtUtc.HasValue ? WorkforceSupport.Iso(m.CompletedAtUtc) : null,
                WorkforceSupport.Iso(m.CreatedAtUtc), WorkforceSupport.Iso(m.UpdatedAtUtc),
                RowVersionCodec.ToToken(m.RowVersion) ?? string.Empty);
        }).ToList();
        return new DevelopmentPlanView(
            plan.PlanId, plan.MembershipId, names.GetValueOrDefault(plan.MembershipId, "?"),
            plan.TargetSkillId, skills.GetValueOrDefault(plan.TargetSkillId)?.Name ?? "?",
            effective, comp?.VerifiedLevelOrdinal ?? plan.CurrentLevelOrdinal, LevelName(levels, comp?.VerifiedLevelOrdinal ?? plan.CurrentLevelOrdinal),
            plan.TargetLevelOrdinal, LevelName(levels, plan.TargetLevelOrdinal), plan.Objective,
            plan.MentorMembershipId, plan.MentorMembershipId is { } mid ? names.GetValueOrDefault(mid) : null,
            plan.SupervisorMembershipId, plan.SupervisorMembershipId is { } sid ? names.GetValueOrDefault(sid) : null,
            plan.TargetCompletionDate, plan.Status, plan.AssessmentRequired, plan.ReviewNotes,
            WorkforceSupport.Iso(plan.CreatedAtUtc), WorkforceSupport.Iso(plan.UpdatedAtUtc),
            plan.CompletedAtUtc.HasValue ? WorkforceSupport.Iso(plan.CompletedAtUtc) : null,
            milestones, RowVersionCodec.ToToken(plan.RowVersion) ?? string.Empty, QualificationNote);
    }

    public async Task<Result<IReadOnlyList<DevelopmentPlanView>>> ListAsync(
        MembershipContext ctx, Guid? membershipId = null, Guid? branchId = null, CancellationToken ct = default)
    {
        if (membershipId is { } mid) { if (ctx.MembershipId != mid && !ctx.Has("workforce.read")) return Result<IReadOnlyList<DevelopmentPlanView>>.Fail(Errors.Forbidden()); }
        else if (!ctx.Has("workforce.read")) return Result<IReadOnlyList<DevelopmentPlanView>>.Fail(Errors.Forbidden());
        if (ctx.BranchId.HasValue && branchId.HasValue && ctx.BranchId != branchId)
            return Result<IReadOnlyList<DevelopmentPlanView>>.Fail(Errors.Forbidden());
        var effectiveBranch = ctx.BranchId ?? branchId;
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var memberSet = roster.Members.Where(m => effectiveBranch is null || m.BranchId == null || m.BranchId == effectiveBranch.Value)
            .Select(m => m.MembershipId).ToHashSet();
        var plans = (await store.ListDevelopmentPlansAsync(ctx.OrgId, membershipId, ct))
            .Where(p => memberSet.Contains(p.MembershipId)).ToList();
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var levels = await LevelNamesAsync(ctx.OrgId, ct);
        var today = await TodayAsync(ctx.OrgId, ct);
        var views = new List<DevelopmentPlanView>();
        foreach (var p in plans) views.Add(await BuildViewAsync(ctx, p, roster, skills, levels, today, ct));
        return Result<IReadOnlyList<DevelopmentPlanView>>.Ok(views);
    }

    private async Task<DateOnly> TodayAsync(Guid orgId, CancellationToken ct)
    {
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(tz);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, zone).DateTime);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        }
    }

    public async Task<Result<DevelopmentPlanView>> GetAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        var plan = await store.GetDevelopmentPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<DevelopmentPlanView>.Fail(Errors.NotFound("development-plan", planId.ToString()));
        if (ctx.MembershipId != plan.MembershipId && !ctx.Has("workforce.read"))
            return Result<DevelopmentPlanView>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, plan.MembershipId, ct);
        if (member is null) return Result<DevelopmentPlanView>.Fail(Errors.NotFound("technician", plan.MembershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<DevelopmentPlanView>.Fail(Errors.Forbidden());
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var levels = await LevelNamesAsync(ctx.OrgId, ct);
        var today = await TodayAsync(ctx.OrgId, ct);
        return Result<DevelopmentPlanView>.Ok(await BuildViewAsync(ctx, plan, roster, skills, levels, today, ct));
    }

    private async Task<Result<DevelopmentPlanView>?> BuildSingleAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct)
    {
        var result = await GetAsync(ctx, planId, ct);
        return result.IsSuccess ? result : null;
    }

    private async Task<Result> ValidatePlanFieldsAsync(
        MembershipContext ctx, Guid orgId, string objective, int targetLevelOrdinal, Guid? mentorId,
        Guid? supervisorId, DateOnly? targetDate, CancellationToken ct)
    {
        var obj = WorkforceSupport.BlankToNull(objective);
        if (obj is null || obj.Length is < 3 or > 1000)
            return Result.Fail(Errors.Validation("Development objective is required (3-1000 characters)."));
        if (targetLevelOrdinal is < 1 or > 20)
            return Result.Fail(Errors.Validation("Target level ordinal must be 1-20."));
        var levels = await store.ListProficiencyLevelsAsync(orgId, null, ct);
        if (levels.Count > 0 && !levels.Any(l => l.IsActive && l.Ordinal == targetLevelOrdinal))
            return Result.Fail(Errors.Validation("Target level is not an active proficiency level."));
        if (targetDate is { } td && td < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime).AddYears(-1))
            return Result.Fail(Errors.Validation("Target completion date is unreasonably far in the past."));
        foreach (var pair in new[] { ("mentor", mentorId), ("supervisor", supervisorId) })
        {
            if (pair.Item2 is { } id)
            {
                var m = await store.GetMemberIdentityAsync(orgId, id, ct);
                if (m is null || m.MembershipStatus != "Active")
                    return Result.Fail(Errors.NotFound(pair.Item1, id.ToString()));
            }
        }
        _ = ctx;
        return Result.Ok();
    }

    public async Task<Result<DevelopmentPlanView>> CreateAsync(
        MembershipContext ctx, DevelopmentPlanCreateInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<DevelopmentPlanView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DevelopmentPlanView>.Fail(writable.Error);
        var member = await memberships.GetAsync(input.MembershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
            return Result<DevelopmentPlanView>.Fail(Errors.NotFound("technician", input.MembershipId.ToString()));
        var skill = await store.GetSkillAsync(ctx.OrgId, input.TargetSkillId, ct);
        if (skill is null) return Result<DevelopmentPlanView>.Fail(Errors.NotFound("skill", input.TargetSkillId.ToString()));
        var validation = await ValidatePlanFieldsAsync(ctx, ctx.OrgId, input.Objective, input.TargetLevelOrdinal,
            input.MentorMembershipId, input.SupervisorMembershipId, input.TargetCompletionDate, ct);
        if (validation.IsFailure) return Result<DevelopmentPlanView>.Fail(validation.Error);
        if (input.MentorMembershipId is { } mentor && mentor == input.MembershipId)
            return Result<DevelopmentPlanView>.Fail(Errors.Validation("A technician cannot be their own development mentor."));
        if (input.CurrentLevelOrdinal is { } cl && cl is < 1 or > 20)
            return Result<DevelopmentPlanView>.Fail(Errors.Validation("Current level ordinal must be 1-20."));
        var now = clock.UtcNow;
        var row = new SkillDevelopmentPlan
        {
            PlanId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = input.MembershipId,
            TargetSkillId = input.TargetSkillId, CurrentLevelOrdinal = input.CurrentLevelOrdinal,
            TargetLevelOrdinal = input.TargetLevelOrdinal, Objective = input.Objective.Trim(),
            MentorMembershipId = input.MentorMembershipId, SupervisorMembershipId = input.SupervisorMembershipId,
            TargetCompletionDate = input.TargetCompletionDate, Status = DevelopmentPlanStatuses.Draft,
            AssessmentRequired = input.AssessmentRequired ?? true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddDevelopmentPlanAsync(row, ct);
        foreach (var ms in input.Milestones ?? [])
        {
            var title = WorkforceSupport.BlankToNull(ms.Title);
            if (title is null || title.Length is < 2 or > 200)
                return Result<DevelopmentPlanView>.Fail(Errors.Validation("Milestone title is required (2-200 characters)."));
            await store.AddMilestoneAsync(new DevelopmentMilestone
            {
                MilestoneId = Guid.NewGuid(), OrgId = ctx.OrgId, PlanId = row.PlanId, Title = title,
                DueDate = ms.DueDate, Status = DevelopmentMilestoneStatuses.Pending,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            }, ct);
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.development-plan.created",
            "development-plan", row.PlanId, "success", $"member={row.MembershipId};skill={row.TargetSkillId};target={row.TargetLevelOrdinal}", ct);
        return await GetAsync(ctx, row.PlanId, ct);
    }

    private static readonly Dictionary<string, string[]> AllowedPlanTransitions = new(StringComparer.Ordinal)
    {
        [DevelopmentPlanStatuses.Draft] = [DevelopmentPlanStatuses.Planned, DevelopmentPlanStatuses.Cancelled],
        [DevelopmentPlanStatuses.Planned] = [DevelopmentPlanStatuses.InProgress, DevelopmentPlanStatuses.OnHold, DevelopmentPlanStatuses.Cancelled],
        [DevelopmentPlanStatuses.InProgress] = [DevelopmentPlanStatuses.OnHold, DevelopmentPlanStatuses.AwaitingAssessment, DevelopmentPlanStatuses.Completed, DevelopmentPlanStatuses.Cancelled],
        [DevelopmentPlanStatuses.OnHold] = [DevelopmentPlanStatuses.InProgress, DevelopmentPlanStatuses.Cancelled],
        [DevelopmentPlanStatuses.AwaitingAssessment] = [DevelopmentPlanStatuses.InProgress, DevelopmentPlanStatuses.Completed, DevelopmentPlanStatuses.Cancelled],
        [DevelopmentPlanStatuses.Completed] = [],
        [DevelopmentPlanStatuses.Cancelled] = []
    };

    public async Task<Result<DevelopmentPlanView>> UpdateAsync(
        MembershipContext ctx, Guid planId, DevelopmentPlanUpdateInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<DevelopmentPlanView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DevelopmentPlanView>.Fail(writable.Error);
        var row = await store.GetDevelopmentPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<DevelopmentPlanView>.Fail(Errors.NotFound("development-plan", planId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<DevelopmentPlanView>.Fail(Errors.Conflict("Development plan changed concurrently; reload and retry."));
        if (!DevelopmentPlanStatuses.IsKnown(row.Status) || !DevelopmentPlanStatuses.IsKnown(input.Status))
            return Result<DevelopmentPlanView>.Fail(Errors.Validation("Unknown development plan status."));
        if (DevelopmentPlanStatuses.IsTerminal(row.Status))
            return Result<DevelopmentPlanView>.Fail(Errors.Conflict($"Terminal development plans cannot be edited (current: {row.Status})."));
        if (!AllowedPlanTransitions.GetValueOrDefault(row.Status, []).Contains(input.Status))
            return Result<DevelopmentPlanView>.Fail(Errors.Conflict($"Invalid development plan transition {row.Status} -> {input.Status}."));
        var validation = await ValidatePlanFieldsAsync(ctx, ctx.OrgId, input.Objective, input.TargetLevelOrdinal,
            input.MentorMembershipId, input.SupervisorMembershipId, input.TargetCompletionDate, ct);
        if (validation.IsFailure) return Result<DevelopmentPlanView>.Fail(validation.Error);
        if (input.Status == DevelopmentPlanStatuses.Completed && row.AssessmentRequired)
        {
            var comp = await store.GetMemberSkillAsync(ctx.OrgId, row.MembershipId, row.TargetSkillId, ct);
            var effective = comp is null ? null : WorkforceSupport.EffectiveCompetencyStatus(comp, clock.UtcNow);
            if (comp is null || !CompetencyStatuses.IsVerifiedState(effective)
                || (comp.VerifiedLevelOrdinal ?? 0) < row.TargetLevelOrdinal)
                return Result<DevelopmentPlanView>.Fail(Errors.Conflict(
                    "Development plan completion requires the target competency to be verified through assessment at or above the target level. Move the plan to AwaitingAssessment and complete verification first."));
        }
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Objective = input.Objective.Trim();
        row.TargetLevelOrdinal = input.TargetLevelOrdinal;
        row.MentorMembershipId = input.MentorMembershipId;
        row.SupervisorMembershipId = input.SupervisorMembershipId;
        row.TargetCompletionDate = input.TargetCompletionDate;
        row.AssessmentRequired = input.AssessmentRequired ?? row.AssessmentRequired;
        row.ReviewNotes = WorkforceSupport.BlankToNull(input.ReviewNotes) ?? row.ReviewNotes;
        if (row.ReviewNotes is { Length: > 1000 })
            return Result<DevelopmentPlanView>.Fail(Errors.Validation("Review notes are limited to 1000 characters."));
        row.Status = input.Status;
        row.UpdatedAtUtc = now;
        if (input.Status == DevelopmentPlanStatuses.Completed) row.CompletedAtUtc = now;
        await store.UpdateDevelopmentPlanAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<DevelopmentPlanView>.Fail(Errors.Conflict("Development plan changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.development-plan.updated",
            "development-plan", row.PlanId, "success",
            $"status={previous}->{row.Status};note={WorkforceSupport.BlankToNull(input.Note)}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, NotificationEvents.WorkforceDevelopmentMilestoneDue, "development-plan", row.PlanId,
            ctx.MembershipId, $"{row.PlanId:N}:status:{row.Status}:{now.UtcTicks}", ct);
        return await GetAsync(ctx, row.PlanId, ct);
    }

    public async Task<Result<DevelopmentMilestoneView>> AddMilestoneAsync(
        MembershipContext ctx, Guid planId, DevelopmentMilestoneInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<DevelopmentMilestoneView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DevelopmentMilestoneView>.Fail(writable.Error);
        var plan = await store.GetDevelopmentPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<DevelopmentMilestoneView>.Fail(Errors.NotFound("development-plan", planId.ToString()));
        if (DevelopmentPlanStatuses.IsTerminal(plan.Status))
            return Result<DevelopmentMilestoneView>.Fail(Errors.Conflict("Cannot add milestones to a completed or cancelled plan."));
        var title = WorkforceSupport.BlankToNull(input.Title);
        if (title is null || title.Length is < 2 or > 200)
            return Result<DevelopmentMilestoneView>.Fail(Errors.Validation("Milestone title is required (2-200 characters)."));
        var now = clock.UtcNow;
        var row = new DevelopmentMilestone
        {
            MilestoneId = Guid.NewGuid(), OrgId = ctx.OrgId, PlanId = planId, Title = title,
            DueDate = input.DueDate, Status = DevelopmentMilestoneStatuses.Pending,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddMilestoneAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.development-milestone.created",
            "development-plan", planId, "success", title, ct);
        return Result<DevelopmentMilestoneView>.Ok(ToMilestoneView(row, DateOnly.FromDateTime(now.UtcDateTime)));
    }

    private static DevelopmentMilestoneView ToMilestoneView(DevelopmentMilestone m, DateOnly today) => new(
        m.MilestoneId, m.PlanId, m.Title, m.DueDate, m.Status,
        m.Status != DevelopmentMilestoneStatuses.Completed && m.DueDate is { } d && d < today,
        m.EvidenceNote, m.EvidenceDocumentId,
        m.CompletedAtUtc.HasValue ? WorkforceSupport.Iso(m.CompletedAtUtc) : null,
        WorkforceSupport.Iso(m.CreatedAtUtc), WorkforceSupport.Iso(m.UpdatedAtUtc),
        RowVersionCodec.ToToken(m.RowVersion) ?? string.Empty);

    public async Task<Result<DevelopmentMilestoneView>> UpdateMilestoneAsync(
        MembershipContext ctx, Guid milestoneId, DevelopmentMilestoneUpdateInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<DevelopmentMilestoneView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DevelopmentMilestoneView>.Fail(writable.Error);
        var row = await store.GetMilestoneAsync(ctx.OrgId, milestoneId, ct);
        if (row is null) return Result<DevelopmentMilestoneView>.Fail(Errors.NotFound("development-milestone", milestoneId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<DevelopmentMilestoneView>.Fail(Errors.Conflict("Milestone changed concurrently; reload and retry."));
        var plan = await store.GetDevelopmentPlanAsync(ctx.OrgId, row.PlanId, ct);
        if (plan is null) return Result<DevelopmentMilestoneView>.Fail(Errors.NotFound("development-plan", row.PlanId.ToString()));
        if (DevelopmentPlanStatuses.IsTerminal(plan.Status))
            return Result<DevelopmentMilestoneView>.Fail(Errors.Conflict("Cannot edit milestones of a completed or cancelled plan."));
        var title = WorkforceSupport.BlankToNull(input.Title);
        if (title is null || title.Length is < 2 or > 200)
            return Result<DevelopmentMilestoneView>.Fail(Errors.Validation("Milestone title is required (2-200 characters)."));
        if (!DevelopmentMilestoneStatuses.IsKnown(input.Status))
            return Result<DevelopmentMilestoneView>.Fail(Errors.Validation("Status must be Pending, InProgress or Completed."));
        var note = WorkforceSupport.BlankToNull(input.EvidenceNote);
        if (note is { Length: > 1000 }) return Result<DevelopmentMilestoneView>.Fail(Errors.Validation("Evidence note is limited to 1000 characters."));
        if (input.EvidenceDocumentId is { } docId)
        {
            var doc = await store.GetDocumentAsync(ctx.OrgId, docId, ct);
            if (doc is null) return Result<DevelopmentMilestoneView>.Fail(Errors.NotFound("workforce-document", docId.ToString()));
            if (doc.MembershipId != plan.MembershipId)
                return Result<DevelopmentMilestoneView>.Fail(Errors.Validation("Evidence document must belong to the plan's technician."));
        }
        var now = clock.UtcNow;
        row.Title = title;
        row.DueDate = input.DueDate;
        row.Status = input.Status;
        row.EvidenceNote = note;
        row.EvidenceDocumentId = input.EvidenceDocumentId;
        row.CompletedAtUtc = input.Status == DevelopmentMilestoneStatuses.Completed ? now : null;
        row.UpdatedAtUtc = now;
        await store.UpdateMilestoneAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<DevelopmentMilestoneView>.Fail(Errors.Conflict("Milestone changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.development-milestone.updated",
            "development-plan", row.PlanId, "success", $"milestone={row.MilestoneId};status={row.Status}", ct);
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, ctx.OrgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(tz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        return Result<DevelopmentMilestoneView>.Ok(ToMilestoneView(row, today));
    }
}
