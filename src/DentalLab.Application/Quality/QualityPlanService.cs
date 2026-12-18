// Module 07: quality plans with immutable versioned definitions, applicability
// rules and controlled Draft -> InReview -> Approved -> Published lifecycle.
// Published versions are never edited in place; changes create a new version.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanService(
    IAdvancedQualityStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    // ---- Reads ----
    public async Task<Result<IReadOnlyList<QualityPlanView>>> ListPlansAsync(
        MembershipContext ctx, string? query = null, string? status = null, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityPlanView>>.Fail(Errors.Forbidden());
        var rows = await store.ListPlansAsync(ctx.OrgId, query, status, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.OwnerMembershipId).ToList(), ct);
        var output = new List<QualityPlanView>();
        foreach (var row in rows)
        {
            var versions = await store.ListPlanVersionsAsync(ctx.OrgId, row.PlanId, ct);
            var current = versions.FirstOrDefault(v => v.PlanVersionId == row.CurrentVersionId);
            output.Add(await ToPlanViewAsync(ctx.OrgId, row, versions.Count, current, names, ct));
        }
        return Result<IReadOnlyList<QualityPlanView>>.Ok(output);
    }

    public async Task<Result<QualityPlanView>> GetPlanAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityPlanView>.Fail(Errors.Forbidden());
        var row = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<QualityPlanView>.Fail(Errors.NotFound("quality-plan", planId.ToString()));
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        var current = versions.FirstOrDefault(v => v.PlanVersionId == row.CurrentVersionId);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [row.OwnerMembershipId], ct);
        return Result<QualityPlanView>.Ok(await ToPlanViewAsync(ctx.OrgId, row, versions.Count, current, names, ct));
    }

    public async Task<Result<IReadOnlyList<QualityPlanVersionView>>> ListVersionsAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityPlanVersionView>>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<IReadOnlyList<QualityPlanVersionView>>.Fail(Errors.NotFound("quality-plan", planId.ToString()));
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        var output = new List<QualityPlanVersionView>();
        foreach (var v in versions) output.Add(await ToVersionViewAsync(ctx.OrgId, v, ct));
        return Result<IReadOnlyList<QualityPlanVersionView>>.Ok(output);
    }

    // ---- Create / update / versioning ----
    public async Task<Result<QualityPlanView>> CreateAsync(
        MembershipContext ctx, CreateQualityPlanRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityPlanView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 2 or > 64 || !code.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.'))
            return Result<QualityPlanView>.Fail(Errors.Validation("Plan code is required (2-64 letters, digits, _ - .)."));
        if (name.Length is < 2 or > 200) return Result<QualityPlanView>.Fail(Errors.Validation("Plan name is required (2-200 characters)."));
        if (QualityPlanSupport.BlankToNull(input.Description) is { Length: > 2000 })
            return Result<QualityPlanView>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (await store.GetPlanByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<QualityPlanView>.Fail(Errors.Conflict($"A quality plan with code '{code}' already exists."));
        var resolved = await ResolveDefinitionAsync(ctx.OrgId, input.Definition, ct);
        if (resolved.IsFailure) return Result<QualityPlanView>.Fail(resolved.Error);
        var ownerId = input.OwnerMembershipId ?? ctx.MembershipId;
        if (await memberships.GetAsync(ownerId, ct) is not { } owner || owner.OrgId != ctx.OrgId || owner.Status != MembershipStatus.Active)
            return Result<QualityPlanView>.Fail(Errors.Validation("Plan owner must be an active member of this organization."));
        var now = clock.UtcNow;
        var plan = new QualityPlan
        {
            PlanId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = QualityPlanSupport.BlankToNull(input.Description), OwnerMembershipId = ownerId,
            Status = QualityPlanStatus.Draft, CurrentVersionNumber = 1,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new QualityPlanVersion
        {
            PlanVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, PlanId = plan.PlanId, VersionNumber = 1,
            Status = QualityPlanStatus.Draft, ChangeReason = QualityPlanSupport.BlankToNull(input.Definition.ChangeReason) ?? "Initial version",
            Priority = resolved.Value.Definition.Priority,
            DefinitionJson = QualityPlanSupport.SerializeDefinition(resolved.Value.Definition),
            EffectiveFromUtc = input.Definition.EffectiveFromUtc, EffectiveToUtc = input.Definition.EffectiveToUtc,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        plan.CurrentVersionId = version.PlanVersionId;
        await store.AddPlanAsync(plan, ct);
        await store.AddPlanVersionAsync(version, ct);
        await AddRulesAsync(ctx.OrgId, version.PlanVersionId, resolved.Value.Rules, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.created",
            "quality-plan", plan.PlanId, $"code={code};version=1", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ownerId], ct);
        return Result<QualityPlanView>.Ok(await ToPlanViewAsync(ctx.OrgId, plan, 1, version, names, ct));
    }

    public async Task<Result<QualityPlanView>> UpdateDraftAsync(
        MembershipContext ctx, Guid planId, UpdateQualityPlanDraftRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityPlanView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanView>.Fail(writable.Error);
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<QualityPlanView>.Fail(Errors.NotFound("quality-plan", planId.ToString()));
        if (plan.Status is QualityPlanStatus.Archived or QualityPlanStatus.Withdrawn or QualityPlanStatus.Superseded)
            return Result<QualityPlanView>.Fail(Errors.Conflict($"Plan is {plan.Status} and cannot be edited."));
        var version = plan.CurrentVersionId.HasValue ? await store.GetPlanVersionAsync(ctx.OrgId, plan.CurrentVersionId.Value, ct) : null;
        if (version is null) return Result<QualityPlanView>.Fail(Errors.Conflict("Plan has no current version."));
        if (version.Status != QualityPlanStatus.Draft)
            return Result<QualityPlanView>.Fail(Errors.Conflict(
                $"Published or in-review plan versions are immutable (current: {version.Status}); create a new version."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, plan.RowVersion))
            return Result<QualityPlanView>.Fail(Errors.Conflict("Quality plan changed concurrently; refresh and retry."));
        var resolved = await ResolveDefinitionAsync(ctx.OrgId, input.Definition, ct);
        if (resolved.IsFailure) return Result<QualityPlanView>.Fail(resolved.Error);
        version.Priority = resolved.Value.Definition.Priority;
        version.DefinitionJson = QualityPlanSupport.SerializeDefinition(resolved.Value.Definition);
        version.EffectiveFromUtc = input.Definition.EffectiveFromUtc;
        version.EffectiveToUtc = input.Definition.EffectiveToUtc;
        if (QualityPlanSupport.BlankToNull(input.Definition.ChangeReason) is { } reason) version.ChangeReason = reason;
        version.UpdatedAtUtc = clock.UtcNow;
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.RemovePlanRulesAsync(ctx.OrgId, version.PlanVersionId, ct);
        await AddRulesAsync(ctx.OrgId, version.PlanVersionId, resolved.Value.Rules, ct);
        await store.UpdatePlanVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.updated",
            "quality-plan", plan.PlanId, $"version={version.VersionNumber}", ct);
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [plan.OwnerMembershipId], ct);
        return Result<QualityPlanView>.Ok(await ToPlanViewAsync(ctx.OrgId, plan, versions.Count, version, names, ct));
    }

    public async Task<Result<QualityPlanView>> CreateVersionAsync(
        MembershipContext ctx, Guid planId, CreateQualityPlanVersionRequest? input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityPlanView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanView>.Fail(writable.Error);
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<QualityPlanView>.Fail(Errors.NotFound("quality-plan", planId.ToString()));
        if (plan.Status is QualityPlanStatus.Archived or QualityPlanStatus.Withdrawn or QualityPlanStatus.Superseded)
            return Result<QualityPlanView>.Fail(Errors.Conflict($"Plan is {plan.Status} and cannot receive new versions."));
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        var current = versions.FirstOrDefault(v => v.PlanVersionId == plan.CurrentVersionId);
        if (current is null) return Result<QualityPlanView>.Fail(Errors.Conflict("Plan has no current version."));
        if (current.Status == QualityPlanStatus.Draft)
            return Result<QualityPlanView>.Fail(Errors.Conflict("The current version is already a draft; edit it instead."));
        QualityPlanDefinitionInput definition;
        if (input?.Definition is { } supplied) definition = supplied;
        else
        {
            var stored = QualityPlanSupport.ParseDefinition(current.DefinitionJson);
            var rules = await store.ListPlanRulesAsync(ctx.OrgId, current.PlanVersionId, ct);
            var bindings = stored.Stages.Select(s => new QualityPlanStageBindingInput(
                s.StageCode, s.TemplateVersionId, s.Mandatory, s.RequiresReview, s.GateBehavior)).ToList();
            definition = new QualityPlanDefinitionInput(stored.Priority, stored.IsMandatory,
                stored.AllowConditionalAcceptance, current.EffectiveFromUtc, current.EffectiveToUtc,
                "New version from v" + current.VersionNumber,
                bindings,
                rules.Select(r => new QualityPlanRuleInput(r.RuleKind, r.MatchValue, r.MatchId)).ToList());
        }
        var resolved = await ResolveDefinitionAsync(ctx.OrgId, definition, ct);
        if (resolved.IsFailure) return Result<QualityPlanView>.Fail(resolved.Error);
        var next = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNumber) + 1;
        var now = clock.UtcNow;
        var version = new QualityPlanVersion
        {
            PlanVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, PlanId = planId, VersionNumber = next,
            Status = QualityPlanStatus.Draft, ChangeReason = QualityPlanSupport.BlankToNull(definition.ChangeReason) ?? $"Version {next}",
            Priority = resolved.Value.Definition.Priority,
            DefinitionJson = QualityPlanSupport.SerializeDefinition(resolved.Value.Definition),
            EffectiveFromUtc = definition.EffectiveFromUtc, EffectiveToUtc = definition.EffectiveToUtc,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        plan.CurrentVersionId = version.PlanVersionId;
        plan.CurrentVersionNumber = next;
        plan.Status = QualityPlanStatus.Draft;
        plan.UpdatedAtUtc = now;
        await store.AddPlanVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await AddRulesAsync(ctx.OrgId, version.PlanVersionId, resolved.Value.Rules, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.version-created",
            "quality-plan", planId, $"version={next}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [plan.OwnerMembershipId], ct);
        return Result<QualityPlanView>.Ok(await ToPlanViewAsync(ctx.OrgId, plan, next, version, names, ct));
    }

    public async Task<Result<QualityPlanVersionView>> SubmitAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityPlanVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanVersionView>.Fail(writable.Error);
        var (plan, version, error) = await LoadCurrentAsync(ctx.OrgId, planId, ct);
        if (error is not null) return Result<QualityPlanVersionView>.Fail(error);
        if (version!.Status != QualityPlanStatus.Draft)
            return Result<QualityPlanVersionView>.Fail(Errors.Conflict($"Only a draft plan version can be submitted (current: {version.Status})."));
        // Re-validate definition + referenced template versions before review.
        var validated = await ValidateStoredDefinitionAsync(ctx.OrgId, version, ct);
        if (validated.IsFailure) return Result<QualityPlanVersionView>.Fail(validated.Error);
        version.Status = QualityPlanStatus.InReview;
        version.SubmittedAtUtc = clock.UtcNow;
        version.SubmittedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = clock.UtcNow;
        plan!.Status = QualityPlanStatus.InReview;
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePlanVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.submitted",
            "quality-plan", planId, $"version={version.VersionNumber}", ct);
        return Result<QualityPlanVersionView>.Ok(await ToVersionViewAsync(ctx.OrgId, version, ct));
    }

    public async Task<Result<QualityPlanVersionView>> ApproveAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.approve")) return Result<QualityPlanVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanVersionView>.Fail(writable.Error);
        var (plan, version, error) = await LoadCurrentAsync(ctx.OrgId, planId, ct);
        if (error is not null) return Result<QualityPlanVersionView>.Fail(error);
        if (version!.Status != QualityPlanStatus.InReview)
            return Result<QualityPlanVersionView>.Fail(Errors.Conflict($"Only an in-review plan version can be approved (current: {version.Status})."));
        if (ctx.MembershipId == version.CreatedByMembershipId && !ctx.IsOwner)
            return Result<QualityPlanVersionView>.Fail(Errors.Forbidden("Independent plan approval requires an approver other than the creator."));
        version.Status = QualityPlanStatus.Approved;
        version.ApprovedAtUtc = clock.UtcNow;
        version.ApprovedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = clock.UtcNow;
        plan!.Status = QualityPlanStatus.Approved;
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePlanVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.approved",
            "quality-plan", planId, $"version={version.VersionNumber}", ct);
        return Result<QualityPlanVersionView>.Ok(await ToVersionViewAsync(ctx.OrgId, version, ct));
    }

    public async Task<Result<QualityPlanVersionView>> PublishAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.approve")) return Result<QualityPlanVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanVersionView>.Fail(writable.Error);
        var (plan, version, error) = await LoadCurrentAsync(ctx.OrgId, planId, ct);
        if (error is not null) return Result<QualityPlanVersionView>.Fail(error);
        if (version!.Status != QualityPlanStatus.Approved)
            return Result<QualityPlanVersionView>.Fail(Errors.Conflict($"Only an approved plan version can be published (current: {version.Status})."));
        var validated = await ValidateStoredDefinitionAsync(ctx.OrgId, version, ct);
        if (validated.IsFailure) return Result<QualityPlanVersionView>.Fail(validated.Error);
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        var now = clock.UtcNow;
        foreach (var old in versions.Where(v => v.PlanVersionId != version.PlanVersionId && v.Status == QualityPlanStatus.Published))
        {
            old.Status = QualityPlanStatus.Superseded;
            old.SupersededAtUtc = now;
            old.SupersededByVersionId = version.PlanVersionId;
            old.SupersededByMembershipId = ctx.MembershipId;
            old.UpdatedAtUtc = now;
            await store.UpdatePlanVersionAsync(old, ct);
        }
        version.Status = QualityPlanStatus.Published;
        version.PublishedAtUtc = now;
        version.PublishedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = now;
        plan!.Status = QualityPlanStatus.Published;
        plan.CurrentVersionId = version.PlanVersionId;
        plan.CurrentVersionNumber = version.VersionNumber;
        plan.UpdatedAtUtc = now;
        await store.UpdatePlanVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.published",
            "quality-plan", planId, $"version={version.VersionNumber}", ct);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
            NotificationEvents.QualityPlanPublished, "quality-plan", planId, null, ctx.MembershipId,
            $"v{version.VersionNumber}", ct, uow);
        return Result<QualityPlanVersionView>.Ok(await ToVersionViewAsync(ctx.OrgId, version, ct));
    }

    public async Task<Result<QualityPlanView>> ArchiveAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityPlanView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanView>.Fail(writable.Error);
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<QualityPlanView>.Fail(Errors.NotFound("quality-plan", planId.ToString()));
        if (plan.Status == QualityPlanStatus.Archived)
            return Result<QualityPlanView>.Ok((await GetPlanAsync(ctx, planId, ct)).Value!);
        var versions = await store.ListPlanVersionsAsync(ctx.OrgId, planId, ct);
        foreach (var v in versions.Where(v => v.Status == QualityPlanStatus.Published))
        {
            v.Status = QualityPlanStatus.Archived;
            v.UpdatedAtUtc = clock.UtcNow;
            await store.UpdatePlanVersionAsync(v, ct);
        }
        plan.Status = QualityPlanStatus.Archived;
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePlanAsync(plan, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan.archived",
            "quality-plan", planId, null, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [plan.OwnerMembershipId], ct);
        var current = versions.FirstOrDefault(v => v.PlanVersionId == plan.CurrentVersionId);
        return Result<QualityPlanView>.Ok(await ToPlanViewAsync(ctx.OrgId, plan, versions.Count, current, names, ct));
    }

    // ---- Applicability ----
    public async Task<Result<QualityApplicabilityResultView>> EvaluateApplicabilityAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityApplicabilityResultView>.Fail(Errors.Forbidden());
        var facts = await store.LoadCaseContextAsync(ctx.OrgId, caseId, ct);
        if (facts is null) return Result<QualityApplicabilityResultView>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && facts.BranchId.HasValue && ctx.BranchId != facts.BranchId)
            return Result<QualityApplicabilityResultView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var context = new QualityCaseContextView(facts.CaseId, facts.CaseNumber, facts.CaseStatus, facts.BranchId,
            facts.ProductCategories, facts.RestorationTypes, facts.Materials, facts.ImplantSystems,
            facts.ProcessKeys, facts.WorkcellIds, facts.EquipmentCategories, now);
        var candidates = await BuildCandidatesAsync(ctx.OrgId, now, ct);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        var requirePlan = (settings?.RequirePublishedPlanForAcceptedCases ?? false)
            && facts.CaseStatus is "Accepted" or "Completed";
        var evaluation = QualityPlanApplicabilityEngine.Evaluate(context, candidates, requirePlan, now);
        return Result<QualityApplicabilityResultView>.Ok(new QualityApplicabilityResultView(
            caseId, evaluation.Decision, evaluation.Summary, context, evaluation.Plans,
            evaluation.Conflicts, now));
    }

    public async Task<List<QualityPlanCandidate>> BuildCandidatesAsync(Guid orgId, DateTimeOffset now, CancellationToken ct)
    {
        var versions = await store.ListPublishedPlanVersionsAsync(orgId, ct);
        var candidates = new List<QualityPlanCandidate>();
        foreach (var version in versions)
        {
            var plan = await store.GetPlanAsync(orgId, version.PlanId, ct);
            if (plan is null) continue;
            var definition = QualityPlanSupport.ParseDefinition(version.DefinitionJson);
            var rules = (await store.ListPlanRulesAsync(orgId, version.PlanVersionId, ct))
                .Select(r => new QualityPlanRuleView(r.RuleId, r.RuleKind, r.MatchValue, r.MatchId)).ToList();
            candidates.Add(new QualityPlanCandidate(plan.PlanId, plan.Code, plan.Name, version.PlanVersionId,
                version.VersionNumber, definition.Priority, definition.IsMandatory,
                definition.AllowConditionalAcceptance, definition.Stages, rules, rules,
                version.EffectiveFromUtc, version.EffectiveToUtc));
        }
        return candidates;
    }

    // ---- Resolution / validation helpers ----
    private async Task<Result<(StoredPlanDefinition Definition, List<QualityPlanRuleInput> Rules)>> ResolveDefinitionAsync(
        Guid orgId, QualityPlanDefinitionInput? input, CancellationToken ct)
    {
        if (input is null) return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Plan definition is required."));
        if (input.Priority is < -1000 or > 1000) return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Priority must be -1000..1000."));
        if (input.EffectiveFromUtc.HasValue && input.EffectiveToUtc.HasValue && input.EffectiveFromUtc > input.EffectiveToUtc)
            return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("EffectiveFrom cannot be after EffectiveTo."));
        if (QualityPlanSupport.BlankToNull(input.ChangeReason) is { Length: > 1000 })
            return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Change reason is limited to 1000 characters."));
        if (input.Stages is null || input.Stages.Count is < 1 or > 50)
            return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Provide 1-50 stage bindings."));
        if (input.Rules is null) input = input with { Rules = [] };
        if (input.Rules.Count > 50) return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Provide at most 50 applicability rules."));

        var stages = await store.ListStagesAsync(orgId, true, ct);
        var stageByCode = stages.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
        var bindings = new List<QualityPlanStageBindingView>();
        var seenStages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var binding in input.Stages)
        {
            var stageCode = (binding.StageCode ?? string.Empty).Trim();
            if (!seenStages.Add(stageCode))
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Duplicate stage binding '{stageCode}'."));
            if (!stageByCode.TryGetValue(stageCode, out var stage))
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Stage '{stageCode}' does not exist."));
            if (!stage.IsActive)
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Stage '{stageCode}' is inactive."));
            var templateVersion = await store.GetTemplateVersionAsync(orgId, binding.TemplateVersionId, ct);
            if (templateVersion is null)
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Template version for stage '{stageCode}' does not exist."));
            if (templateVersion.Status != QualityInspectionTemplateStatus.Published)
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation(
                    $"Stage '{stageCode}' must bind a Published inspection template version (current: {templateVersion.Status})."));
            var template = await store.GetTemplateAsync(orgId, templateVersion.TemplateId, ct);
            if (template is null || template.Status == QualityInspectionTemplateStatus.Archived)
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Stage '{stageCode}' template is archived or missing."));
            var schema = QualityPlanTemplateService.ParseSchema(templateVersion);
            var gate = binding.GateBehavior ?? stage.GateBehavior;
            if (!QualityStageGateBehaviors.All.Contains(gate, StringComparer.OrdinalIgnoreCase))
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Stage '{stageCode}' has an invalid gate behavior."));
            gate = QualityStageGateBehaviors.All.First(g => string.Equals(g, gate, StringComparison.OrdinalIgnoreCase));
            var requiresReview = binding.RequiresReview ?? (stage.RequiresApproval || schema.ReviewRequired);
            var templateReq = schema.InspectorRequirements;
            var inspector = new QualityInspectorRequirementSpec(
                stage.RequiredSkillId ?? templateReq?.SkillId,
                stage.MinProficiencyOrdinal ?? templateReq?.MinLevelOrdinal,
                stage.RequiredCertificationTypeId ?? templateReq?.CertificationTypeId,
                templateReq?.WorkcenterRequirementId,
                stage.RequiredPermission ?? templateReq?.RequiredPermission);
            bindings.Add(new QualityPlanStageBindingView(stage.Code, stage.Name, stage.StageId,
                template.TemplateId, template.Code, template.Name, templateVersion.TemplateVersionId,
                templateVersion.VersionNumber, binding.Mandatory ?? stage.IsMandatory, requiresReview, gate,
                input.AllowConditionalAcceptance, inspector));
        }

        var rules = new List<QualityPlanRuleInput>();
        var normalizedRuleRows = new List<QualityPlanRuleInput>();
        foreach (var rule in input.Rules)
        {
            var kind = rule.RuleKind;
            if (!QualityPlanRuleKinds.All.Contains(kind, StringComparer.OrdinalIgnoreCase))
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"Unknown applicability rule kind '{rule.RuleKind}'."));
            kind = QualityPlanRuleKinds.All.First(k => string.Equals(k, kind, StringComparison.OrdinalIgnoreCase));
            var value = QualityPlanSupport.BlankToNull(rule.MatchValue);
            var id = rule.MatchId;
            if (kind == QualityPlanRuleKinds.Default)
            {
                if (value is not null || id.HasValue)
                    return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Default rule cannot carry a value or id."));
            }
            else if (kind == QualityPlanRuleKinds.CaseOverride)
            {
                if (id is null && Guid.TryParse(value, out var parsedId)) id = parsedId;
                if (id is null) return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("CaseOverride requires a case id."));
            }
            else if (kind == QualityPlanRuleKinds.WorkCenter)
            {
                if (id is null && Guid.TryParse(value, out var parsedWc)) id = parsedWc;
                if (id is null) return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("WorkCenter rule requires a work cell id."));
            }
            else if (string.IsNullOrWhiteSpace(value))
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation($"{kind} rule requires a match value."));
            if (value is { Length: > 200 })
                return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("Rule match value is limited to 200 characters."));
            normalizedRuleRows.Add(new QualityPlanRuleInput(kind, value, id));
        }
        if (normalizedRuleRows.Any(r => r.RuleKind == QualityPlanRuleKinds.Default) && normalizedRuleRows.Count > 1)
            return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Fail(Errors.Validation("A Default rule cannot be combined with other rules."));
        var definition = new StoredPlanDefinition(input.Priority, input.IsMandatory, input.AllowConditionalAcceptance, bindings);
        return Result<(StoredPlanDefinition, List<QualityPlanRuleInput>)>.Ok((definition, normalizedRuleRows));
    }

    private async Task<Result> ValidateStoredDefinitionAsync(Guid orgId, QualityPlanVersion version, CancellationToken ct)
    {
        var definition = QualityPlanSupport.ParseDefinition(version.DefinitionJson);
        if (definition.Stages.Count == 0)
            return Result.Fail(Errors.Validation("Plan definition has no stage bindings."));
        foreach (var binding in definition.Stages)
        {
            var templateVersion = await store.GetTemplateVersionAsync(orgId, binding.TemplateVersionId, ct);
            if (templateVersion is null || templateVersion.Status != QualityInspectionTemplateStatus.Published)
                return Result.Fail(Errors.Conflict($"Stage '{binding.StageCode}' references a template version that is no longer published."));
        }
        return Result.Ok();
    }

    private async Task AddRulesAsync(Guid orgId, Guid planVersionId, IReadOnlyList<QualityPlanRuleInput> rules, CancellationToken ct)
    {
        foreach (var rule in rules)
            await store.AddPlanRuleAsync(new QualityPlanApplicabilityRule
            {
                RuleId = Guid.NewGuid(), OrgId = orgId, PlanVersionId = planVersionId,
                RuleKind = rule.RuleKind, MatchValue = rule.MatchValue, MatchId = rule.MatchId
            }, ct);
    }

    private async Task<(QualityPlan? Plan, QualityPlanVersion? Version, Error? Error)> LoadCurrentAsync(
        Guid orgId, Guid planId, CancellationToken ct)
    {
        var plan = await store.GetPlanAsync(orgId, planId, ct);
        if (plan is null) return (null, null, Errors.NotFound("quality-plan", planId.ToString()));
        if (!plan.CurrentVersionId.HasValue) return (plan, null, Errors.Conflict("Plan has no current version."));
        var version = await store.GetPlanVersionAsync(orgId, plan.CurrentVersionId.Value, ct);
        return version is null ? (plan, null, Errors.Conflict("Plan current version was not found.")) : (plan, version, null);
    }

    private async Task<QualityPlanView> ToPlanViewAsync(Guid orgId, QualityPlan row, int versionCount,
        QualityPlanVersion? current, Dictionary<Guid, string> names, CancellationToken ct) => new(
        row.PlanId, row.Code, row.Name, row.Description, row.OwnerMembershipId,
        names.GetValueOrDefault(row.OwnerMembershipId), row.Status.ToString(), row.CurrentVersionId,
        row.CurrentVersionNumber, versionCount, row.CreatedByMembershipId, row.CreatedAtUtc,
        row.UpdatedAtUtc, RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty,
        current is null ? null : await ToVersionViewAsync(orgId, current, ct));

    private async Task<QualityPlanVersionView> ToVersionViewAsync(Guid orgId, QualityPlanVersion version, CancellationToken ct)
    {
        var definition = QualityPlanSupport.ParseDefinition(version.DefinitionJson);
        var rules = (await store.ListPlanRulesAsync(orgId, version.PlanVersionId, ct))
            .Select(r => new QualityPlanRuleView(r.RuleId, r.RuleKind, r.MatchValue, r.MatchId)).ToList();
        return new QualityPlanVersionView(version.PlanVersionId, version.PlanId, version.VersionNumber,
            version.Status.ToString(), definition.Priority, definition.IsMandatory,
            definition.AllowConditionalAcceptance, version.ChangeReason, version.EffectiveFromUtc,
            version.EffectiveToUtc, definition.Stages, rules, version.SubmittedAtUtc,
            version.SubmittedByMembershipId, version.ApprovedAtUtc, version.ApprovedByMembershipId,
            version.PublishedAtUtc, version.PublishedByMembershipId, version.SupersededAtUtc,
            version.SupersededByVersionId, version.CreatedByMembershipId, version.CreatedAtUtc,
            version.UpdatedAtUtc, RowVersionCodec.ToToken(version.RowVersion) ?? string.Empty);
    }
}
