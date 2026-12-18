// Module 06: workforce settings, skill taxonomy/versioning, proficiency
// frameworks and declarative qualification requirements.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceCatalogService(
    IWorkforceManagementStore store,
    IOrganizationStore orgs,
    IEquipmentStore equipmentStore,
    IAuditWriter audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static Result RequireRead(MembershipContext ctx) =>
        ctx.Has("workforce.read") ? Result.Ok() : Result.Fail(Errors.Forbidden());
    private static Result RequireManage(MembershipContext ctx) =>
        ctx.Has("workforce.manage") ? Result.Ok() : Result.Fail(Errors.Forbidden());
    private static Result RequireSkillsManage(MembershipContext ctx) =>
        ctx.Has("workforce.skills.manage") ? Result.Ok() : Result.Fail(Errors.Forbidden());

    // ---------------------------------------------------------------------
    // Settings
    // ---------------------------------------------------------------------
    private async Task<WorkforceSettings> GetOrCreateSettingsAsync(Guid orgId, Guid actorMembershipId, CancellationToken ct)
    {
        var row = await store.GetSettingsAsync(orgId, ct);
        if (row is not null) return row;
        var now = clock.UtcNow;
        row = new WorkforceSettings
        {
            OrgId = orgId, SeparationOfDutiesEnabled = true, AllowSelfApprovalException = false,
            ExpiryWarningDaysCsv = "90,60,30,7", UnderutilizedPercent = 40, HighWorkloadPercent = 85,
            OverloadedPercent = 100, EnforceStrictVerificationOnAssignment = false,
            UpdatedByMembershipId = actorMembershipId, UpdatedAtUtc = now
        };
        await store.AddSettingsAsync(row, ct);
        await store.SaveChangesAsync(ct);
        return row;
    }

    private static WorkforceSettingsView ToSettingsView(WorkforceSettings s) => new(
        s.SeparationOfDutiesEnabled, s.AllowSelfApprovalException, s.ExpiryWarningDaysCsv,
        s.WarningDays(), s.UnderutilizedPercent, s.HighWorkloadPercent, s.OverloadedPercent,
        s.EnforceStrictVerificationOnAssignment, WorkforceSupport.Iso(s.UpdatedAtUtc),
        RowVersionCodec.ToToken(s.RowVersion) ?? string.Empty);

    public async Task<Result<WorkforceSettingsView>> GetSettingsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<WorkforceSettingsView>.Fail(read.Error);
        var row = await GetOrCreateSettingsAsync(ctx.OrgId, ctx.MembershipId, ct);
        return Result<WorkforceSettingsView>.Ok(ToSettingsView(row));
    }

    public async Task<Result<WorkforceSettingsView>> UpdateSettingsAsync(
        MembershipContext ctx, WorkforceSettingsInput input, CancellationToken ct = default)
    {
        var manage = RequireManage(ctx);
        if (manage.IsFailure) return Result<WorkforceSettingsView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkforceSettingsView>.Fail(writable.Error);
        var row = await GetOrCreateSettingsAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<WorkforceSettingsView>.Fail(Errors.Conflict(
                "Workforce settings changed concurrently; reload and retry."));
        if (input.ExpiryWarningDaysCsv is not null)
        {
            var parts = input.ExpiryWarningDaysCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length is < 1 or > 6 || parts.Any(p => !int.TryParse(p, out var n) || n is < 0 or > 3650))
                return Result<WorkforceSettingsView>.Fail(Errors.Validation(
                    "Expiry warning days must be 1-6 comma-separated integers between 0 and 3650."));
            row.ExpiryWarningDaysCsv = string.Join(",", parts.Select(int.Parse)
                .Distinct().OrderByDescending(x => x));
        }
        if (input.UnderutilizedPercent is { } under && under is < 1 or > 99)
            return Result<WorkforceSettingsView>.Fail(Errors.Validation("Underutilized threshold must be 1-99."));
        if (input.HighWorkloadPercent is { } high && high is < 1 or > 200)
            return Result<WorkforceSettingsView>.Fail(Errors.Validation("High workload threshold must be 1-200."));
        if (input.OverloadedPercent is { } over && over is < 1 or > 300)
            return Result<WorkforceSettingsView>.Fail(Errors.Validation("Overloaded threshold must be 1-300."));
        var underP = input.UnderutilizedPercent ?? row.UnderutilizedPercent;
        var highP = input.HighWorkloadPercent ?? row.HighWorkloadPercent;
        var overP = input.OverloadedPercent ?? row.OverloadedPercent;
        if (!(underP < highP && highP <= overP))
            return Result<WorkforceSettingsView>.Fail(Errors.Validation(
                "Thresholds must satisfy underutilized < high workload <= overloaded."));
        if (input.SeparationOfDutiesEnabled.HasValue) row.SeparationOfDutiesEnabled = input.SeparationOfDutiesEnabled.Value;
        if (input.AllowSelfApprovalException.HasValue) row.AllowSelfApprovalException = input.AllowSelfApprovalException.Value;
        if (input.EnforceStrictVerificationOnAssignment.HasValue)
            row.EnforceStrictVerificationOnAssignment = input.EnforceStrictVerificationOnAssignment.Value;
        row.UnderutilizedPercent = underP;
        row.HighWorkloadPercent = highP;
        row.OverloadedPercent = overP;
        row.UpdatedByMembershipId = ctx.MembershipId;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateSettingsAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkforceSettingsView>.Fail(Errors.Conflict("Workforce settings changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.settings.updated",
            "workforce-settings", ctx.OrgId, "success", $"sod={row.SeparationOfDutiesEnabled};selfException={row.AllowSelfApprovalException}", ct);
        return Result<WorkforceSettingsView>.Ok(ToSettingsView(row));
    }

    // ---------------------------------------------------------------------
    // Skill taxonomy
    // ---------------------------------------------------------------------
    public async Task<Result<IReadOnlyList<SkillCategoryView>>> ListSkillCategoriesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<SkillCategoryView>>.Fail(read.Error);
        var rows = await store.ListSkillCategoriesAsync(ctx.OrgId, ct);
        var profiles = await store.ListSkillProfilesAsync(ctx.OrgId, ct);
        var counts = profiles.Where(p => p.CategoryId.HasValue).GroupBy(p => p.CategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        return Result<IReadOnlyList<SkillCategoryView>>.Ok(rows.Select(c => new SkillCategoryView(
            c.CategoryId, c.Code, c.Name, c.Description, c.SortOrder, c.IsActive,
            counts.GetValueOrDefault(c.CategoryId))).ToList());
    }

    public async Task<Result<SkillCategoryView>> CreateSkillCategoryAsync(
        MembershipContext ctx, SkillCategoryInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<SkillCategoryView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillCategoryView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 1 or > 64) return Result<SkillCategoryView>.Fail(Errors.Validation("Category code is required (1-64 characters)."));
        if (name.Length is < 1 or > 150) return Result<SkillCategoryView>.Fail(Errors.Validation("Category name is required (1-150 characters)."));
        var description = WorkforceSupport.BlankToNull(input.Description);
        if (description is { Length: > 1000 }) return Result<SkillCategoryView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        var categories = await store.ListSkillCategoriesAsync(ctx.OrgId, ct);
        if (categories.Any(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCategoryView>.Fail(Errors.Conflict("A skill category with this code already exists."));
        var now = clock.UtcNow;
        var row = new SkillCategory
        {
            CategoryId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = description, SortOrder = input.SortOrder ?? 0, IsActive = input.IsActive ?? true,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddSkillCategoryAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.skill-category.created",
            "skill-category", row.CategoryId, "success", code, ct);
        return Result<SkillCategoryView>.Ok(new SkillCategoryView(row.CategoryId, row.Code, row.Name,
            row.Description, row.SortOrder, row.IsActive, 0));
    }

    public async Task<Result<SkillCategoryView>> UpdateSkillCategoryAsync(
        MembershipContext ctx, Guid categoryId, SkillCategoryInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<SkillCategoryView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillCategoryView>.Fail(writable.Error);
        var row = await store.GetSkillCategoryAsync(ctx.OrgId, categoryId, ct);
        if (row is null) return Result<SkillCategoryView>.Fail(Errors.NotFound("skill-category", categoryId.ToString()));
        var code = (input.Code ?? string.Empty).Trim();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 1 or > 64 || name.Length is < 1 or > 150)
            return Result<SkillCategoryView>.Fail(Errors.Validation("Category code and name are required."));
        var categories = await store.ListSkillCategoriesAsync(ctx.OrgId, ct);
        if (categories.Any(c => c.CategoryId != categoryId && string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCategoryView>.Fail(Errors.Conflict("A skill category with this code already exists."));
        row.Code = code;
        row.Name = name;
        row.Description = WorkforceSupport.BlankToNull(input.Description);
        if (row.Description is { Length: > 1000 }) return Result<SkillCategoryView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        row.SortOrder = input.SortOrder ?? row.SortOrder;
        row.IsActive = input.IsActive ?? row.IsActive;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateSkillCategoryAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SkillCategoryView>.Fail(Errors.Conflict("Category changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.skill-category.updated",
            "skill-category", row.CategoryId, "success", code, ct);
        var count = (await store.ListSkillProfilesAsync(ctx.OrgId, ct)).Count(p => p.CategoryId == categoryId);
        return Result<SkillCategoryView>.Ok(new SkillCategoryView(row.CategoryId, row.Code, row.Name,
            row.Description, row.SortOrder, row.IsActive, count));
    }

    public async Task<Result<IReadOnlyList<SkillCatalogItemView>>> ListSkillsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<SkillCatalogItemView>>.Fail(read.Error);
        var rows = await BuildSkillViewsAsync(ctx.OrgId, null, ct);
        return Result<IReadOnlyList<SkillCatalogItemView>>.Ok(rows);
    }

    public async Task<Result<SkillCatalogItemView>> GetSkillAsync(
        MembershipContext ctx, Guid skillId, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<SkillCatalogItemView>.Fail(read.Error);
        var rows = await BuildSkillViewsAsync(ctx.OrgId, skillId, ct);
        return rows.Count == 0
            ? Result<SkillCatalogItemView>.Fail(Errors.NotFound("skill", skillId.ToString()))
            : Result<SkillCatalogItemView>.Ok(rows[0]);
    }

    private async Task<List<SkillCatalogItemView>> BuildSkillViewsAsync(Guid orgId, Guid? skillId, CancellationToken ct)
    {
        var skills = await store.ListSkillsAsync(orgId, ct);
        if (skillId.HasValue) skills = skills.Where(s => s.SkillId == skillId.Value).ToList();
        var profiles = (await store.ListSkillProfilesAsync(orgId, ct)).ToDictionary(p => p.SkillId);
        var categories = (await store.ListSkillCategoriesAsync(orgId, ct)).ToDictionary(c => c.CategoryId);
        var certTypes = (await store.ListCertificationTypesAsync(orgId, false, ct)).ToDictionary(t => t.CertificationTypeId);
        var relations = await store.ListSkillRelationsAsync(orgId, null, ct);
        var applicabilities = await store.ListSkillApplicabilitiesAsync(orgId, null, ct);
        var skillNames = skills.ToDictionary(s => s.SkillId, s => s.Name);
        var workcells = (await store.ListWorkcellsAsync(orgId, ct)).ToDictionary(w => w.WorkcellId, w => w.Name);
        var views = new List<SkillCatalogItemView>();
        var now = clock.UtcNow;
        foreach (var s in skills)
        {
            profiles.TryGetValue(s.SkillId, out var p);
            var active = p?.IsActive ?? true;
            var rels = relations.Where(r => r.SkillId == s.SkillId).Select(r => new SkillRelationView(
                r.RelationId, r.RelatedSkillId, skillNames.GetValueOrDefault(r.RelatedSkillId, "?"),
                r.RelationKind, r.MinLevelOrdinal)).ToList();
            var apps = applicabilities.Where(a => a.SkillId == s.SkillId).Select(a =>
            {
                var display = a.ScopeKind == SkillApplicabilityScopes.Workcell
                    ? (a.ScopeId is { } wid ? workcells.GetValueOrDefault(wid) : null)
                    : a.ScopeValue;
                return new SkillApplicabilityView(a.ApplicabilityId, a.ScopeKind, a.ScopeId, a.ScopeValue, display);
            }).ToList();
            var categoryName = p?.CategoryId is { } cid && categories.TryGetValue(cid, out var cat) ? cat.Name : null;
            var certName = p?.RequiredCertificationTypeId is { } tid && certTypes.TryGetValue(tid, out var ctRow) ? ctRow.Name : null;
            views.Add(new SkillCatalogItemView(
                s.SkillId, s.Name, p?.Code, p?.CategoryId, categoryName, p?.Description,
                p?.ParentSkillId, p?.ParentSkillId is { } pid ? skillNames.GetValueOrDefault(pid) : null,
                p?.DefaultAssessmentMethod, p?.DefaultValidityDays, p?.RequiredCertificationTypeId, certName,
                active, p?.CurrentVersionNumber ?? 1, p?.Source ?? "Legacy",
                rels, apps, WorkforceSupport.Iso(p?.CreatedAtUtc ?? s.CreatedAtUtc),
                WorkforceSupport.Iso(p?.UpdatedAtUtc ?? s.CreatedAtUtc),
                RowVersionCodec.ToToken(p?.RowVersion)));
        }
        return views.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ThenBy(v => v.SkillId).ToList();
    }

    public async Task<Result<SkillCatalogItemView>> CreateSkillAsync(
        MembershipContext ctx, SkillCatalogCreateInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<SkillCatalogItemView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillCatalogItemView>.Fail(writable.Error);
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<SkillCatalogItemView>.Fail(Errors.Validation("Skill name is required (2-100 characters)."));
        var code = WorkforceSupport.BlankToNull(input.Code)?.ToUpperInvariant();
        if (code is { Length: > 64 }) return Result<SkillCatalogItemView>.Fail(Errors.Validation("Skill code is limited to 64 characters."));
        var description = WorkforceSupport.BlankToNull(input.Description);
        if (description is { Length: > 2000 }) return Result<SkillCatalogItemView>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (input.DefaultValidityDays is { } dv && dv is < 1 or > 3650)
            return Result<SkillCatalogItemView>.Fail(Errors.Validation("Default validity days must be 1-3650."));
        var method = WorkforceSupport.BlankToNull(input.DefaultAssessmentMethod);
        if (method is { Length: > 64 }) return Result<SkillCatalogItemView>.Fail(Errors.Validation("Assessment method is limited to 64 characters."));

        var skills = await store.ListSkillsAsync(ctx.OrgId, ct);
        if (skills.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCatalogItemView>.Fail(Errors.Conflict("A skill with this name already exists."));
        var profiles = await store.ListSkillProfilesAsync(ctx.OrgId, ct);
        if (code is not null && profiles.Any(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCatalogItemView>.Fail(Errors.Conflict("A skill with this code already exists."));
        var validated = await ValidateSkillReferencesAsync(ctx.OrgId, input, null, ct);
        if (validated.IsFailure) return Result<SkillCatalogItemView>.Fail(validated.Error);

        var now = clock.UtcNow;
        var skillId = Guid.NewGuid();
        var skill = new Skill
        {
            SkillId = skillId, OrgId = ctx.OrgId, Name = name, CreatedAtUtc = now
        };
        var profile = new SkillDefinitionProfile
        {
            SkillId = skillId, OrgId = ctx.OrgId, CategoryId = input.CategoryId, Code = code,
            Description = description, ParentSkillId = input.ParentSkillId,
            DefaultAssessmentMethod = method, DefaultValidityDays = input.DefaultValidityDays,
            RequiredCertificationTypeId = input.RequiredCertificationTypeId, IsActive = true,
            CurrentVersionNumber = 1, Source = "Module06", CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddSkillAsync(skill, ct);
        await store.AddSkillProfileAsync(profile, ct);
        var relations = BuildRelations(ctx, skillId, input.Relations, now);
        foreach (var r in relations) await store.AddSkillRelationAsync(r, ct);
        var apps = BuildApplicabilities(ctx, skillId, input.Applicabilities, now);
        foreach (var a in apps) await store.AddSkillApplicabilityAsync(a, ct);
        await store.AddSkillVersionAsync(BuildVersion(ctx, skillId, 1, name, profile, relations, apps, input.ChangeNote, now), ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.skill.created",
            "skill", skillId, "success", name, ct);
        return await GetSkillAsync(ctx, skillId, ct);
    }

    public async Task<Result<SkillCatalogItemView>> UpdateSkillAsync(
        MembershipContext ctx, Guid skillId, SkillCatalogUpdateInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<SkillCatalogItemView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillCatalogItemView>.Fail(writable.Error);
        var skill = await store.GetSkillAsync(ctx.OrgId, skillId, ct);
        if (skill is null) return Result<SkillCatalogItemView>.Fail(Errors.NotFound("skill", skillId.ToString()));
        var profile = await store.GetSkillProfileAsync(ctx.OrgId, skillId, ct);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, profile?.RowVersion))
            return Result<SkillCatalogItemView>.Fail(Errors.Conflict("Skill definition changed concurrently; reload and retry."));
        if (profile is null)
        {
            var nowLegacy = clock.UtcNow;
            profile = new SkillDefinitionProfile
            {
                SkillId = skillId, OrgId = ctx.OrgId, IsActive = true, CurrentVersionNumber = 1,
                Source = "Legacy", CreatedAtUtc = nowLegacy, UpdatedAtUtc = nowLegacy
            };
            await store.AddSkillProfileAsync(profile, ct);
        }
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 100)
            return Result<SkillCatalogItemView>.Fail(Errors.Validation("Skill name is required (2-100 characters)."));
        var code = WorkforceSupport.BlankToNull(input.Code)?.ToUpperInvariant();
        if (code is { Length: > 64 }) return Result<SkillCatalogItemView>.Fail(Errors.Validation("Skill code is limited to 64 characters."));
        var description = WorkforceSupport.BlankToNull(input.Description);
        if (description is { Length: > 2000 }) return Result<SkillCatalogItemView>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (input.DefaultValidityDays is { } dv && dv is < 1 or > 3650)
            return Result<SkillCatalogItemView>.Fail(Errors.Validation("Default validity days must be 1-3650."));
        var skills = await store.ListSkillsAsync(ctx.OrgId, ct);
        if (skills.Any(s => s.SkillId != skillId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCatalogItemView>.Fail(Errors.Conflict("A skill with this name already exists."));
        var profiles = await store.ListSkillProfilesAsync(ctx.OrgId, ct);
        if (code is not null && profiles.Any(p => p.SkillId != skillId && string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<SkillCatalogItemView>.Fail(Errors.Conflict("A skill with this code already exists."));
        var validated = await ValidateSkillReferencesAsync(ctx.OrgId,
            new SkillCatalogCreateInput(input.Name, input.Code, input.CategoryId, input.Description,
                input.ParentSkillId, input.DefaultAssessmentMethod, input.DefaultValidityDays,
                input.RequiredCertificationTypeId, input.Relations, input.Applicabilities, input.ChangeNote),
            skillId, ct);
        if (validated.IsFailure) return Result<SkillCatalogItemView>.Fail(validated.Error);

        var now = clock.UtcNow;
        skill.Name = name;
        profile.CategoryId = input.CategoryId;
        profile.Code = code;
        profile.Description = description;
        profile.ParentSkillId = input.ParentSkillId;
        profile.DefaultAssessmentMethod = WorkforceSupport.BlankToNull(input.DefaultAssessmentMethod);
        if (profile.DefaultAssessmentMethod is { Length: > 64 })
            return Result<SkillCatalogItemView>.Fail(Errors.Validation("Assessment method is limited to 64 characters."));
        profile.DefaultValidityDays = input.DefaultValidityDays;
        profile.RequiredCertificationTypeId = input.RequiredCertificationTypeId;
        profile.CurrentVersionNumber++;
        profile.UpdatedAtUtc = now;
        await store.UpdateSkillAsync(skill, ct);
        await store.UpdateSkillProfileAsync(profile, ct);
        var oldRelations = await store.ListSkillRelationsAsync(ctx.OrgId, skillId, ct);
        foreach (var r in oldRelations) await store.RemoveSkillRelationAsync(r, ct);
        var newRelations = BuildRelations(ctx, skillId, input.Relations, now);
        foreach (var r in newRelations) await store.AddSkillRelationAsync(r, ct);
        var oldApps = await store.ListSkillApplicabilitiesAsync(ctx.OrgId, skillId, ct);
        foreach (var a in oldApps) await store.RemoveSkillApplicabilityAsync(a, ct);
        var newApps = BuildApplicabilities(ctx, skillId, input.Applicabilities, now);
        foreach (var a in newApps) await store.AddSkillApplicabilityAsync(a, ct);
        await store.AddSkillVersionAsync(BuildVersion(ctx, skillId, profile.CurrentVersionNumber, name, profile,
            newRelations, newApps, input.ChangeNote, now), ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SkillCatalogItemView>.Fail(Errors.Conflict("Skill definition changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.skill.updated",
            "skill", skillId, "success", $"version={profile.CurrentVersionNumber};{name}", ct);
        return await GetSkillAsync(ctx, skillId, ct);
    }

    public async Task<Result<SkillCatalogItemView>> SetSkillStatusAsync(
        MembershipContext ctx, Guid skillId, SkillStatusInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<SkillCatalogItemView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SkillCatalogItemView>.Fail(writable.Error);
        var skill = await store.GetSkillAsync(ctx.OrgId, skillId, ct);
        if (skill is null) return Result<SkillCatalogItemView>.Fail(Errors.NotFound("skill", skillId.ToString()));
        var profile = await store.GetSkillProfileAsync(ctx.OrgId, skillId, ct);
        var now = clock.UtcNow;
        if (profile is null)
        {
            profile = new SkillDefinitionProfile
            {
                SkillId = skillId, OrgId = ctx.OrgId, IsActive = true, CurrentVersionNumber = 1,
                Source = "Legacy", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddSkillProfileAsync(profile, ct);
        }
        profile.IsActive = input.IsActive;
        profile.UpdatedAtUtc = now;
        await store.UpdateSkillProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.skill.status",
            "skill", skillId, "success", $"active={input.IsActive};{WorkforceSupport.BlankToNull(input.Note)}", ct);
        return await GetSkillAsync(ctx, skillId, ct);
    }

    public async Task<Result<IReadOnlyList<SkillDefinitionVersionView>>> ListSkillVersionsAsync(
        MembershipContext ctx, Guid skillId, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<SkillDefinitionVersionView>>.Fail(read.Error);
        var skill = await store.GetSkillAsync(ctx.OrgId, skillId, ct);
        if (skill is null) return Result<IReadOnlyList<SkillDefinitionVersionView>>.Fail(Errors.NotFound("skill", skillId.ToString()));
        var rows = await store.ListSkillVersionsAsync(ctx.OrgId, skillId, ct);
        return Result<IReadOnlyList<SkillDefinitionVersionView>>.Ok(rows.Select(v =>
            new SkillDefinitionVersionView(v.VersionId, v.VersionNumber, v.ChangeNote,
                WorkforceSupport.Iso(v.CreatedAtUtc))).ToList());
    }

    private async Task<Result> ValidateSkillReferencesAsync(
        Guid orgId, SkillCatalogCreateInput input, Guid? skillId, CancellationToken ct)
    {
        if (input.ParentSkillId.HasValue)
        {
            if (input.ParentSkillId == skillId) return Result.Fail(Errors.Validation("A skill cannot be its own parent."));
            var parent = await store.GetSkillAsync(orgId, input.ParentSkillId.Value, ct);
            if (parent is null) return Result.Fail(Errors.NotFound("parent-skill", input.ParentSkillId.Value.ToString()));
            // Prevent parent cycles by walking up the existing profile chain.
            var visited = new HashSet<Guid> { skillId ?? Guid.Empty };
            var current = parent;
            var profiles = await store.ListSkillProfilesAsync(orgId, ct);
            var byId = profiles.ToDictionary(p => p.SkillId);
            while (current is not null)
            {
                if (!visited.Add(current.SkillId)) return Result.Fail(Errors.Validation("Skill parent hierarchy contains a cycle."));
                if (!byId.TryGetValue(current.SkillId, out var p) || p.ParentSkillId is null) break;
                current = await store.GetSkillAsync(orgId, p.ParentSkillId.Value, ct);
            }
        }
        if (input.CategoryId.HasValue)
        {
            var cat = await store.GetSkillCategoryAsync(orgId, input.CategoryId.Value, ct);
            if (cat is null) return Result.Fail(Errors.NotFound("skill-category", input.CategoryId.Value.ToString()));
        }
        if (input.RequiredCertificationTypeId.HasValue)
        {
            var cert = await store.GetCertificationTypeAsync(orgId, input.RequiredCertificationTypeId.Value, ct);
            if (cert is null) return Result.Fail(Errors.NotFound("certification-type", input.RequiredCertificationTypeId.Value.ToString()));
        }
        var skills = (await store.ListSkillsAsync(orgId, ct)).Select(s => s.SkillId).ToHashSet();
        foreach (var r in input.Relations ?? [])
        {
            if (!SkillRelationKinds.IsKnown(r.RelationKind))
                return Result.Fail(Errors.Validation("Unknown skill relation kind (Prerequisite, Related, Equivalent)."));
            if (r.RelatedSkillId == skillId) return Result.Fail(Errors.Validation("A skill cannot relate to itself."));
            if (!skills.Contains(r.RelatedSkillId))
                return Result.Fail(Errors.NotFound("related-skill", r.RelatedSkillId.ToString()));
            if (r.MinLevelOrdinal is { } m && m is < 1 or > 10)
                return Result.Fail(Errors.Validation("Relation minimum level must be 1-10."));
        }
        var workcells = (await store.ListWorkcellsAsync(orgId, ct)).Select(w => w.WorkcellId).ToHashSet();
        foreach (var a in input.Applicabilities ?? [])
        {
            if (!SkillApplicabilityScopes.IsKnown(a.ScopeKind))
                return Result.Fail(Errors.Validation("Unknown skill applicability scope."));
            if (a.ScopeKind == SkillApplicabilityScopes.Workcell)
            {
                if (a.ScopeId is null || !workcells.Contains(a.ScopeId.Value))
                    return Result.Fail(Errors.Validation("A workcell applicability requires an existing workcell id."));
            }
            else if (string.IsNullOrWhiteSpace(a.ScopeValue) || a.ScopeValue.Trim().Length > 150)
                return Result.Fail(Errors.Validation("Operation/product applicability requires a scope value (max 150)."));
        }
        return Result.Ok();
    }

    private static List<SkillRelation> BuildRelations(
        MembershipContext ctx, Guid skillId, IReadOnlyList<SkillRelationInput>? inputs, DateTimeOffset now) =>
        (inputs ?? []).GroupBy(r => (r.RelatedSkillId, r.RelationKind)).Select(g => g.First()).Select(r =>
            new SkillRelation
            {
                RelationId = Guid.NewGuid(), OrgId = ctx.OrgId, SkillId = skillId,
                RelatedSkillId = r.RelatedSkillId, RelationKind = r.RelationKind,
                MinLevelOrdinal = r.MinLevelOrdinal, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now
            }).ToList();

    private static List<SkillApplicability> BuildApplicabilities(
        MembershipContext ctx, Guid skillId, IReadOnlyList<SkillApplicabilityInput>? inputs, DateTimeOffset now) =>
        (inputs ?? []).Select(a => new SkillApplicability
        {
            ApplicabilityId = Guid.NewGuid(), OrgId = ctx.OrgId, SkillId = skillId,
            ScopeKind = a.ScopeKind,
            ScopeId = a.ScopeKind == SkillApplicabilityScopes.Workcell ? a.ScopeId : null,
            ScopeValue = a.ScopeKind == SkillApplicabilityScopes.Workcell ? null : a.ScopeValue?.Trim(),
            CreatedAtUtc = now
        }).ToList();

    private static SkillDefinitionVersion BuildVersion(
        MembershipContext ctx, Guid skillId, int version, string name, SkillDefinitionProfile profile,
        IReadOnlyList<SkillRelation> relations, IReadOnlyList<SkillApplicability> apps,
        string? changeNote, DateTimeOffset now) => new()
    {
        VersionId = Guid.NewGuid(), OrgId = ctx.OrgId, SkillId = skillId, VersionNumber = version,
        SnapshotJson = JsonSerializer.Serialize(new
        {
            name, profile.CategoryId, profile.Code, profile.Description, profile.ParentSkillId,
            profile.DefaultAssessmentMethod, profile.DefaultValidityDays,
            profile.RequiredCertificationTypeId, profile.IsActive,
            relations = relations.Select(r => new { r.RelatedSkillId, r.RelationKind, r.MinLevelOrdinal }).ToList(),
            applicabilities = apps.Select(a => new { a.ScopeKind, a.ScopeId, a.ScopeValue }).ToList()
        }, Json),
        ChangeNote = WorkforceSupport.BlankToNull(changeNote),
        CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
    };

    // ---------------------------------------------------------------------
    // Proficiency frameworks
    // ---------------------------------------------------------------------
    private async Task EnsureDefaultFrameworkAsync(MembershipContext ctx, CancellationToken ct)
    {
        var existing = await store.ListProficiencyFrameworksAsync(ctx.OrgId, ct);
        if (existing.Count > 0) return;
        var now = clock.UtcNow;
        var framework = new ProficiencyFramework
        {
            FrameworkId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = "STANDARD", Name = "Standard Proficiency Framework",
            Description = "Default 5-level dental laboratory competency scale; administrators may edit or add frameworks.",
            IsDefault = true, IsActive = true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddProficiencyFrameworkAsync(framework, ct);
        var defaults = new (string Code, string Name, string Desc, string Criteria)[]
        {
            ("L1", "Awareness", "Understands concepts; performs only under direct supervision.", "Recognizes terminology and safety rules; supervised observation only."),
            ("L2", "Basic", "Performs routine tasks with guidance and review.", "Completes simple tasks independently; work checked by a qualified technician."),
            ("L3", "Intermediate", "Performs standard work independently.", "Consistent quality on standard cases; documented practical assessment."),
            ("L4", "Advanced", "Handles complex or advanced cases independently.", "Complex case proficiency; evidence of quality outcomes and independent decisions."),
            ("L5", "Expert", "Recognized expert; can mentor and calibrate others.", "Sustained advanced outcomes; mentors others and calibrates quality criteria.")
        };
        for (var i = 0; i < defaults.Length; i++)
        {
            var d = defaults[i];
            await store.AddProficiencyLevelAsync(new ProficiencyLevel
            {
                LevelId = Guid.NewGuid(), OrgId = ctx.OrgId, FrameworkId = framework.FrameworkId,
                Code = d.Code, Name = d.Name, Description = d.Desc, Ordinal = i + 1,
                AssessmentCriteria = d.Criteria, IsActive = true
            }, ct);
        }
        await store.SaveChangesAsync(ct);
    }

    public async Task<Result<IReadOnlyList<ProficiencyFrameworkView>>> ListFrameworksAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<ProficiencyFrameworkView>>.Fail(read.Error);
        await EnsureDefaultFrameworkAsync(ctx, ct);
        var frameworks = await store.ListProficiencyFrameworksAsync(ctx.OrgId, ct);
        var levels = await store.ListProficiencyLevelsAsync(ctx.OrgId, null, ct);
        var byFw = levels.GroupBy(l => l.FrameworkId).ToDictionary(g => g.Key, g => g.ToList());
        return Result<IReadOnlyList<ProficiencyFrameworkView>>.Ok(frameworks.Select(f =>
            new ProficiencyFrameworkView(f.FrameworkId, f.Code, f.Name, f.Description, f.IsDefault, f.IsActive,
                (byFw.GetValueOrDefault(f.FrameworkId) ?? []).OrderBy(l => l.Ordinal).Select(ToLevelView).ToList(),
                RowVersionCodec.ToToken(f.RowVersion) ?? string.Empty)).ToList());
    }

    private static ProficiencyLevelView ToLevelView(ProficiencyLevel l) => new(
        l.LevelId, l.FrameworkId, l.Code, l.Name, l.Description, l.Ordinal, l.AssessmentCriteria,
        l.IsActive, RowVersionCodec.ToToken(l.RowVersion) ?? string.Empty);

    public async Task<Result<ProficiencyFrameworkView>> CreateFrameworkAsync(
        MembershipContext ctx, ProficiencyFrameworkInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<ProficiencyFrameworkView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ProficiencyFrameworkView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 1 or > 64 || name.Length is < 1 or > 150)
            return Result<ProficiencyFrameworkView>.Fail(Errors.Validation("Framework code and name are required."));
        var existing = await store.ListProficiencyFrameworksAsync(ctx.OrgId, ct);
        if (existing.Any(f => string.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<ProficiencyFrameworkView>.Fail(Errors.Conflict("A proficiency framework with this code already exists."));
        var levelsInput = input.Levels is { Count: > 0 } ? input.Levels : DefaultLevelsInput();
        var levelError = ValidateLevels(levelsInput);
        if (levelError is not null) return Result<ProficiencyFrameworkView>.Fail(levelError);
        var now = clock.UtcNow;
        var makeDefault = input.IsDefault ?? existing.Count == 0;
        if (makeDefault)
            foreach (var f in existing.Where(f => f.IsDefault))
            {
                f.IsDefault = false;
                f.UpdatedAtUtc = now;
                await store.UpdateProficiencyFrameworkAsync(f, ct);
            }
        var framework = new ProficiencyFramework
        {
            FrameworkId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = WorkforceSupport.BlankToNull(input.Description), IsDefault = makeDefault,
            IsActive = input.IsActive ?? true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddProficiencyFrameworkAsync(framework, ct);
        foreach (var l in levelsInput.OrderBy(l => l.Ordinal))
            await store.AddProficiencyLevelAsync(new ProficiencyLevel
            {
                LevelId = Guid.NewGuid(), OrgId = ctx.OrgId, FrameworkId = framework.FrameworkId,
                Code = l.Code.Trim().ToUpperInvariant(), Name = l.Name.Trim(),
                Description = WorkforceSupport.BlankToNull(l.Description), Ordinal = l.Ordinal,
                AssessmentCriteria = WorkforceSupport.BlankToNull(l.AssessmentCriteria),
                IsActive = l.IsActive ?? true
            }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.framework.created",
            "proficiency-framework", framework.FrameworkId, "success", code, ct);
        var all = await ListFrameworksAsync(ctx, ct);
        return Result<ProficiencyFrameworkView>.Ok(all.Value!.Single(f => f.FrameworkId == framework.FrameworkId));
    }

    public async Task<Result<ProficiencyFrameworkView>> UpdateFrameworkAsync(
        MembershipContext ctx, Guid frameworkId, ProficiencyFrameworkInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<ProficiencyFrameworkView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ProficiencyFrameworkView>.Fail(writable.Error);
        var framework = await store.GetProficiencyFrameworkAsync(ctx.OrgId, frameworkId, ct);
        if (framework is null) return Result<ProficiencyFrameworkView>.Fail(Errors.NotFound("proficiency-framework", frameworkId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, framework.RowVersion))
            return Result<ProficiencyFrameworkView>.Fail(Errors.Conflict("Framework changed concurrently; reload and retry."));
        var code = (input.Code ?? framework.Code).Trim().ToUpperInvariant();
        var name = (input.Name ?? framework.Name).Trim();
        if (code.Length is < 1 or > 64 || name.Length is < 1 or > 150)
            return Result<ProficiencyFrameworkView>.Fail(Errors.Validation("Framework code and name are required."));
        var frameworks = await store.ListProficiencyFrameworksAsync(ctx.OrgId, ct);
        if (frameworks.Any(f => f.FrameworkId != frameworkId && string.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result<ProficiencyFrameworkView>.Fail(Errors.Conflict("A proficiency framework with this code already exists."));
        if (input.Levels is { Count: > 0 })
        {
            var err = ValidateLevels(input.Levels);
            if (err is not null) return Result<ProficiencyFrameworkView>.Fail(err);
            var existingLevels = await store.ListProficiencyLevelsAsync(ctx.OrgId, frameworkId, ct);
            // Levels are referenced by ordinal, not id. Update matching ordinals and
            // append/disable extra rows without deleting historical configuration.
            var byOrdinal = existingLevels.ToDictionary(l => l.Ordinal);
            foreach (var l in input.Levels)
            {
                if (byOrdinal.TryGetValue(l.Ordinal, out var row))
                {
                    row.Code = l.Code.Trim().ToUpperInvariant();
                    row.Name = l.Name.Trim();
                    row.Description = WorkforceSupport.BlankToNull(l.Description);
                    row.AssessmentCriteria = WorkforceSupport.BlankToNull(l.AssessmentCriteria);
                    row.IsActive = l.IsActive ?? true;
                    await store.UpdateProficiencyLevelAsync(row, ct);
                }
                else
                {
                    await store.AddProficiencyLevelAsync(new ProficiencyLevel
                    {
                        LevelId = Guid.NewGuid(), OrgId = ctx.OrgId, FrameworkId = frameworkId,
                        Code = l.Code.Trim().ToUpperInvariant(), Name = l.Name.Trim(),
                        Description = WorkforceSupport.BlankToNull(l.Description), Ordinal = l.Ordinal,
                        AssessmentCriteria = WorkforceSupport.BlankToNull(l.AssessmentCriteria),
                        IsActive = l.IsActive ?? true
                    }, ct);
                }
            }
            foreach (var stale in existingLevels.Where(l => input.Levels.All(i => i.Ordinal != l.Ordinal)))
            {
                // Disable removed levels rather than deleting (history keeps ordinal meaning).
                stale.IsActive = false;
                await store.UpdateProficiencyLevelAsync(stale, ct);
            }
        }
        var now = clock.UtcNow;
        if (input.IsDefault == true && !framework.IsDefault)
        {
            foreach (var f in frameworks.Where(f => f.FrameworkId != frameworkId && f.IsDefault))
            {
                f.IsDefault = false;
                f.UpdatedAtUtc = now;
                await store.UpdateProficiencyFrameworkAsync(f, ct);
            }
            framework.IsDefault = true;
        }
        if (input.IsDefault == false) framework.IsDefault = false;
        framework.Code = code;
        framework.Name = name;
        framework.Description = WorkforceSupport.BlankToNull(input.Description) ?? framework.Description;
        framework.IsActive = input.IsActive ?? framework.IsActive;
        framework.UpdatedAtUtc = now;
        await store.UpdateProficiencyFrameworkAsync(framework, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.framework.updated",
            "proficiency-framework", frameworkId, "success", code, ct);
        var all = await ListFrameworksAsync(ctx, ct);
        return Result<ProficiencyFrameworkView>.Ok(all.Value!.Single(f => f.FrameworkId == frameworkId));
    }

    private static IReadOnlyList<ProficiencyLevelInput> DefaultLevelsInput() =>
    [
        new("L1", "Awareness", "Supervised awareness", 1, "Recognizes concepts and safety rules.", true),
        new("L2", "Basic", "Guided routine work", 2, "Performs routine tasks with review.", true),
        new("L3", "Intermediate", "Independent standard work", 3, "Consistent standard quality verified by assessment.", true),
        new("L4", "Advanced", "Complex work", 4, "Handles complex cases with evidence.", true),
        new("L5", "Expert", "Mentor/expert", 5, "Sustained advanced outcomes and mentoring.", true)
    ];

    private static Error? ValidateLevels(IReadOnlyList<ProficiencyLevelInput> levels)
    {
        if (levels.Count is < 1 or > 10) return Errors.Validation("A framework requires 1-10 proficiency levels.");
        if (levels.GroupBy(l => l.Ordinal).Any(g => g.Count() > 1))
            return Errors.Validation("Proficiency level ordinals must be unique.");
        if (levels.GroupBy(l => (l.Code ?? string.Empty).Trim().ToUpperInvariant()).Any(g => g.Count() > 1))
            return Errors.Validation("Proficiency level codes must be unique.");
        if (levels.Any(l => l.Ordinal is < 1 or > 20))
            return Errors.Validation("Proficiency level ordinals must be 1-20.");
        if (levels.Any(l => string.IsNullOrWhiteSpace(l.Code) || string.IsNullOrWhiteSpace(l.Name)
            || l.Code.Trim().Length > 32 || l.Name.Trim().Length > 100))
            return Errors.Validation("Each proficiency level needs a code (max 32) and name (max 100).");
        return null;
    }

    // ---------------------------------------------------------------------
    // Qualification requirements
    // ---------------------------------------------------------------------
    public async Task<Result<IReadOnlyList<QualificationRequirementView>>> ListRequirementsAsync(
        MembershipContext ctx, bool? activeOnly = null, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<IReadOnlyList<QualificationRequirementView>>.Fail(read.Error);
        var bundles = await store.ListRequirementsAsync(ctx.OrgId, activeOnly == true, ct);
        var views = new List<QualificationRequirementView>();
        foreach (var b in bundles) views.Add(await ToRequirementViewAsync(ctx.OrgId, b, ct));
        return Result<IReadOnlyList<QualificationRequirementView>>.Ok(views);
    }

    public async Task<Result<QualificationRequirementView>> GetRequirementAsync(
        MembershipContext ctx, Guid requirementId, CancellationToken ct = default)
    {
        var read = RequireRead(ctx);
        if (read.IsFailure) return Result<QualificationRequirementView>.Fail(read.Error);
        var bundle = await store.GetRequirementAsync(ctx.OrgId, requirementId, ct);
        if (bundle is null) return Result<QualificationRequirementView>.Fail(Errors.NotFound("qualification-requirement", requirementId.ToString()));
        return Result<QualificationRequirementView>.Ok(await ToRequirementViewAsync(ctx.OrgId, bundle, ct));
    }

    private async Task<QualificationRequirementView> ToRequirementViewAsync(
        Guid orgId, WorkforceRequirementBundle b, CancellationToken ct)
    {
        var r = b.Requirement;
        var skills = (await store.ListSkillsAsync(orgId, ct)).ToDictionary(s => s.SkillId, s => s.Name);
        var workcells = (await store.ListWorkcellsAsync(orgId, ct)).ToDictionary(w => w.WorkcellId, w => w.Name);
        var certTypes = (await store.ListCertificationTypesAsync(orgId, false, ct)).ToDictionary(t => t.CertificationTypeId, t => t.Name);
        string? eqName = null;
        if (r.EquipmentId is { } eid)
        {
            var eq = await equipmentStore.GetAsync(eid, ct);
            eqName = eq is not null && eq.OrgId == orgId ? eq.Name : null;
        }
        return new QualificationRequirementView(
            r.RequirementId, r.Name, r.OperationKey, r.OperationName, r.WorkcellId,
            r.WorkcellId is { } wid ? workcells.GetValueOrDefault(wid) : null,
            r.EquipmentId, eqName, r.ProductCategory, r.Mode, r.MinLevelOrdinal, r.RequireVerified,
            r.RequireCurrentCertification, r.RequiredCertificationTypeId,
            r.RequiredCertificationTypeId is { } tid ? certTypes.GetValueOrDefault(tid) : null,
            r.RequireEquipmentAuthorization, r.RequireWorkcenterAssignment, r.IsActive, r.Notes,
            b.Skills.OrderBy(s => s.SkillId).Select(s => new QualificationRequirementSkillView(
                s.SkillId, skills.GetValueOrDefault(s.SkillId, "?"), s.MinLevelOrdinal, s.RequireVerified)).ToList(),
            WorkforceSupport.Iso(r.CreatedAtUtc), WorkforceSupport.Iso(r.UpdatedAtUtc),
            RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty);
    }

    private async Task<string?> ResolveEquipmentNameAsync(Guid orgId, Guid equipmentId, CancellationToken ct)
    {
        var eq = await equipmentStore.GetAsync(equipmentId, ct);
        return eq is not null && eq.OrgId == orgId ? eq.Name : null;
    }

    private async Task<Result<(List<QualificationRequirementSkill> Skills, QualificationRequirement Requirement)>> ValidateRequirementAsync(
        MembershipContext ctx, QualificationRequirementInput input, Guid? existingId, CancellationToken ct)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 150)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Requirement name is required (2-150 characters)."));
        var mode = (input.Mode ?? string.Empty).Trim();
        if (!QualificationRequirementModes.IsKnown(mode))
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Requirement mode must be All or Any."));
        var opKey = WorkforceSupport.BlankToNull(input.OperationKey);
        var opName = WorkforceSupport.BlankToNull(input.OperationName);
        if (opKey is { Length: > 100 } || opName is { Length: > 150 })
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Operation key/name is too long."));
        if (opKey is null && opName is null && input.WorkcellId is null && input.EquipmentId is null)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("A requirement needs at least an operation key/name, workcell or equipment target."));
        if (input.WorkcellId is { } wid)
        {
            var cells = await store.ListWorkcellsAsync(ctx.OrgId, ct);
            if (cells.All(w => w.WorkcellId != wid))
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.NotFound("workcell", wid.ToString()));
        }
        if (input.EquipmentId is { } eqId)
        {
            var eq = await equipmentStore.GetAsync(eqId, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.NotFound("equipment", eqId.ToString()));
        }
        if (input.RequireVerified == false)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Operation eligibility always requires verified competency; RequireVerified cannot be false."));
        if (input.MinLevelOrdinal is { } ml && ml is < 1 or > 20)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Minimum level ordinal must be 1-20."));
        if (input.RequireCurrentCertification == true && input.RequiredCertificationTypeId is null)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("Current certification enforcement needs a required certification type."));
        if (input.RequiredCertificationTypeId is { } ctid)
        {
            var certType = await store.GetCertificationTypeAsync(ctx.OrgId, ctid, ct);
            if (certType is null)
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.NotFound("certification-type", ctid.ToString()));
        }
        var skillIds = (await store.ListSkillsAsync(ctx.OrgId, ct)).Select(s => s.SkillId).ToHashSet();
        var skillRows = new List<QualificationRequirementSkill>();
        var requestId = existingId ?? Guid.NewGuid();
        foreach (var s in input.Skills ?? [])
        {
            if (!skillIds.Contains(s.SkillId))
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.NotFound("skill", s.SkillId.ToString()));
            if (s.MinLevelOrdinal is { } lv && lv is < 1 or > 20)
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.Validation("Skill minimum level must be 1-20."));
            if (s.RequireVerified == false)
                return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                    Errors.Validation("Skill rows require verified competency."));
            if (skillRows.Any(x => x.SkillId == s.SkillId)) continue;
            skillRows.Add(new QualificationRequirementSkill
            {
                RequirementId = requestId, OrgId = ctx.OrgId, SkillId = s.SkillId,
                MinLevelOrdinal = s.MinLevelOrdinal ?? input.MinLevelOrdinal ?? 1, RequireVerified = true
            });
        }
        if (skillRows.Count == 0 && input.RequireCurrentCertification != true && input.RequireEquipmentAuthorization != true)
            return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Fail(
                Errors.Validation("A requirement needs at least one skill, certification or equipment check."));
        var now = clock.UtcNow;
        var row = new QualificationRequirement
        {
            RequirementId = requestId, OrgId = ctx.OrgId, Name = name, OperationKey = opKey,
            OperationName = opName, WorkcellId = input.WorkcellId, EquipmentId = input.EquipmentId,
            ProductCategory = WorkforceSupport.BlankToNull(input.ProductCategory),
            Mode = mode, MinLevelOrdinal = input.MinLevelOrdinal,
            RequireVerified = true, RequireCurrentCertification = input.RequireCurrentCertification ?? false,
            RequiredCertificationTypeId = input.RequiredCertificationTypeId,
            RequireEquipmentAuthorization = input.RequireEquipmentAuthorization ?? false,
            RequireWorkcenterAssignment = input.RequireWorkcenterAssignment ?? input.WorkcellId.HasValue,
            IsActive = input.IsActive ?? true, Notes = WorkforceSupport.BlankToNull(input.Notes),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        return Result<(List<QualificationRequirementSkill>, QualificationRequirement)>.Ok((skillRows, row));
    }

    public async Task<Result<QualificationRequirementView>> CreateRequirementAsync(
        MembershipContext ctx, QualificationRequirementInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<QualificationRequirementView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualificationRequirementView>.Fail(writable.Error);
        var validated = await ValidateRequirementAsync(ctx, input, null, ct);
        if (validated.IsFailure) return Result<QualificationRequirementView>.Fail(validated.Error);
        var (skills, row) = validated.Value;
        await store.AddRequirementAsync(row, skills, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.requirement.created",
            "qualification-requirement", row.RequirementId, "success", row.Name, ct);
        return await GetRequirementAsync(ctx, row.RequirementId, ct);
    }

    public async Task<Result<QualificationRequirementView>> UpdateRequirementAsync(
        MembershipContext ctx, Guid requirementId, QualificationRequirementInput input, CancellationToken ct = default)
    {
        var manage = RequireSkillsManage(ctx);
        if (manage.IsFailure) return Result<QualificationRequirementView>.Fail(manage.Error);
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualificationRequirementView>.Fail(writable.Error);
        var loaded = await store.GetRequirementAsync(ctx.OrgId, requirementId, ct);
        if (loaded is null) return Result<QualificationRequirementView>.Fail(Errors.NotFound("qualification-requirement", requirementId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, loaded.Requirement.RowVersion))
            return Result<QualificationRequirementView>.Fail(Errors.Conflict("Requirement changed concurrently; reload and retry."));
        var validated = await ValidateRequirementAsync(ctx, input, requirementId, ct);
        if (validated.IsFailure) return Result<QualificationRequirementView>.Fail(validated.Error);
        var (skills, updated) = validated.Value;
        var row = loaded.Requirement;
        row.Name = updated.Name;
        row.OperationKey = updated.OperationKey;
        row.OperationName = updated.OperationName;
        row.WorkcellId = updated.WorkcellId;
        row.EquipmentId = updated.EquipmentId;
        row.ProductCategory = updated.ProductCategory;
        row.Mode = updated.Mode;
        row.MinLevelOrdinal = updated.MinLevelOrdinal;
        row.RequireVerified = true;
        row.RequireCurrentCertification = updated.RequireCurrentCertification;
        row.RequiredCertificationTypeId = updated.RequiredCertificationTypeId;
        row.RequireEquipmentAuthorization = updated.RequireEquipmentAuthorization;
        row.RequireWorkcenterAssignment = updated.RequireWorkcenterAssignment;
        row.IsActive = updated.IsActive;
        row.Notes = updated.Notes;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRequirementAsync(row, skills, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<QualificationRequirementView>.Fail(Errors.Conflict("Requirement changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.requirement.updated",
            "qualification-requirement", requirementId, "success", row.Name, ct);
        return await GetRequirementAsync(ctx, requirementId, ct);
    }
}
