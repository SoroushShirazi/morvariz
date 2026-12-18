// Module 06: evidence-based competency lifecycle and assessments.
// Declarations never verify; only an authorized human decision changes a
// competency to Verified/ConditionallyQualified. Every transition appends
// immutable history + evidence provenance and triggers schedule revalidation.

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

public sealed class WorkforceCompetencyService(
    IWorkforceManagementStore store,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    WorkforceRosterLoader loader,
    WorkforceRevalidationService revalidation,
    NotificationService notifications,
    IAuditWriter audit,
    IClock clock)
{
    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays)> SettingsAsync(Guid orgId, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct);
        if (s is not null) return (s, s.WarningDays());
        var d = new WorkforceSettings { OrgId = orgId, UpdatedAtUtc = clock.UtcNow };
        return (d, d.WarningDays());
    }

    private async Task<Dictionary<int, string>> LevelNamesAsync(Guid orgId, CancellationToken ct)
    {
        var frameworks = await store.ListProficiencyFrameworksAsync(orgId, ct);
        var levels = await store.ListProficiencyLevelsAsync(orgId, null, ct);
        var frameworkId = frameworks.FirstOrDefault(f => f.IsDefault && f.IsActive)?.FrameworkId
            ?? frameworks.FirstOrDefault()?.FrameworkId;
        var active = levels.Where(l => l.IsActive && (frameworkId == null || l.FrameworkId == frameworkId)).ToList();
        var map = active.GroupBy(l => l.Ordinal).ToDictionary(g => g.Key, g => g.First().Name);
        return map;
    }

    private static string? LevelName(IReadOnlyDictionary<int, string> levels, int? ordinal)
    {
        if (ordinal is null) return null;
        if (levels.TryGetValue(ordinal.Value, out var name)) return name;
        return ordinal.Value switch
        {
            1 => "Awareness", 2 => "Basic", 3 => "Intermediate", 4 => "Advanced", 5 => "Expert",
            _ => $"Level {ordinal.Value}"
        };
    }

    private async Task<Result<DateTimeOffset>> ValidateLevelExistsAsync(Guid orgId, int ordinal, CancellationToken ct)
    {
        if (ordinal is < 1 or > 20)
            return Result<DateTimeOffset>.Fail(Errors.Validation("Proficiency level ordinal must be 1-20."));
        var levels = await store.ListProficiencyLevelsAsync(orgId, null, ct);
        if (levels.Count > 0)
        {
            var frameworks = await store.ListProficiencyFrameworksAsync(orgId, ct);
            var defaultId = frameworks.FirstOrDefault(f => f.IsDefault && f.IsActive)?.FrameworkId
                ?? frameworks.FirstOrDefault()?.FrameworkId;
            var exists = levels.Any(l => l.Ordinal == ordinal && l.IsActive
                && (defaultId == null || l.FrameworkId == defaultId));
            if (!exists) return Result<DateTimeOffset>.Fail(Errors.Validation("Unknown or inactive proficiency level ordinal."));
        }
        return Result<DateTimeOffset>.Ok(clock.UtcNow);
    }

    private async Task<Result> ValidateDocumentAsync(Guid orgId, Guid membershipId, Guid? documentId, CancellationToken ct)
    {
        if (documentId is null) return Result.Ok();
        var doc = await store.GetDocumentAsync(orgId, documentId.Value, ct);
        if (doc is null) return Result.Fail(Errors.NotFound("workforce-document", documentId.Value.ToString()));
        if (doc.MembershipId != membershipId)
            return Result.Fail(Errors.Validation("Evidence document must belong to the same technician."));
        return Result.Ok();
    }

    private static bool CanReadSubject(MembershipContext ctx, Guid subjectId) =>
        ctx.MembershipId == subjectId || ctx.Has("workforce.read") || ctx.Has("users.read");

    private async Task<Error?> CheckSoDAsync(
        MembershipContext ctx, Guid subjectMembershipId, string? reason, string action, CancellationToken ct)
    {
        if (ctx.MembershipId != subjectMembershipId) return null;
        var (settings, _) = await SettingsAsync(ctx.OrgId, ct);
        if (!settings.SeparationOfDutiesEnabled) return null;
        if (!settings.AllowSelfApprovalException)
            return Errors.Forbidden($"Separation of duties: a technician cannot {action} their own competency or certification.");
        if (!ctx.Has("workforce.manage"))
            return Errors.Forbidden("The self-approval exception requires workforce.manage in addition to verification permission.");
        if (string.IsNullOrWhiteSpace(reason))
            return Errors.Validation("A written reason is required when using the configured self-approval exception.");
        return null;
    }

    private async Task NotifyReviewersAsync(Guid orgId, Guid actor, string eventType, Guid resourceId, string suffix, CancellationToken ct)
    {
        var users = (await store.ListUserIdsForPermissionAsync(orgId, "workforce.assess", ct))
            .Concat(await store.ListUserIdsForPermissionAsync(orgId, "workforce.verify", ct))
            .Distinct().ToList();
        await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId, users, eventType, "workforce",
            "competency", resourceId, actor, suffix, ct);
    }

    private async Task TryRevalidateAsync(MembershipContext ctx, Guid membershipId, string trigger, string reason, CancellationToken ct)
    {
        try { await revalidation.RevalidateForMembershipAsync(ctx.OrgId, ctx.MembershipId, membershipId, trigger, reason, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* non-blocking review marker */ }
    }

    // ---------------------------------------------------------------------
    // Mapping
    // ---------------------------------------------------------------------
    private async Task<MemberCompetencyView> ToCompetencyViewAsync(
        Guid orgId, MemberSkill row, string memberName, Dictionary<Guid, Skill> skills,
        Dictionary<Guid, SkillDefinitionProfile> profiles, Dictionary<Guid, SkillCategory> categories,
        Dictionary<Guid, string> memberNames, Dictionary<int, string> levels, IReadOnlyList<int> warningDays)
    {
        _ = warningDays;
        var now = clock.UtcNow;
        var effective = WorkforceSupport.EffectiveCompetencyStatus(row, now);
        var name = skills.GetValueOrDefault(row.SkillId)?.Name ?? "?";
        profiles.TryGetValue(row.SkillId, out var prof);
        var category = prof?.CategoryId is { } cid ? categories.GetValueOrDefault(cid)?.Name : null;
        var assessorName = row.AssessorMembershipId is { } aid ? memberNames.GetValueOrDefault(aid) : null;
        return new MemberCompetencyView(
            row.MembershipId, memberName, row.SkillId, name, prof?.Code, category, effective, effective,
            row.Level, row.ClaimedLevelOrdinal, LevelName(levels, row.ClaimedLevelOrdinal),
            row.VerifiedLevelOrdinal, LevelName(levels, row.VerifiedLevelOrdinal),
            row.AssessorMembershipId, assessorName,
            row.AssessedAtUtc.HasValue ? WorkforceSupport.Iso(row.AssessedAtUtc) : null,
            row.EffectiveFromUtc.HasValue ? WorkforceSupport.Iso(row.EffectiveFromUtc) : null,
            row.ExpiresAtUtc.HasValue ? WorkforceSupport.Iso(row.ExpiresAtUtc) : null,
            row.NextAssessmentDueAtUtc.HasValue ? WorkforceSupport.Iso(row.NextAssessmentDueAtUtc) : null,
            row.EvidenceDocumentId, row.EvidenceNote, row.Restrictions, row.VerificationSource,
            WorkforceSupport.Iso(row.UpdatedAtUtc ?? row.GrantedAtUtc),
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty);
    }

    private async Task<Result<(WorkforceMemberIdentityRow Member, string MemberName, Dictionary<Guid, Skill> Skills, Dictionary<Guid, SkillDefinitionProfile> Profiles, Dictionary<Guid, SkillCategory> Categories, Dictionary<Guid, string> Names, Dictionary<int, string> Levels)>> LoadMetaAsync(
        Guid orgId, Guid membershipId, CancellationToken ct)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var member = roster.Members.FirstOrDefault(m => m.MembershipId == membershipId);
        if (member is null) return Result<(WorkforceMemberIdentityRow, string, Dictionary<Guid, Skill>, Dictionary<Guid, SkillDefinitionProfile>, Dictionary<Guid, SkillCategory>, Dictionary<Guid, string>, Dictionary<int, string>)>.Fail(
            Errors.NotFound("technician", membershipId.ToString()));
        var skills = (await store.ListSkillsAsync(orgId, ct)).ToDictionary(s => s.SkillId);
        var profiles = (await store.ListSkillProfilesAsync(orgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(orgId, ct)).ToDictionary(c => c.CategoryId);
        var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var levels = await LevelNamesAsync(orgId, ct);
        return Result<(WorkforceMemberIdentityRow, string, Dictionary<Guid, Skill>, Dictionary<Guid, SkillDefinitionProfile>, Dictionary<Guid, SkillCategory>, Dictionary<Guid, string>, Dictionary<int, string>)>.Ok(
            (member, member.DisplayName, skills, profiles, categories, names, levels));
    }

    // ---------------------------------------------------------------------
    // Queries
    // ---------------------------------------------------------------------
    public async Task<Result<IReadOnlyList<MemberCompetencyView>>> ListMemberCompetenciesAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!CanReadSubject(ctx, membershipId)) return Result<IReadOnlyList<MemberCompetencyView>>.Fail(Errors.Forbidden());
        var meta = await LoadMetaAsync(ctx.OrgId, membershipId, ct);
        if (meta.IsFailure) return Result<IReadOnlyList<MemberCompetencyView>>.Fail(meta.Error);
        var (member, mName, skills, profiles, categories, names, levels) = meta.Value;
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<MemberCompetencyView>>.Fail(Errors.Forbidden());
        var rows = await store.ListMemberSkillsAsync(ctx.OrgId, membershipId, ct);
        var (_, warnings) = await SettingsAsync(ctx.OrgId, ct);
        var list = new List<MemberCompetencyView>();
        foreach (var r in rows)
            list.Add(await ToCompetencyViewAsync(ctx.OrgId, r, mName, skills, profiles, categories, names, levels, warnings));
        return Result<IReadOnlyList<MemberCompetencyView>>.Ok(list);
    }

    public async Task<Result<CompetencyDetailView>> GetCompetencyAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CancellationToken ct = default)
    {
        if (!CanReadSubject(ctx, membershipId)) return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var meta = await LoadMetaAsync(ctx.OrgId, membershipId, ct);
        if (meta.IsFailure) return Result<CompetencyDetailView>.Fail(meta.Error);
        var (member, mName, skills, profiles, categories, names, levels) = meta.Value;
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        var (_, warnings) = await SettingsAsync(ctx.OrgId, ct);
        var view = await ToCompetencyViewAsync(ctx.OrgId, row, mName, skills, profiles, categories, names, levels, warnings);
        var history = (await store.ListCompetencyHistoryAsync(ctx.OrgId, membershipId, skillId, ct))
            .Select(h => new CompetencyHistoryView(h.HistoryId, h.PreviousStatus, h.NewStatus,
                h.PreviousLevelOrdinal, h.NewLevelOrdinal, h.ActorMembershipId,
                names.GetValueOrDefault(h.ActorMembershipId), h.Reason, h.EvidenceReference,
                h.AssessmentId, WorkforceSupport.Iso(h.OccurredAtUtc))).ToList();
        var evidence = (await store.ListSkillEvidenceAsync(ctx.OrgId, membershipId, skillId, ct))
            .Select(e => new CompetencyEvidenceView(e.EvidenceId, e.Kind, e.Detail, e.ActorMembershipId,
                names.GetValueOrDefault(e.ActorMembershipId), WorkforceSupport.Iso(e.CreatedAtUtc))).ToList();
        var assessments = (await store.ListCompetencyAssessmentsAsync(ctx.OrgId, membershipId, null, null, 100, ct))
            .Where(a => a.SkillId == skillId)
            .Select(a => ToAssessmentView(a, names, skills, names)).ToList();
        return Result<CompetencyDetailView>.Ok(new CompetencyDetailView(view, history, evidence, assessments));
    }

    public async Task<Result<IReadOnlyList<MemberCompetencyView>>> ListReviewQueueAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<IReadOnlyList<MemberCompetencyView>>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !CompetencyStatuses.IsKnown(status))
            return Result<IReadOnlyList<MemberCompetencyView>>.Fail(Errors.Validation("Unknown competency status filter."));
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var names = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        var profiles = (await store.ListSkillProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(ctx.OrgId, ct)).ToDictionary(c => c.CategoryId);
        var levels = await LevelNamesAsync(ctx.OrgId, ct);
        var (_, warnings) = await SettingsAsync(ctx.OrgId, ct);
        var rows = await store.ListMemberSkillsAsync(ctx.OrgId, null, ct);
        var queueStatuses = new HashSet<string>(StringComparer.Ordinal)
        {
            CompetencyStatuses.SelfDeclared, CompetencyStatuses.PendingAssessment,
            CompetencyStatuses.UnderReview, CompetencyStatuses.LegacyUnverified
        };
        var filtered = rows.Where(r => !string.IsNullOrWhiteSpace(status)
                ? string.Equals(WorkforceSupport.EffectiveCompetencyStatus(r, clock.UtcNow), status, StringComparison.OrdinalIgnoreCase)
                : queueStatuses.Contains(WorkforceSupport.EffectiveCompetencyStatus(r, clock.UtcNow)))
            .Where(r => !roster.PortalMembershipIds.Contains(r.MembershipId))
            .OrderByDescending(r => r.UpdatedAtUtc ?? r.GrantedAtUtc).ThenBy(r => r.MembershipId).Take(200).ToList();
        var views = new List<MemberCompetencyView>();
        foreach (var r in filtered)
            views.Add(await ToCompetencyViewAsync(ctx.OrgId, r, names.GetValueOrDefault(r.MembershipId, "?"),
                skills, profiles, categories, names, levels, warnings));
        return Result<IReadOnlyList<MemberCompetencyView>>.Ok(views);
    }

    // ---------------------------------------------------------------------
    // Declaration and submission
    // ---------------------------------------------------------------------
    private async Task<Result<MemberSkill>> LoadOrCreateCompetencyAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, bool createIfMissing, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<MemberSkill>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (member.Status != MembershipStatus.Active)
            return Result<MemberSkill>.Fail(Errors.Forbidden("Only an active member can hold or declare competencies."));
        var roster = await loader.LoadRosterAsync(ctx.OrgId, ct);
        var profile = roster.Profiles.GetValueOrDefault(membershipId);
        if (profile is not null && profile.OperationalStatus is WorkforceOperationalStatuses.Suspended or WorkforceOperationalStatuses.Archived)
            return Result<MemberSkill>.Fail(Errors.Forbidden("Suspended or archived technicians cannot change competencies."));
        var skillRow = await store.GetSkillAsync(ctx.OrgId, skillId, ct);
        if (skillRow is null) return Result<MemberSkill>.Fail(Errors.NotFound("skill", skillId.ToString()));
        var skillProfile = await store.GetSkillProfileAsync(ctx.OrgId, skillId, ct);
        if (skillProfile is { IsActive: false })
            return Result<MemberSkill>.Fail(Errors.Validation("This skill definition is inactive."));
        var existing = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (existing is not null) return Result<MemberSkill>.Ok(existing);
        if (!createIfMissing) return Result<MemberSkill>.Fail(Errors.NotFound("competency", skillId.ToString()));
        var now = clock.UtcNow;
        var row = new MemberSkill
        {
            MembershipId = membershipId, OrgId = ctx.OrgId, SkillId = skillId, GrantedAtUtc = now,
            Status = CompetencyStatuses.SelfDeclared, UpdatedAtUtc = now
        };
        await store.AddMemberSkillAsync(row, ct);
        return Result<MemberSkill>.Ok(row);
    }

    public async Task<Result<CompetencyDetailView>> DeclareAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencyDeclarationInput input,
        CancellationToken ct = default)
    {
        if (ctx.MembershipId != membershipId && !ctx.Has("workforce.manage"))
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<CompetencyDetailView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (member.Status != MembershipStatus.Active)
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden("Only an active member can declare a skill."));
        var skillRow = await store.GetSkillAsync(ctx.OrgId, skillId, ct);
        if (skillRow is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("skill", skillId.ToString()));
        var load = await LoadOrCreateCompetencyAsync(ctx, membershipId, skillId, false, ct);
        if (load.IsFailure && load.Error!.Code != "not-found")
            return Result<CompetencyDetailView>.Fail(load.Error);
        MemberSkill? row = load.IsSuccess ? load.Value : null;
        if (row is not null)
        {
            var eff = WorkforceSupport.EffectiveCompetencyStatus(row, clock.UtcNow);
            if (CompetencyStatuses.IsVerifiedState(eff))
                return Result<CompetencyDetailView>.Fail(Errors.Conflict("Skill is already verified; request reassessment instead of re-declaring."));
            if (row.Status is CompetencyStatuses.Suspended or CompetencyStatuses.Revoked)
                return Result<CompetencyDetailView>.Fail(Errors.Conflict("Suspended or revoked competency cannot be re-declared without reviewer action."));
            if (row.Status is CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview)
                return Result<CompetencyDetailView>.Fail(Errors.Conflict("Competency is already under review."));
        }
        if (input.ClaimedLevelOrdinal is { } claimed)
        {
            var levelCheck = await ValidateLevelExistsAsync(ctx.OrgId, claimed, ct);
            if (levelCheck.IsFailure) return Result<CompetencyDetailView>.Fail(levelCheck.Error);
        }
        var evidenceNote = WorkforceSupport.BlankToNull(input.EvidenceNote);
        if (evidenceNote is { Length: > 2000 })
            return Result<CompetencyDetailView>.Fail(Errors.Validation("Evidence note is limited to 2000 characters."));
        var docCheck = await ValidateDocumentAsync(ctx.OrgId, membershipId, input.EvidenceDocumentId, ct);
        if (docCheck.IsFailure) return Result<CompetencyDetailView>.Fail(docCheck.Error);
        var now = clock.UtcNow;
        string previousStatus;
        int? previousLevel;
        if (row is null)
        {
            row = new MemberSkill
            {
                MembershipId = membershipId, OrgId = ctx.OrgId, SkillId = skillId, GrantedAtUtc = now
            };
            await store.AddMemberSkillAsync(row, ct);
            previousStatus = CompetencyStatuses.LegacyUnverified;
            previousLevel = null;
        }
        else
        {
            previousStatus = row.Status;
            previousLevel = row.VerifiedLevelOrdinal;
        }
        row.Status = CompetencyStatuses.SelfDeclared;
        row.ClaimedLevelOrdinal = input.ClaimedLevelOrdinal;
        row.EvidenceNote = evidenceNote;
        row.EvidenceDocumentId = input.EvidenceDocumentId;
        row.VerifiedLevelOrdinal = null;
        row.AssessorMembershipId = null;
        row.AssessedAtUtc = null;
        row.EffectiveFromUtc = null;
        row.ExpiresAtUtc = null;
        row.NextAssessmentDueAtUtc = null;
        row.Restrictions = null;
        row.VerificationSource = null;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddSkillEvidenceAsync(new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            Kind = SkillEvidenceKind.Declared, Detail = evidenceNote ?? "Skill declaration submitted",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        }, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previousStatus, NewStatus = CompetencyStatuses.SelfDeclared,
            PreviousLevelOrdinal = previousLevel, NewLevelOrdinal = null,
            ActorMembershipId = ctx.MembershipId, Reason = "Skill declaration recorded", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.declared",
            "competency", membershipId, "success", $"skill={skillId};claimed={input.ClaimedLevelOrdinal}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    public async Task<Result<CompetencyDetailView>> SubmitAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencySubmitInput? input = null,
        CancellationToken ct = default)
    {
        if (ctx.MembershipId != membershipId && !ctx.Has("workforce.manage"))
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        if (row.Status != CompetencyStatuses.SelfDeclared)
            return Result<CompetencyDetailView>.Fail(Errors.Conflict(
                $"Only a self-declared competency can be submitted (current: {row.Status})."));
        if (input?.EvidenceNote is not null)
        {
            var note = WorkforceSupport.BlankToNull(input.EvidenceNote);
            if (note is { Length: > 2000 }) return Result<CompetencyDetailView>.Fail(Errors.Validation("Evidence note is limited to 2000 characters."));
            row.EvidenceNote = note;
        }
        if (input?.EvidenceDocumentId is not null)
        {
            var docCheck = await ValidateDocumentAsync(ctx.OrgId, membershipId, input.EvidenceDocumentId, ct);
            if (docCheck.IsFailure) return Result<CompetencyDetailView>.Fail(docCheck.Error);
            row.EvidenceDocumentId = input.EvidenceDocumentId;
        }
        if (string.IsNullOrWhiteSpace(row.EvidenceNote) && row.EvidenceDocumentId is null)
            return Result<CompetencyDetailView>.Fail(Errors.Validation(
                "Provide an evidence summary or upload a private supporting document before submitting."));
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = CompetencyStatuses.PendingAssessment;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddSkillEvidenceAsync(new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            Kind = SkillEvidenceKind.EvidenceSubmitted,
            Detail = row.EvidenceNote ?? $"Evidence document {row.EvidenceDocumentId}", ActorMembershipId = ctx.MembershipId,
            CreatedAtUtc = now
        }, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previous, NewStatus = CompetencyStatuses.PendingAssessment,
            ActorMembershipId = ctx.MembershipId, Reason = "Submitted for review and assessment", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.submitted",
            "competency", membershipId, "success", $"skill={skillId}", ct);
        await NotifyReviewersAsync(ctx.OrgId, ctx.MembershipId, NotificationEvents.WorkforceCompetencySubmitted,
            membershipId, $"{skillId:N}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    public async Task<Result<CompetencyDetailView>> RequestEvidenceAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencyEvidenceRequestInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.assess") && !ctx.Has("workforce.verify"))
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var note = WorkforceSupport.BlankToNull(input.Note);
        if (note is null || note.Length is < 3 or > 1000)
            return Result<CompetencyDetailView>.Fail(Errors.Validation("Evidence request note is required (3-1000 characters)."));
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        if (row.Status is not (CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview or CompetencyStatuses.SelfDeclared))
            return Result<CompetencyDetailView>.Fail(Errors.Conflict($"Evidence can only be requested while review is open (current: {row.Status})."));
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = CompetencyStatuses.UnderReview;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previous, NewStatus = CompetencyStatuses.UnderReview,
            ActorMembershipId = ctx.MembershipId, Reason = $"Additional evidence requested: {note}", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.evidence-requested",
            "competency", membershipId, "success", $"skill={skillId};{note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            membershipId, NotificationEvents.WorkforceEvidenceRequested, "competency", membershipId,
            ctx.MembershipId, $"{skillId:N}:{now.UtcTicks}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    private async Task<Result<(DateTimeOffset EffectiveFrom, DateTimeOffset? ExpiresAt)>> ValidateVerificationAsync(
        MembershipContext ctx, Guid skillId, int verifiedLevelOrdinal, DateTimeOffset? effectiveFrom,
        DateTimeOffset? expiresAt, DateTimeOffset? nextAssessmentDue, string? restrictions,
        string? note, CancellationToken ct)
    {
        var level = await ValidateLevelExistsAsync(ctx.OrgId, verifiedLevelOrdinal, ct);
        if (level.IsFailure) return Result<(DateTimeOffset, DateTimeOffset?)>.Fail(level.Error);
        var effective = effectiveFrom ?? clock.UtcNow;
        var expiry = expiresAt;
        if (expiry is null)
        {
            var profile = await store.GetSkillProfileAsync(ctx.OrgId, skillId, ct);
            if (profile?.DefaultValidityDays is { } days && days > 0)
                expiry = effective.AddDays(days);
        }
        if (expiry is not null && expiry <= effective)
            return Result<(DateTimeOffset, DateTimeOffset?)>.Fail(
                Errors.Validation("Expiry must be after the effective date."));
        if (nextAssessmentDue is not null && nextAssessmentDue <= clock.UtcNow.AddMinutes(-1))
            return Result<(DateTimeOffset, DateTimeOffset?)>.Fail(
                Errors.Validation("Next assessment due must be in the future."));
        if (WorkforceSupport.BlankToNull(restrictions) is { Length: > 500 })
            return Result<(DateTimeOffset, DateTimeOffset?)>.Fail(
                Errors.Validation("Restrictions are limited to 500 characters."));
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length is < 3 or > 1000)
            return Result<(DateTimeOffset, DateTimeOffset?)>.Fail(
                Errors.Validation("A verification reason/note is required (3-1000 characters)."));
        return Result<(DateTimeOffset, DateTimeOffset?)>.Ok((effective, expiry));
    }

    private async Task ApplyVerificationAsync(
        MembershipContext ctx, MemberSkill row, int levelOrdinal, DateTimeOffset effectiveFrom,
        DateTimeOffset? expiresAt, DateTimeOffset? nextAssessmentDue, string? restrictions,
        string note, string sourceAction, Guid? assessmentId, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<int, string> levels, bool conditionallyQualified, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var previousStatus = row.Status;
        var previousLevel = row.VerifiedLevelOrdinal;
        var restrictionsText = WorkforceSupport.BlankToNull(restrictions);
        var newStatus = conditionallyQualified || !string.IsNullOrWhiteSpace(restrictionsText)
            ? CompetencyStatuses.ConditionallyQualified : CompetencyStatuses.Verified;
        row.Status = newStatus;
        row.VerifiedLevelOrdinal = levelOrdinal;
        row.AssessorMembershipId = ctx.MembershipId;
        row.AssessedAtUtc = now;
        row.EffectiveFromUtc = effectiveFrom;
        row.ExpiresAtUtc = expiresAt;
        row.NextAssessmentDueAtUtc = nextAssessmentDue;
        row.Restrictions = restrictionsText;
        row.Level = LevelName(levels, levelOrdinal);
        row.VerificationSource = CompetencyVerificationSources.Module06;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddSkillEvidenceAsync(new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = row.MembershipId, SkillId = row.SkillId,
            Kind = SkillEvidenceKind.Verified, Detail = $"Verified level {levelOrdinal} via {sourceAction}: {note}",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
        }, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = row.MembershipId, SkillId = row.SkillId,
            PreviousStatus = previousStatus, NewStatus = newStatus, PreviousLevelOrdinal = previousLevel,
            NewLevelOrdinal = levelOrdinal, ActorMembershipId = ctx.MembershipId,
            Reason = note.Length > 500 ? note[..500] : note,
            EvidenceReference = row.EvidenceDocumentId?.ToString(), AssessmentId = assessmentId,
            OccurredAtUtc = now
        }, ct);
        _ = names;
    }

    public async Task<Result<CompetencyDetailView>> ApproveAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencyApproveInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CompetencyDetailView>.Fail(Errors.Conflict("Competency changed concurrently; reload and retry."));
        var pendingAssessment = (await store.ListCompetencyAssessmentsAsync(ctx.OrgId, membershipId, null, true, 50, ct))
            .Any(a => a.SkillId == skillId);
        if (pendingAssessment)
            return Result<CompetencyDetailView>.Fail(Errors.Conflict(
                "A scheduled assessment is pending; complete the assessment before direct verification."));
        var sod = await CheckSoDAsync(ctx, membershipId, input.Note, "verify", ct);
        if (sod is not null) return Result<CompetencyDetailView>.Fail(sod);
        if (row.Status is not (CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview or CompetencyStatuses.LegacyUnverified))
            return Result<CompetencyDetailView>.Fail(Errors.Conflict(
                $"Only submitted/under-review/legacy-unverified competencies can be verified (current: {row.Status})."));
        var validation = await ValidateVerificationAsync(ctx, skillId, input.VerifiedLevelOrdinal,
            input.EffectiveFromUtc, input.ExpiresAtUtc, input.NextAssessmentDueAtUtc, input.Restrictions,
            input.Note, ct);
        if (validation.IsFailure) return Result<CompetencyDetailView>.Fail(validation.Error);
        var (effective, expiry) = validation.Value;
        var meta = await LoadMetaAsync(ctx.OrgId, membershipId, ct);
        if (meta.IsFailure) return Result<CompetencyDetailView>.Fail(meta.Error);
        await ApplyVerificationAsync(ctx, row, input.VerifiedLevelOrdinal, effective, expiry,
            input.NextAssessmentDueAtUtc, input.Restrictions, input.Note.Trim(), "approval", null,
            meta.Value.Names, meta.Value.Levels, input.ConditionallyQualified == true, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CompetencyDetailView>.Fail(Errors.Conflict("Competency changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.verified",
            "competency", membershipId, "success",
            $"skill={skillId};level={input.VerifiedLevelOrdinal};status={row.Status};expiry={expiry:O};selfException={ctx.MembershipId == membershipId};note={input.Note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            membershipId, NotificationEvents.WorkforceCompetencyVerified, "competency", membershipId,
            ctx.MembershipId, $"{skillId:N}:{clock.UtcNow.UtcTicks}", ct);
        await TryRevalidateAsync(ctx, membershipId, "competency-verified", $"Competency for skill {skillId} verified at level {input.VerifiedLevelOrdinal}.", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    public async Task<Result<CompetencyDetailView>> RejectAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencyRejectInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var reason = WorkforceSupport.BlankToNull(input.Reason);
        if (reason is null || reason.Length is < 3 or > 1000)
            return Result<CompetencyDetailView>.Fail(Errors.Validation("A rejection reason is required (3-1000 characters)."));
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        var sod = await CheckSoDAsync(ctx, membershipId, reason, "reject", ct);
        if (sod is not null) return Result<CompetencyDetailView>.Fail(sod);
        if (row.Status is not (CompetencyStatuses.SelfDeclared or CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview))
            return Result<CompetencyDetailView>.Fail(Errors.Conflict($"Only an open declaration can be rejected (current: {row.Status})."));
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = CompetencyStatuses.Rejected;
        row.VerifiedLevelOrdinal = null;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previous, NewStatus = CompetencyStatuses.Rejected,
            ActorMembershipId = ctx.MembershipId, Reason = reason, OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.rejected",
            "competency", membershipId, "success", $"skill={skillId};{reason}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            membershipId, NotificationEvents.WorkforceCompetencyRejected, "competency", membershipId,
            ctx.MembershipId, $"{skillId:N}:{now.UtcTicks}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    public async Task<Result<CompetencyDetailView>> ReassessAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, CompetencyReassessInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.assess") && !ctx.Has("workforce.verify"))
            return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var note = WorkforceSupport.BlankToNull(input.Note);
        if (note is null || note.Length is < 3 or > 1000)
            return Result<CompetencyDetailView>.Fail(Errors.Validation("A reassessment reason is required (3-1000 characters)."));
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        var effective = WorkforceSupport.EffectiveCompetencyStatus(row, clock.UtcNow);
        if (effective is CompetencyStatuses.PendingAssessment or CompetencyStatuses.UnderReview or CompetencyStatuses.SelfDeclared)
            return Result<CompetencyDetailView>.Fail(Errors.Conflict("A declaration for this competency is already open."));
        var now = clock.UtcNow;
        var nextDue = input.ScheduledForUtc ?? now.AddDays(30);
        if (nextDue < now.AddMinutes(-1))
            return Result<CompetencyDetailView>.Fail(Errors.Validation("Scheduled reassessment cannot be in the past."));
        var previous = row.Status;
        if (!CompetencyStatuses.IsVerifiedState(effective) || input.ScheduledForUtc is not null)
        {
            if (!CompetencyStatuses.IsVerifiedState(effective)) row.Status = CompetencyStatuses.PendingAssessment;
        }
        row.NextAssessmentDueAtUtc = nextDue;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previous, NewStatus = row.Status, PreviousLevelOrdinal = row.VerifiedLevelOrdinal,
            NewLevelOrdinal = row.VerifiedLevelOrdinal, ActorMembershipId = ctx.MembershipId,
            Reason = $"Reassessment requested: {note}", OccurredAtUtc = now
        }, ct);
        Guid? assessmentId = null;
        if (input.AssessorMembershipId is { } assessorId)
        {
            var assessor = await memberships.GetAsync(assessorId, ct);
            if (assessor is null || assessor.OrgId != ctx.OrgId || assessor.Status != MembershipStatus.Active)
                return Result<CompetencyDetailView>.Fail(Errors.NotFound("assessor", assessorId.ToString()));
            var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
            if (assessorId == membershipId && settings is not null && settings.SeparationOfDutiesEnabled
                && !settings.AllowSelfApprovalException)
                return Result<CompetencyDetailView>.Fail(Errors.Forbidden("Self-assessment is not allowed by policy."));
            var assessment = new CompetencyAssessment
            {
                AssessmentId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
                Method = "Reassessment", Result = CompetencyAssessmentResults.Pending,
                AssessorMembershipId = assessorId, ScheduledForUtc = nextDue,
                PreviousStatus = previous, PreviousLevelOrdinal = row.VerifiedLevelOrdinal,
                ClaimedLevelOrdinal = row.ClaimedLevelOrdinal, CriteriaNotes = note,
                NextAssessmentDueAtUtc = nextDue, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddCompetencyAssessmentAsync(assessment, ct);
            assessmentId = assessment.AssessmentId;
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.reassess-requested",
            "competency", membershipId, "success", $"skill={skillId};due={nextDue:O};{note}", ct);
        if (input.AssessorMembershipId is { } assigned)
            await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
                assigned, NotificationEvents.WorkforceAssessmentScheduled, "competency-assessment", assessmentId,
                ctx.MembershipId, $"{assessmentId:N}:{assigned:N}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            membershipId, NotificationEvents.WorkforceEvidenceRequested, "competency", membershipId,
            ctx.MembershipId, $"{skillId:N}:reassess:{now.UtcTicks}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    public async Task<Result<CompetencyDetailView>> SetStatusAsync(
        MembershipContext ctx, Guid membershipId, Guid skillId, string status, string reason,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<CompetencyDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyDetailView>.Fail(writable.Error);
        var target = (status ?? string.Empty).Trim();
        if (target is not (CompetencyStatuses.Suspended or CompetencyStatuses.Revoked))
            return Result<CompetencyDetailView>.Fail(Errors.Validation("Status must be Suspended or Revoked."));
        var note = WorkforceSupport.BlankToNull(reason);
        if (note is null || note.Length is < 3 or > 500)
            return Result<CompetencyDetailView>.Fail(Errors.Validation("A reason is required (3-500 characters)."));
        var row = await store.GetMemberSkillAsync(ctx.OrgId, membershipId, skillId, ct);
        if (row is null) return Result<CompetencyDetailView>.Fail(Errors.NotFound("competency", skillId.ToString()));
        var effective = WorkforceSupport.EffectiveCompetencyStatus(row, clock.UtcNow);
        if (!CompetencyStatuses.IsVerifiedState(effective))
            return Result<CompetencyDetailView>.Fail(Errors.Conflict("Only a currently verified or conditional competency can be suspended or revoked."));
        var sod = await CheckSoDAsync(ctx, membershipId, note, "suspend/revoke", ct);
        if (sod is not null) return Result<CompetencyDetailView>.Fail(sod);
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = target;
        row.UpdatedAtUtc = now;
        await store.UpdateMemberSkillAsync(row, ct);
        await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, SkillId = skillId,
            PreviousStatus = previous, NewStatus = target, PreviousLevelOrdinal = row.VerifiedLevelOrdinal,
            NewLevelOrdinal = row.VerifiedLevelOrdinal, ActorMembershipId = ctx.MembershipId,
            Reason = note, OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.status",
            "competency", membershipId, "success", $"skill={skillId};{previous}->{target};{note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            membershipId, NotificationEvents.WorkforceCompetencySuspended, "competency", membershipId,
            ctx.MembershipId, $"{skillId:N}:{target}:{now.UtcTicks}", ct);
        await TryRevalidateAsync(ctx, membershipId, "competency-status-changed",
            $"Competency for skill {skillId} changed {previous} -> {target}: {note}", ct);
        return await GetCompetencyAsync(ctx, membershipId, skillId, ct);
    }

    // ---------------------------------------------------------------------
    // Assessments
    // ---------------------------------------------------------------------
    private static CompetencyAssessmentView ToAssessmentView(
        CompetencyAssessment a, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<Guid, Skill> skills, IReadOnlyDictionary<Guid, string> memberNames) => new(
        a.AssessmentId, a.MembershipId, names.GetValueOrDefault(a.MembershipId) ?? memberNames.GetValueOrDefault(a.MembershipId, "?"),
        a.SkillId, skills.GetValueOrDefault(a.SkillId)?.Name ?? "?", a.Method, a.Result,
        a.AssessorMembershipId, names.GetValueOrDefault(a.AssessorMembershipId),
        a.ScheduledForUtc.HasValue ? WorkforceSupport.Iso(a.ScheduledForUtc) : null,
        a.CompletedAtUtc.HasValue ? WorkforceSupport.Iso(a.CompletedAtUtc) : null,
        a.PreviousStatus, a.PreviousLevelOrdinal, a.ClaimedLevelOrdinal, a.AssessedLevelOrdinal,
        a.CriteriaNotes, a.EvidenceNote, a.EvidenceDocumentId, a.ReviewerComments,
        a.NextAssessmentDueAtUtc.HasValue ? WorkforceSupport.Iso(a.NextAssessmentDueAtUtc) : null,
        WorkforceSupport.Iso(a.CreatedAtUtc), WorkforceSupport.Iso(a.UpdatedAtUtc),
        RowVersionCodec.ToToken(a.RowVersion) ?? string.Empty);

    private async Task<Result<Dictionary<Guid, string>>> NamesAsync(Guid orgId, CancellationToken ct) =>
        Result<Dictionary<Guid, string>>.Ok((await store.ListMemberIdentitiesAsync(orgId, ct))
            .ToDictionary(m => m.MembershipId, m => m.DisplayName));

    public async Task<Result<IReadOnlyList<CompetencyAssessmentView>>> ListAssessmentsAsync(
        MembershipContext ctx, Guid? membershipId = null, Guid? assessorMembershipId = null,
        bool? pendingOnly = null, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read") && membershipId != ctx.MembershipId && assessorMembershipId != ctx.MembershipId)
            return Result<IReadOnlyList<CompetencyAssessmentView>>.Fail(Errors.Forbidden());
        if (ctx.BranchId.HasValue && membershipId.HasValue)
        {
            var m = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId.Value, ct);
            if (m is null || m.BranchId != ctx.BranchId) return Result<IReadOnlyList<CompetencyAssessmentView>>.Fail(Errors.Forbidden());
        }
        var rows = await store.ListCompetencyAssessmentsAsync(ctx.OrgId, membershipId, assessorMembershipId, pendingOnly, 200, ct);
        var names = (await NamesAsync(ctx.OrgId, ct)).Value!;
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        return Result<IReadOnlyList<CompetencyAssessmentView>>.Ok(rows.Select(a => ToAssessmentView(a, names, skills, names)).ToList());
    }

    public async Task<Result<CompetencyAssessmentView>> GetAssessmentAsync(
        MembershipContext ctx, Guid assessmentId, CancellationToken ct = default)
    {
        var row = await store.GetCompetencyAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("competency-assessment", assessmentId.ToString()));
        if (!ctx.Has("workforce.read") && ctx.MembershipId != row.MembershipId && ctx.MembershipId != row.AssessorMembershipId)
            return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden());
        var names = (await NamesAsync(ctx.OrgId, ct)).Value!;
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        return Result<CompetencyAssessmentView>.Ok(ToAssessmentView(row, names, skills, names));
    }

    public async Task<Result<CompetencyAssessmentView>> ScheduleAssessmentAsync(
        MembershipContext ctx, CompetencyAssessmentCreateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.assess")) return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyAssessmentView>.Fail(writable.Error);
        var member = await memberships.GetAsync(input.MembershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("technician", input.MembershipId.ToString()));
        var assessor = await memberships.GetAsync(input.AssessorMembershipId, ct);
        if (assessor is null || assessor.OrgId != ctx.OrgId || assessor.Status != MembershipStatus.Active)
            return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("assessor", input.AssessorMembershipId.ToString()));
        if (input.AssessorMembershipId == input.MembershipId)
        {
            var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
            if (settings?.SeparationOfDutiesEnabled != false && settings?.AllowSelfApprovalException != true)
                return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden("Self-assessment is not allowed by policy."));
            if (settings?.AllowSelfApprovalException == true && string.IsNullOrWhiteSpace(input.CriteriaNotes))
                return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Using the self-assessment exception requires documented criteria/reason."));
        }
        var method = WorkforceSupport.BlankToNull(input.Method);
        if (method is null || method.Length is < 2 or > 64)
            return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Assessment method is required (2-64 characters)."));
        var skill = await store.GetSkillAsync(ctx.OrgId, input.SkillId, ct);
        if (skill is null) return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("skill", input.SkillId.ToString()));
        if (input.ClaimedLevelOrdinal is { } cl)
        {
            var lc = await ValidateLevelExistsAsync(ctx.OrgId, cl, ct);
            if (lc.IsFailure) return Result<CompetencyAssessmentView>.Fail(lc.Error);
        }
        var criteria = WorkforceSupport.BlankToNull(input.CriteriaNotes);
        if (criteria is { Length: > 2000 }) return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Criteria notes are limited to 2000 characters."));
        var evidenceNote = WorkforceSupport.BlankToNull(input.EvidenceNote);
        if (evidenceNote is { Length: > 2000 }) return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Evidence note is limited to 2000 characters."));
        var docCheck = await ValidateDocumentAsync(ctx.OrgId, input.MembershipId, input.EvidenceDocumentId, ct);
        if (docCheck.IsFailure) return Result<CompetencyAssessmentView>.Fail(docCheck.Error);
        if (input.ScheduledForUtc is { } sched && sched < clock.UtcNow.AddMinutes(-1))
            return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Scheduled assessment cannot be in the past."));

        var load = await LoadOrCreateCompetencyAsync(ctx, input.MembershipId, input.SkillId, true, ct);
        if (load.IsFailure) return Result<CompetencyAssessmentView>.Fail(load.Error);
        var comp = load.Value;
        var now = clock.UtcNow;
        var previousStatus = comp.Status;
        var previousLevel = comp.VerifiedLevelOrdinal;
        // Keep an existing verified qualification active while a reassessment is pending;
        // an unverified/declared/expired row enters PendingAssessment.
        if (!CompetencyStatuses.IsVerifiedState(WorkforceSupport.EffectiveCompetencyStatus(comp, now)))
        {
            comp.Status = CompetencyStatuses.PendingAssessment;
            if (input.ClaimedLevelOrdinal.HasValue) comp.ClaimedLevelOrdinal = input.ClaimedLevelOrdinal;
            if (evidenceNote is not null) comp.EvidenceNote = evidenceNote;
            if (input.EvidenceDocumentId.HasValue) comp.EvidenceDocumentId = input.EvidenceDocumentId;
            comp.UpdatedAtUtc = now;
            await store.UpdateMemberSkillAsync(comp, ct);
        }
        var assessment = new CompetencyAssessment
        {
            AssessmentId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = input.MembershipId,
            SkillId = input.SkillId, Method = method, Result = CompetencyAssessmentResults.Pending,
            AssessorMembershipId = input.AssessorMembershipId, ScheduledForUtc = input.ScheduledForUtc,
            PreviousStatus = previousStatus, PreviousLevelOrdinal = previousLevel,
            ClaimedLevelOrdinal = input.ClaimedLevelOrdinal ?? comp.ClaimedLevelOrdinal,
            CriteriaNotes = criteria, EvidenceNote = evidenceNote, EvidenceDocumentId = input.EvidenceDocumentId,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddCompetencyAssessmentAsync(assessment, ct);
        if (comp.Status != previousStatus)
            await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = input.MembershipId, SkillId = input.SkillId,
                PreviousStatus = previousStatus, NewStatus = comp.Status, PreviousLevelOrdinal = previousLevel,
                ActorMembershipId = ctx.MembershipId, Reason = "Assessment scheduled", AssessmentId = assessment.AssessmentId,
                OccurredAtUtc = now
            }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.assessment.scheduled",
            "competency-assessment", assessment.AssessmentId, "success", $"member={input.MembershipId};skill={input.SkillId};method={method}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            input.AssessorMembershipId, NotificationEvents.WorkforceAssessmentScheduled, "competency-assessment",
            assessment.AssessmentId, ctx.MembershipId, $"{assessment.AssessmentId:N}:assessor", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            input.MembershipId, NotificationEvents.WorkforceAssessmentScheduled, "competency-assessment",
            assessment.AssessmentId, ctx.MembershipId, $"{assessment.AssessmentId:N}:candidate", ct);
        var names = (await NamesAsync(ctx.OrgId, ct)).Value!;
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        return Result<CompetencyAssessmentView>.Ok(ToAssessmentView(assessment, names, skills, names));
    }

    public async Task<Result<CompetencyAssessmentView>> UpdateAssessmentAsync(
        MembershipContext ctx, Guid assessmentId, CompetencyAssessmentUpdateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.assess")) return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyAssessmentView>.Fail(writable.Error);
        var row = await store.GetCompetencyAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("competency-assessment", assessmentId.ToString()));
        if (row.Result != CompetencyAssessmentResults.Pending)
            return Result<CompetencyAssessmentView>.Fail(Errors.Conflict("Completed assessments are immutable; schedule a new assessment."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CompetencyAssessmentView>.Fail(Errors.Conflict("Assessment changed concurrently; reload and retry."));
        if (input.AssessorMembershipId is { } aid)
        {
            if (aid == row.MembershipId)
            {
                var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
                if (settings?.SeparationOfDutiesEnabled != false && settings?.AllowSelfApprovalException != true)
                    return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden("Self-assessment is not allowed by policy."));
            }
            var assessor = await memberships.GetAsync(aid, ct);
            if (assessor is null || assessor.OrgId != ctx.OrgId || assessor.Status != MembershipStatus.Active)
                return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("assessor", aid.ToString()));
            row.AssessorMembershipId = aid;
        }
        if (input.Method is not null)
        {
            var method = WorkforceSupport.BlankToNull(input.Method);
            if (method is null || method.Length is < 2 or > 64)
                return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Assessment method is required (2-64 characters)."));
            row.Method = method;
        }
        if (input.ScheduledForUtc.HasValue)
        {
            if (input.ScheduledForUtc < clock.UtcNow.AddMinutes(-1))
                return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Scheduled assessment cannot be in the past."));
            row.ScheduledForUtc = input.ScheduledForUtc;
        }
        if (input.CriteriaNotes is not null)
        {
            var c = WorkforceSupport.BlankToNull(input.CriteriaNotes);
            if (c is { Length: > 2000 }) return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Criteria notes are limited to 2000 characters."));
            row.CriteriaNotes = c;
        }
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCompetencyAssessmentAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.assessment.updated",
            "competency-assessment", assessmentId, "success", $"assessor={row.AssessorMembershipId};method={row.Method}", ct);
        var names = (await NamesAsync(ctx.OrgId, ct)).Value!;
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        return Result<CompetencyAssessmentView>.Ok(ToAssessmentView(row, names, skills, names));
    }

    public async Task<Result<CompetencyAssessmentView>> CompleteAssessmentAsync(
        MembershipContext ctx, Guid assessmentId, CompetencyAssessmentCompleteInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.assess")) return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CompetencyAssessmentView>.Fail(writable.Error);
        var row = await store.GetCompetencyAssessmentAsync(ctx.OrgId, assessmentId, ct);
        if (row is null) return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("competency-assessment", assessmentId.ToString()));
        if (row.Result != CompetencyAssessmentResults.Pending)
            return Result<CompetencyAssessmentView>.Fail(Errors.Conflict("Assessment is already completed."));
        if (row.AssessorMembershipId != ctx.MembershipId)
            return Result<CompetencyAssessmentView>.Fail(Errors.Forbidden("Only the assigned assessor can complete this assessment."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CompetencyAssessmentView>.Fail(Errors.Conflict("Assessment changed concurrently; reload and retry."));
        var result = (input.Result ?? string.Empty).Trim();
        if (result is not (CompetencyAssessmentResults.Pass or CompetencyAssessmentResults.Fail or CompetencyAssessmentResults.Incomplete))
            return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Result must be Pass, Fail or Incomplete."));
        var note = WorkforceSupport.BlankToNull(input.Note);
        if (note is null || note.Length is < 3 or > 1000)
            return Result<CompetencyAssessmentView>.Fail(Errors.Validation("An assessment completion note is required (3-1000 characters)."));
        var sod = await CheckSoDAsync(ctx, row.MembershipId, note, "complete an assessment for", ct);
        if (sod is not null) return Result<CompetencyAssessmentView>.Fail(sod);
        var comp = await store.GetMemberSkillAsync(ctx.OrgId, row.MembershipId, row.SkillId, ct);
        if (comp is null)
            return Result<CompetencyAssessmentView>.Fail(Errors.NotFound("competency", row.SkillId.ToString()));
        var now = clock.UtcNow;
        var previousStatus = comp.Status;
        var previousLevel = comp.VerifiedLevelOrdinal;
        if (result == CompetencyAssessmentResults.Pass)
        {
            if (input.AssessedLevelOrdinal is not { } level)
                return Result<CompetencyAssessmentView>.Fail(Errors.Validation("A Pass requires the assessed proficiency level."));
            var validation = await ValidateVerificationAsync(ctx, row.SkillId, level, input.EffectiveFromUtc,
                input.ExpiresAtUtc, input.NextAssessmentDueAtUtc, input.Restrictions, note, ct);
            if (validation.IsFailure) return Result<CompetencyAssessmentView>.Fail(validation.Error);
            var (effective, expiry) = validation.Value;
            comp.ClaimedLevelOrdinal ??= row.ClaimedLevelOrdinal;
            var meta = await LoadMetaAsync(ctx.OrgId, row.MembershipId, ct);
            if (meta.IsFailure) return Result<CompetencyAssessmentView>.Fail(meta.Error);
            await ApplyVerificationAsync(ctx, comp, level, effective, expiry, input.NextAssessmentDueAtUtc,
                input.Restrictions, note, $"assessment {row.AssessmentId:N}", row.AssessmentId,
                meta.Value.Names, meta.Value.Levels,
                !string.IsNullOrWhiteSpace(input.Restrictions), ct);
            _ = previousStatus; _ = previousLevel;
        }
        else
        {
            var newStatus = result == CompetencyAssessmentResults.Fail
                ? CompetencyStatuses.Rejected : CompetencyStatuses.UnderReview;
            comp.Status = newStatus;
            comp.VerifiedLevelOrdinal = null;
            comp.UpdatedAtUtc = now;
            await store.UpdateMemberSkillAsync(comp, ct);
            await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = row.MembershipId,
                SkillId = row.SkillId, PreviousStatus = previousStatus, NewStatus = newStatus,
                PreviousLevelOrdinal = previousLevel, NewLevelOrdinal = null,
                ActorMembershipId = ctx.MembershipId, Reason = $"{result}: {note}", AssessmentId = row.AssessmentId,
                OccurredAtUtc = now
            }, ct);
        }
        row.Result = result;
        row.CompletedAtUtc = now;
        row.AssessedLevelOrdinal = input.AssessedLevelOrdinal;
        row.ReviewerComments = note.Length > 1000 ? note[..1000] : note;
        if (input.EvidenceNote is not null)
        {
            var en = WorkforceSupport.BlankToNull(input.EvidenceNote);
            if (en is { Length: > 2000 }) return Result<CompetencyAssessmentView>.Fail(Errors.Validation("Evidence note is limited to 2000 characters."));
            row.EvidenceNote = en;
        }
        if (input.EvidenceDocumentId is not null)
        {
            var dc = await ValidateDocumentAsync(ctx.OrgId, row.MembershipId, input.EvidenceDocumentId, ct);
            if (dc.IsFailure) return Result<CompetencyAssessmentView>.Fail(dc.Error);
            row.EvidenceDocumentId = input.EvidenceDocumentId;
        }
        if (input.NextAssessmentDueAtUtc.HasValue) row.NextAssessmentDueAtUtc = input.NextAssessmentDueAtUtc;
        row.UpdatedAtUtc = now;
        await store.UpdateCompetencyAssessmentAsync(row, ct);
        if (result != CompetencyAssessmentResults.Pass)
            await store.AddSkillEvidenceAsync(new SkillEvidence
            {
                EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = row.MembershipId, SkillId = row.SkillId,
                Kind = SkillEvidenceKind.EvidenceSubmitted, Detail = $"Assessment {result}: {note}",
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            }, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CompetencyAssessmentView>.Fail(Errors.Conflict("Assessment changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.assessment.completed",
            "competency-assessment", row.AssessmentId, "success",
            $"member={row.MembershipId};skill={row.SkillId};result={result};note={note}", ct);
        if (result == CompetencyAssessmentResults.Pass)
            await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.competency.verified",
                "competency", row.MembershipId, "success",
                $"skill={row.SkillId};level={input.AssessedLevelOrdinal};assessment={row.AssessmentId};note={note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, NotificationEvents.WorkforceAssessmentCompleted, "competency-assessment",
            row.AssessmentId, ctx.MembershipId, $"{row.AssessmentId:N}:{result}", ct);
        if (result == CompetencyAssessmentResults.Pass)
            await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
                row.MembershipId, NotificationEvents.WorkforceCompetencyVerified, "competency", row.MembershipId,
                ctx.MembershipId, $"{row.SkillId:N}:assessment:{row.AssessmentId:N}", ct);
        await TryRevalidateAsync(ctx, row.MembershipId, "assessment-completed",
            $"Assessment {result} for skill {row.SkillId}.", ct);
        var names = (await NamesAsync(ctx.OrgId, ct)).Value!;
        var skills = (await store.ListSkillsAsync(ctx.OrgId, ct)).ToDictionary(s => s.SkillId);
        return Result<CompetencyAssessmentView>.Ok(ToAssessmentView(row, names, skills, names));
    }
}
