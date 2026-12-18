// Module 07: program settings + configurable quality stage catalog with
// dependency cycle validation. Stage qualification requirements reference
// Module 06 skill/certification ids and identity permissions.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanCatalogService(
    IAdvancedQualityStore store,
    IOrganizationStore orgs,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<QualityProgramSettingsView>> GetSettingsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityProgramSettingsView>.Fail(Errors.Forbidden());
        var row = await store.GetSettingsAsync(ctx.OrgId, ct);
        return Result<QualityProgramSettingsView>.Ok(new QualityProgramSettingsView(
            row?.RequirePublishedPlanForAcceptedCases ?? false,
            row?.AllowConditionalAcceptance ?? false,
            row?.UpdatedAtUtc ?? DateTimeOffset.UnixEpoch,
            row is null ? string.Empty : RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty));
    }

    public async Task<Result<QualityProgramSettingsView>> UpdateSettingsAsync(
        MembershipContext ctx, QualityProgramSettingsInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityProgramSettingsView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityProgramSettingsView>.Fail(writable.Error);
        var row = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (row is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityProgramSettingsView>.Fail(Errors.Conflict("Quality settings changed concurrently; refresh and retry."));
        var now = clock.UtcNow;
        if (row is null)
        {
            row = new QualityProgramSettings
            {
                OrgId = ctx.OrgId,
                RequirePublishedPlanForAcceptedCases = input.RequirePublishedPlanForAcceptedCases ?? false,
                AllowConditionalAcceptance = input.AllowConditionalAcceptance ?? false,
                UpdatedAtUtc = now,
                UpdatedByMembershipId = ctx.MembershipId
            };
            await store.AddSettingsAsync(row, ct);
        }
        else
        {
            if (input.RequirePublishedPlanForAcceptedCases.HasValue)
                row.RequirePublishedPlanForAcceptedCases = input.RequirePublishedPlanForAcceptedCases.Value;
            if (input.AllowConditionalAcceptance.HasValue)
                row.AllowConditionalAcceptance = input.AllowConditionalAcceptance.Value;
            row.UpdatedAtUtc = now;
            row.UpdatedByMembershipId = ctx.MembershipId;
            await store.UpdateSettingsAsync(row, ct);
        }
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.settings.updated",
            "quality-settings", ctx.OrgId,
            $"requirePlan={row.RequirePublishedPlanForAcceptedCases};allowConditional={row.AllowConditionalAcceptance}", ct);
        return Result<QualityProgramSettingsView>.Ok(new QualityProgramSettingsView(
            row.RequirePublishedPlanForAcceptedCases, row.AllowConditionalAcceptance, row.UpdatedAtUtc,
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty));
    }

    public async Task<Result<IReadOnlyList<QualityStageView>>> ListStagesAsync(
        MembershipContext ctx, bool includeInactive = true, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityStageView>>.Fail(Errors.Forbidden());
        var stages = await store.ListStagesAsync(ctx.OrgId, includeInactive, ct);
        var deps = await store.ListStageDependenciesAsync(ctx.OrgId, ct);
        var byStage = deps.GroupBy(d => d.StageId).ToDictionary(g => g.Key, g => g.Select(d => d.PrerequisiteStageId).ToList());
        return Result<IReadOnlyList<QualityStageView>>.Ok(stages.Select(s => ToView(s,
            byStage.TryGetValue(s.StageId, out var prereq) ? prereq : [])).ToList());
    }

    public async Task<Result<QualityStageView>> CreateStageAsync(
        MembershipContext ctx, QualityStageInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityStageView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityStageView>.Fail(writable.Error);
        var valid = ValidateStageInput(input, out var code, out var name, out var gate, out var permission);
        if (valid.IsFailure) return Result<QualityStageView>.Fail(valid.Error);
        if (await store.GetStageByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<QualityStageView>.Fail(Errors.Conflict($"A quality stage with code '{code}' already exists."));
        var now = clock.UtcNow;
        var row = new QualityStage
        {
            StageId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = QualityPlanSupport.BlankToNull(input.Description),
            Sequence = input.Sequence ?? 0,
            ProductCategory = QualityPlanSupport.BlankToNull(input.ProductCategory),
            ProcessKey = QualityPlanSupport.BlankToNull(input.ProcessKey),
            IsMandatory = input.IsMandatory ?? true,
            RequiresApproval = input.RequiresApproval ?? false,
            GateBehavior = gate,
            RequiredSkillId = input.RequiredSkillId,
            MinProficiencyOrdinal = input.MinProficiencyOrdinal,
            RequiredCertificationTypeId = input.RequiredCertificationTypeId,
            RequiredPermission = permission,
            IsActive = input.IsActive ?? true,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        if (input.PrerequisiteStageIds is { Count: > 0 })
        {
            var prereqResult = await ValidatePrerequisitesAsync(ctx.OrgId, row.StageId, input.PrerequisiteStageIds, ct);
            if (prereqResult.IsFailure) return Result<QualityStageView>.Fail(prereqResult.Error);
        }
        await store.AddStageAsync(row, ct);
        var prereqIds = new List<Guid>();
        foreach (var prerequisiteId in (input.PrerequisiteStageIds ?? []).Distinct())
        {
            await store.AddStageDependencyAsync(new QualityStageDependency
            {
                DependencyId = Guid.NewGuid(), OrgId = ctx.OrgId, StageId = row.StageId,
                PrerequisiteStageId = prerequisiteId
            }, ct);
            prereqIds.Add(prerequisiteId);
        }
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.stage.created",
            "quality-stage", row.StageId, $"code={code}", ct);
        return Result<QualityStageView>.Ok(ToView(row, prereqIds));
    }

    public async Task<Result<QualityStageView>> UpdateStageAsync(
        MembershipContext ctx, Guid stageId, QualityStageInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<QualityStageView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityStageView>.Fail(writable.Error);
        var row = await store.GetStageAsync(ctx.OrgId, stageId, ct);
        if (row is null) return Result<QualityStageView>.Fail(Errors.NotFound("quality-stage", stageId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityStageView>.Fail(Errors.Conflict("Quality stage changed concurrently; refresh and retry."));
        var valid = ValidateStageInput(input, out var code, out var name, out var gate, out var permission);
        if (valid.IsFailure) return Result<QualityStageView>.Fail(valid.Error);
        var byCode = await store.GetStageByCodeAsync(ctx.OrgId, code, ct);
        if (byCode is not null && byCode.StageId != stageId)
            return Result<QualityStageView>.Fail(Errors.Conflict($"A quality stage with code '{code}' already exists."));
        var prereqIds = (input.PrerequisiteStageIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (prereqIds.Contains(stageId))
            return Result<QualityStageView>.Fail(Errors.Validation("A stage cannot depend on itself."));
        var prereqResult = await ValidatePrerequisitesAsync(ctx.OrgId, stageId, prereqIds, ct);
        if (prereqResult.IsFailure) return Result<QualityStageView>.Fail(prereqResult.Error);

        row.Code = code; row.Name = name;
        row.Description = QualityPlanSupport.BlankToNull(input.Description);
        row.Sequence = input.Sequence ?? row.Sequence;
        row.ProductCategory = QualityPlanSupport.BlankToNull(input.ProductCategory);
        row.ProcessKey = QualityPlanSupport.BlankToNull(input.ProcessKey);
        row.IsMandatory = input.IsMandatory ?? row.IsMandatory;
        row.RequiresApproval = input.RequiresApproval ?? row.RequiresApproval;
        row.GateBehavior = gate;
        row.RequiredSkillId = input.RequiredSkillId;
        row.MinProficiencyOrdinal = input.MinProficiencyOrdinal;
        row.RequiredCertificationTypeId = input.RequiredCertificationTypeId;
        row.RequiredPermission = permission;
        row.IsActive = input.IsActive ?? row.IsActive;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateStageAsync(row, ct);
        var existing = await store.ListStageDependenciesForStageAsync(ctx.OrgId, stageId, ct);
        foreach (var dep in existing.Where(d => !prereqIds.Contains(d.PrerequisiteStageId)))
            await store.RemoveStageDependencyAsync(dep, ct);
        foreach (var pid in prereqIds.Where(id => existing.All(d => d.PrerequisiteStageId != id)))
            await store.AddStageDependencyAsync(new QualityStageDependency
            {
                DependencyId = Guid.NewGuid(), OrgId = ctx.OrgId, StageId = stageId, PrerequisiteStageId = pid
            }, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.stage.updated",
            "quality-stage", row.StageId, $"code={code}", ct);
        return Result<QualityStageView>.Ok(ToView(row, prereqIds));
    }

    private static Result ValidateStageInput(QualityStageInput input, out string code, out string name,
        out string gate, out string? permission)
    {
        code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        name = (input.Name ?? string.Empty).Trim();
        gate = input.GateBehavior ?? QualityStageGateBehaviors.BeforeRelease;
        permission = QualityPlanSupport.BlankToNull(input.RequiredPermission);
        if (code.Length is < 2 or > 64 || !code.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.'))
            return Result.Fail(Errors.Validation("Stage code is required (2-64 letters, digits, _ - .)."));
        if (name.Length is < 2 or > 150)
            return Result.Fail(Errors.Validation("Stage name is required (2-150 characters)."));
        if (input.Description is { Length: > 1000 }) return Result.Fail(Errors.Validation("Stage description is limited to 1000 characters."));
        if (!QualityStageGateBehaviors.All.Contains(gate, StringComparer.OrdinalIgnoreCase))
            return Result.Fail(Errors.Validation("Gate behavior must be None, BeforeNextStage, BeforeRelease or BeforeDispatch."));
        var gateInput = gate;
        gate = QualityStageGateBehaviors.All.First(g => string.Equals(g, gateInput, StringComparison.OrdinalIgnoreCase));
        if (input.MinProficiencyOrdinal is < 1 or > 20)
            return Result.Fail(Errors.Validation("Minimum proficiency must be 1-20."));
        if (permission is not null && !PermissionCatalog.All.Contains(permission))
            return Result.Fail(Errors.Validation($"Unknown required permission '{permission}'."));
        if (input.RequiredSkillId == Guid.Empty || input.RequiredCertificationTypeId == Guid.Empty)
            return Result.Fail(Errors.Validation("Skill/certification requirement ids cannot be empty."));
        return Result.Ok();
    }

    private async Task<Result> ValidatePrerequisitesAsync(
        Guid orgId, Guid stageId, IReadOnlyList<Guid> prerequisites, CancellationToken ct)
    {
        if (prerequisites.Count > 20)
            return Result.Fail(Errors.Validation("A stage may have at most 20 prerequisite stages."));
        var stages = await store.ListStagesAsync(orgId, true, ct);
        var known = stages.Select(s => s.StageId).ToHashSet();
        if (prerequisites.Any(id => id == Guid.Empty || !known.Contains(id)))
            return Result.Fail(Errors.Validation("A prerequisite stage does not exist in this organization."));
        // Cycle check on the dependency graph (stage -> prerequisite).
        var deps = await store.ListStageDependenciesAsync(orgId, ct);
        var adjacency = deps.GroupBy(d => d.StageId).ToDictionary(g => g.Key, g => g.Select(d => d.PrerequisiteStageId).ToList());
        adjacency[stageId] = [.. prerequisites];
        var visiting = new HashSet<Guid>();
        var visited = new HashSet<Guid>();
        bool HasCycle(Guid node)
        {
            if (visiting.Contains(node)) return true;
            if (!visited.Add(node)) return false;
            visiting.Add(node);
            if (adjacency.TryGetValue(node, out var next))
                foreach (var dep in next)
                    if (HasCycle(dep)) return true;
            visiting.Remove(node);
            return false;
        }
        return HasCycle(stageId)
            ? Result.Fail(Errors.Validation("Stage dependencies would create a circular dependency."))
            : Result.Ok();
    }

    private static QualityStageView ToView(QualityStage s, IReadOnlyList<Guid> prereqIds) => new(
        s.StageId, s.Code, s.Name, s.Description, s.Sequence, s.ProductCategory, s.ProcessKey,
        s.IsMandatory, s.RequiresApproval, s.GateBehavior, s.RequiredSkillId, s.MinProficiencyOrdinal,
        s.RequiredCertificationTypeId, s.RequiredPermission, s.IsActive, prereqIds,
        s.UpdatedAtUtc, RowVersionCodec.ToToken(s.RowVersion) ?? string.Empty);
}
