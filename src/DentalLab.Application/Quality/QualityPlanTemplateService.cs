// Module 07: typed inspection templates with immutable published versions.
// Draft schema validation is server-authoritative; published versions are
// never edited in place (changes create a new version).

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanTemplateService(
    IAdvancedQualityStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    public Result<ValidateTemplateSchemaResponse> ValidateSchema(QualityTemplateSchema? schema)
    {
        var parsed = QualityTemplateSchemaValidator.ValidateAndNormalize(schema);
        return Result<ValidateTemplateSchemaResponse>.Ok(parsed.IsSuccess
            ? new ValidateTemplateSchemaResponse(true, [], parsed.Value)
            : new ValidateTemplateSchemaResponse(false, [parsed.Error.Message], null));
    }

    public async Task<Result<IReadOnlyList<InspectionTemplateView>>> ListAsync(
        MembershipContext ctx, string? query = null, string? status = null, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<InspectionTemplateView>>.Fail(Errors.Forbidden());
        var rows = await store.ListTemplatesAsync(ctx.OrgId, query, status, ct);
        var output = new List<InspectionTemplateView>();
        foreach (var row in rows)
        {
            var versions = await store.ListTemplateVersionsAsync(ctx.OrgId, row.TemplateId, ct);
            var current = versions.FirstOrDefault(v => v.TemplateVersionId == row.CurrentVersionId);
            output.Add(ToView(row, versions.Count, current is null ? null : ToVersionView(current)));
        }
        return Result<IReadOnlyList<InspectionTemplateView>>.Ok(output);
    }

    public async Task<Result<InspectionTemplateView>> GetAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<InspectionTemplateView>.Fail(Errors.Forbidden());
        var row = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (row is null) return Result<InspectionTemplateView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        var versions = await store.ListTemplateVersionsAsync(ctx.OrgId, templateId, ct);
        var current = versions.FirstOrDefault(v => v.TemplateVersionId == row.CurrentVersionId);
        return Result<InspectionTemplateView>.Ok(ToView(row, versions.Count, current is null ? null : ToVersionView(current)));
    }

    public async Task<Result<IReadOnlyList<InspectionTemplateVersionView>>> ListVersionsAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<InspectionTemplateVersionView>>.Fail(Errors.Forbidden());
        var row = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (row is null) return Result<IReadOnlyList<InspectionTemplateVersionView>>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        var versions = await store.ListTemplateVersionsAsync(ctx.OrgId, templateId, ct);
        return Result<IReadOnlyList<InspectionTemplateVersionView>>.Ok(versions.Select(ToVersionView).ToList());
    }

    public async Task<Result<InspectionTemplateView>> CreateAsync(
        MembershipContext ctx, CreateInspectionTemplateRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<InspectionTemplateView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        if (code.Length is < 2 or > 64 || !code.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.'))
            return Result<InspectionTemplateView>.Fail(Errors.Validation("Template code is required (2-64 letters, digits, _ - .)."));
        if (name.Length is < 2 or > 200)
            return Result<InspectionTemplateView>.Fail(Errors.Validation("Template name is required (2-200 characters)."));
        if (QualityPlanSupport.BlankToNull(input.Description) is { Length: > 2000 })
            return Result<InspectionTemplateView>.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (QualityPlanSupport.BlankToNull(input.Category) is { Length: > 100 })
            return Result<InspectionTemplateView>.Fail(Errors.Validation("Category is limited to 100 characters."));
        var validated = QualityTemplateSchemaValidator.ValidateAndNormalize(input.Schema);
        if (validated.IsFailure) return Result<InspectionTemplateView>.Fail(validated.Error);
        if (await store.GetTemplateByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<InspectionTemplateView>.Fail(Errors.Conflict($"An inspection template with code '{code}' already exists."));
        var now = clock.UtcNow;
        var template = new QualityInspectionTemplate
        {
            TemplateId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = QualityPlanSupport.BlankToNull(input.Description),
            Category = QualityPlanSupport.BlankToNull(input.Category),
            Status = QualityInspectionTemplateStatus.Draft, CurrentVersionNumber = 1,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new QualityInspectionTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, TemplateId = template.TemplateId,
            VersionNumber = 1, Status = QualityInspectionTemplateStatus.Draft,
            ChangeReason = QualityPlanSupport.BlankToNull(input.ChangeReason) ?? "Initial version",
            SchemaJson = QualityTemplateSchemaValidator.Serialize(validated.Value),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        template.CurrentVersionId = version.TemplateVersionId;
        await store.AddTemplateAsync(template, ct);
        await store.AddTemplateVersionAsync(version, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.created",
            "quality-inspection-template", template.TemplateId, $"code={code};version=1", ct);
        return Result<InspectionTemplateView>.Ok(ToView(template, 1, ToVersionView(version)));
    }

    public async Task<Result<InspectionTemplateView>> UpdateDraftAsync(
        MembershipContext ctx, Guid templateId, UpdateInspectionTemplateDraftRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<InspectionTemplateView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        if (template.Status is QualityInspectionTemplateStatus.Archived or QualityInspectionTemplateStatus.Withdrawn or QualityInspectionTemplateStatus.Superseded)
            return Result<InspectionTemplateView>.Fail(Errors.Conflict($"Template is {template.Status} and cannot be edited."));
        var version = template.CurrentVersionId.HasValue
            ? await store.GetTemplateVersionAsync(ctx.OrgId, template.CurrentVersionId.Value, ct) : null;
        if (version is null) return Result<InspectionTemplateView>.Fail(Errors.Conflict("Template has no editable current version."));
        if (version.Status is not (QualityInspectionTemplateStatus.Draft or QualityInspectionTemplateStatus.InReview))
            return Result<InspectionTemplateView>.Fail(Errors.Conflict(
                $"Published/approved template versions are immutable (current: {version.Status}); create a new version."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, version.RowVersion))
            return Result<InspectionTemplateView>.Fail(Errors.Conflict("Template version changed concurrently; refresh and retry."));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200) return Result<InspectionTemplateView>.Fail(Errors.Validation("Template name is required (2-200 characters)."));
        var validated = QualityTemplateSchemaValidator.ValidateAndNormalize(input.Schema);
        if (validated.IsFailure) return Result<InspectionTemplateView>.Fail(validated.Error);
        if (version.Status == QualityInspectionTemplateStatus.InReview)
            version.Status = QualityInspectionTemplateStatus.Draft; // editing during review returns to draft
        template.Name = name;
        template.Description = QualityPlanSupport.BlankToNull(input.Description);
        template.Category = QualityPlanSupport.BlankToNull(input.Category);
        template.UpdatedAtUtc = clock.UtcNow;
        if (QualityPlanSupport.BlankToNull(input.ChangeReason) is { } reason) version.ChangeReason = reason;
        version.SchemaJson = QualityTemplateSchemaValidator.Serialize(validated.Value);
        version.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateTemplateAsync(template, ct);
        await store.UpdateTemplateVersionAsync(version, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.updated",
            "quality-inspection-template", template.TemplateId, $"version={version.VersionNumber}", ct);
        return Result<InspectionTemplateView>.Ok(ToView(template, 0, ToVersionView(version)));
    }

    public async Task<Result<InspectionTemplateVersionView>> AddVersionAsync(
        MembershipContext ctx, Guid templateId, AddInspectionTemplateVersionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<InspectionTemplateVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateVersionView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateVersionView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        if (template.Status is QualityInspectionTemplateStatus.Archived or QualityInspectionTemplateStatus.Withdrawn or QualityInspectionTemplateStatus.Superseded)
            return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict($"Template is {template.Status} and cannot receive new versions."));
        var validated = QualityTemplateSchemaValidator.ValidateAndNormalize(input.Schema);
        if (validated.IsFailure) return Result<InspectionTemplateVersionView>.Fail(validated.Error);
        var versions = await store.ListTemplateVersionsAsync(ctx.OrgId, templateId, ct);
        var next = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNumber) + 1;
        var now = clock.UtcNow;
        var version = new QualityInspectionTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, TemplateId = templateId,
            VersionNumber = next, Status = QualityInspectionTemplateStatus.Draft,
            ChangeReason = QualityPlanSupport.BlankToNull(input.ChangeReason),
            SchemaJson = QualityTemplateSchemaValidator.Serialize(validated.Value),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        template.CurrentVersionId = version.TemplateVersionId;
        template.CurrentVersionNumber = next;
        template.Status = QualityInspectionTemplateStatus.Draft;
        template.UpdatedAtUtc = now;
        await store.AddTemplateVersionAsync(version, ct);
        await store.UpdateTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.version-created",
            "quality-inspection-template", templateId, $"version={next}", ct);
        return Result<InspectionTemplateVersionView>.Ok(ToVersionView(version));
    }

    public async Task<Result<InspectionTemplateVersionView>> SubmitAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<InspectionTemplateVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateVersionView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateVersionView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        var version = template.CurrentVersionId.HasValue
            ? await store.GetTemplateVersionAsync(ctx.OrgId, template.CurrentVersionId.Value, ct) : null;
        if (version is null) return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict("Template has no current version."));
        if (version.Status != QualityInspectionTemplateStatus.Draft)
            return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict($"Only a draft version can be submitted (current: {version.Status})."));
        // Re-validate stored schema before submitting.
        var parsed = QualityTemplateSchemaValidator.Parse(version.SchemaJson);
        if (parsed.IsFailure) return Result<InspectionTemplateVersionView>.Fail(parsed.Error);
        version.Status = QualityInspectionTemplateStatus.InReview;
        version.SubmittedAtUtc = clock.UtcNow;
        version.SubmittedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = clock.UtcNow;
        template.Status = QualityInspectionTemplateStatus.InReview;
        template.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateTemplateVersionAsync(version, ct);
        await store.UpdateTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.submitted",
            "quality-inspection-template", templateId, $"version={version.VersionNumber}", ct);
        return Result<InspectionTemplateVersionView>.Ok(ToVersionView(version));
    }

    public async Task<Result<InspectionTemplateVersionView>> ApproveAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.approve")) return Result<InspectionTemplateVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateVersionView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateVersionView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        var version = template.CurrentVersionId.HasValue
            ? await store.GetTemplateVersionAsync(ctx.OrgId, template.CurrentVersionId.Value, ct) : null;
        if (version is null) return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict("Template has no current version."));
        if (version.Status != QualityInspectionTemplateStatus.InReview)
            return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict($"Only an in-review version can be approved (current: {version.Status})."));
        if (ctx.MembershipId == version.CreatedByMembershipId && !ctx.IsOwner)
            return Result<InspectionTemplateVersionView>.Fail(Errors.Forbidden("Independent template approval requires an approver other than the creator."));
        version.Status = QualityInspectionTemplateStatus.Approved;
        version.ApprovedAtUtc = clock.UtcNow;
        version.ApprovedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = clock.UtcNow;
        template.Status = QualityInspectionTemplateStatus.Approved;
        template.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateTemplateVersionAsync(version, ct);
        await store.UpdateTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.approved",
            "quality-inspection-template", templateId, $"version={version.VersionNumber}", ct);
        return Result<InspectionTemplateVersionView>.Ok(ToVersionView(version));
    }

    public async Task<Result<InspectionTemplateVersionView>> PublishAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.approve")) return Result<InspectionTemplateVersionView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateVersionView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateVersionView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        var version = template.CurrentVersionId.HasValue
            ? await store.GetTemplateVersionAsync(ctx.OrgId, template.CurrentVersionId.Value, ct) : null;
        if (version is null) return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict("Template has no current version."));
        if (version.Status != QualityInspectionTemplateStatus.Approved)
            return Result<InspectionTemplateVersionView>.Fail(Errors.Conflict($"Only an approved version can be published (current: {version.Status})."));
        var versions = await store.ListTemplateVersionsAsync(ctx.OrgId, templateId, ct);
        var now = clock.UtcNow;
        foreach (var old in versions.Where(v => v.TemplateVersionId != version.TemplateVersionId
                     && v.Status == QualityInspectionTemplateStatus.Published))
        {
            old.Status = QualityInspectionTemplateStatus.Superseded;
            old.SupersededAtUtc = now;
            old.SupersededByVersionId = version.TemplateVersionId;
            old.UpdatedAtUtc = now;
            await store.UpdateTemplateVersionAsync(old, ct);
        }
        version.Status = QualityInspectionTemplateStatus.Published;
        version.PublishedAtUtc = now;
        version.PublishedByMembershipId = ctx.MembershipId;
        version.UpdatedAtUtc = now;
        template.Status = QualityInspectionTemplateStatus.Published;
        template.CurrentVersionId = version.TemplateVersionId;
        template.CurrentVersionNumber = version.VersionNumber;
        template.UpdatedAtUtc = now;
        await store.UpdateTemplateVersionAsync(version, ct);
        await store.UpdateTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.published",
            "quality-inspection-template", templateId, $"version={version.VersionNumber}", ct);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
            NotificationEvents.QualityPlanPublished, "quality-inspection-template", templateId, null,
            ctx.MembershipId, $"v{version.VersionNumber}", ct, uow);
        return Result<InspectionTemplateVersionView>.Ok(ToVersionView(version));
    }

    public async Task<Result<InspectionTemplateView>> ArchiveAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.plans.manage")) return Result<InspectionTemplateView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InspectionTemplateView>.Fail(writable.Error);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null) return Result<InspectionTemplateView>.Fail(Errors.NotFound("quality-plan-template", templateId.ToString()));
        if (template.Status == QualityInspectionTemplateStatus.Archived)
            return Result<InspectionTemplateView>.Ok(ToView(template, 0, null));
        if (template.CurrentVersionId.HasValue)
        {
            var current = await store.GetTemplateVersionAsync(ctx.OrgId, template.CurrentVersionId.Value, ct);
            if (current is not null && current.Status == QualityInspectionTemplateStatus.Published)
            {
                current.Status = QualityInspectionTemplateStatus.Archived;
                current.UpdatedAtUtc = clock.UtcNow;
                await store.UpdateTemplateVersionAsync(current, ct);
            }
        }
        template.Status = QualityInspectionTemplateStatus.Archived;
        template.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-template.archived",
            "quality-inspection-template", templateId, null, ct);
        return Result<InspectionTemplateView>.Ok(ToView(template, 0, null));
    }

    internal static QualityTemplateSchema ParseSchema(QualityInspectionTemplateVersion version)
    {
        var parsed = QualityTemplateSchemaValidator.Parse(version.SchemaJson);
        return parsed.IsSuccess ? parsed.Value
            : new QualityTemplateSchema([new QualityTemplateSection("invalid", "Invalid schema", null, 0, [])]);
    }

    internal static InspectionTemplateVersionView ToVersionView(QualityInspectionTemplateVersion v) => new(
        v.TemplateVersionId, v.TemplateId, v.VersionNumber, v.Status.ToString(), v.ChangeReason,
        ParseSchema(v), v.CreatedByMembershipId, v.CreatedAtUtc, v.SubmittedAtUtc, v.SubmittedByMembershipId,
        v.ApprovedAtUtc, v.ApprovedByMembershipId, v.PublishedAtUtc, v.PublishedByMembershipId,
        v.SupersededAtUtc, v.SupersededByVersionId, v.UpdatedAtUtc,
        RowVersionCodec.ToToken(v.RowVersion) ?? string.Empty);

    internal static InspectionTemplateView ToView(
        QualityInspectionTemplate t, int versionCount, InspectionTemplateVersionView? current) => new(
        t.TemplateId, t.Code, t.Name, t.Description, t.Category, t.Status.ToString(), t.CurrentVersionId,
        t.CurrentVersionNumber, versionCount, t.CreatedByMembershipId, t.CreatedAtUtc, t.UpdatedAtUtc,
        RowVersionCodec.ToToken(t.RowVersion) ?? string.Empty, current);
}
