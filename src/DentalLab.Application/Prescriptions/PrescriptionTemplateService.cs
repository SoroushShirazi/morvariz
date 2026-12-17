// Module 03: prescription template lifecycle — create/draft/validate/preview/
// publish/archive/duplicate/versions/compare + clinic discovery. Published
// versions are immutable; new edits create a new draft version.

using System.Data;
using System.Text.RegularExpressions;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Prescriptions.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public sealed partial class PrescriptionTemplateService(
    IPrescriptionStore store,
    PrescriptionLookupService lookups,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{2,39}$")]
    private static partial Regex TemplateCodeRegex();

    private async Task<Result<Organization>> EnsureManageAsync(
        MembershipContext ctx, Guid orgId, bool write, CancellationToken ct)
    {
        if (ctx.OrgId != orgId) return Result<Organization>.Fail(Errors.Forbidden());
        if (!ctx.Has("catalog.manage"))
            return Result<Organization>.Fail(Errors.Forbidden("Template administration requires catalog.manage."));
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<Organization>.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (write && org.Status != OrgStatus.Active)
            return Result<Organization>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        return Result<Organization>.Ok(org);
    }

    private static void Hydrate(PrescriptionTemplateSchema schema)
    {
        if (string.IsNullOrWhiteSpace(schema.DefaultLanguage)) schema.DefaultLanguage = "fa";
        if (schema.SupportedLanguages is null || schema.SupportedLanguages.Count == 0)
            schema.SupportedLanguages = [schema.DefaultLanguage];
        schema.SupportedLanguages = schema.SupportedLanguages
            .Select(l => (l ?? string.Empty).Trim().ToLowerInvariant()).ToList();
        if (string.IsNullOrWhiteSpace(schema.Name) && schema.NameTranslations.TryGetValue(schema.DefaultLanguage, out var defName))
            schema.Name = defName.Trim();
        if (string.IsNullOrWhiteSpace(schema.Description) && schema.DescriptionTranslations.TryGetValue(schema.DefaultLanguage, out var defDesc))
            schema.Description = defDesc.Trim();
        if (!string.IsNullOrWhiteSpace(schema.Name) && !schema.NameTranslations.ContainsKey(schema.DefaultLanguage))
            schema.NameTranslations[schema.DefaultLanguage] = schema.Name.Trim();
        if (!string.IsNullOrWhiteSpace(schema.Description) && !schema.DescriptionTranslations.ContainsKey(schema.DefaultLanguage))
            schema.DescriptionTranslations[schema.DefaultLanguage] = schema.Description.Trim();
    }

    private static string Localized(Dictionary<string, string>? map, string lang, string? fallback = null) =>
        PrescriptionValueValidator.Localized(map, lang, fallback) ?? fallback ?? string.Empty;

    private static string SchemaName(PrescriptionTemplateSchema s, string lang) =>
        Localized(s.NameTranslations, lang, s.Name);

    private static string SchemaDescription(PrescriptionTemplateSchema s, string lang) =>
        Localized(s.DescriptionTranslations, lang, s.Description);

    private static int FieldCount(PrescriptionTemplateSchema s) =>
        s.Sections.Sum(x => x.Fields?.Count ?? 0);

    private async Task<Result<PrescriptionTemplateSchema>> ReadSchemaAsync(
        PrescriptionTemplateVersion version, CancellationToken ct)
    {
        _ = ct;
        if (PrescriptionJson.TryDeserialize<PrescriptionTemplateSchema>(version.SchemaJson, out var schema, out var error)
            && schema is not null)
            return Result<PrescriptionTemplateSchema>.Ok(schema);
        return Result<PrescriptionTemplateSchema>.Fail(Errors.Conflict(
            $"Stored template schema is unreadable: {error}"));
    }

    private static PrescriptionTemplateVersionSummary ToVersionSummary(
        PrescriptionTemplateVersion v, PrescriptionTemplateSchema? schema)
    {
        var count = schema is null ? 0 : FieldCount(schema);
        return new PrescriptionTemplateVersionSummary(
            v.VersionId, v.VersionNumber, v.Status, v.SchemaHash, v.VersionNotes,
            v.PublishedByMembershipId, v.PublishedAtUtc, v.CreatedAtUtc, v.UpdatedAtUtc,
            schema?.Sections.Count ?? 0, count);
    }

    private static PrescriptionTemplateVersionDetail ToVersionDetail(
        PrescriptionTemplate template, PrescriptionTemplateVersion v, PrescriptionTemplateSchema schema) =>
        new(v.VersionId, template.TemplateId, template.OrgId, template.Code, v.VersionNumber,
            v.Status, schema, v.SchemaHash, v.VersionNotes, v.PublishedByMembershipId,
            v.PublishedAtUtc, v.CreatedAtUtc, v.UpdatedAtUtc);

    private static PrescriptionTemplateSummary ToSummary(
        PrescriptionTemplate t, IReadOnlyList<PrescriptionTemplateVersion> versions,
        IReadOnlyDictionary<Guid, PrescriptionTemplateSchema> schemas)
    {
        var published = t.CurrentPublishedVersionId.HasValue
            ? versions.FirstOrDefault(v => v.VersionId == t.CurrentPublishedVersionId.Value)
            : null;
        var draft = t.DraftVersionId.HasValue
            ? versions.FirstOrDefault(v => v.VersionId == t.DraftVersionId.Value)
            : versions.FirstOrDefault(v => v.Status == PrescriptionVersionStatuses.Draft);
        var publishedSchema = published is not null && schemas.TryGetValue(published.VersionId, out var ps) ? ps : null;
        var draftSchema = draft is not null && schemas.TryGetValue(draft.VersionId, out var ds) ? ds : null;
        var schemaForCounts = draftSchema ?? publishedSchema;
        return new PrescriptionTemplateSummary(
            t.TemplateId, t.OrgId, t.Code, t.Name, t.Description, t.ProductCategory,
            t.DefaultLanguage, t.SupportedLanguagesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            t.Status, t.CurrentPublishedVersionId, published?.VersionNumber,
            t.DraftVersionId, draft?.VersionNumber,
            schemaForCounts?.Sections.Count ?? 0, schemaForCounts is null ? 0 : FieldCount(schemaForCounts),
            t.CreatedAtUtc, t.UpdatedAtUtc, t.ArchivedAtUtc);
    }

    private async Task<PrescriptionTemplateDetails> BuildDetailsAsync(
        PrescriptionTemplate template, CancellationToken ct)
    {
        var versions = await store.ListVersionsAsync(template.OrgId, template.TemplateId, ct);
        var schemas = new Dictionary<Guid, PrescriptionTemplateSchema>();
        foreach (var v in versions)
        {
            var schema = await ReadSchemaAsync(v, ct);
            if (schema.IsSuccess) schemas[v.VersionId] = schema.Value;
        }
        PrescriptionTemplateVersionDetail? draft = null;
        if (template.DraftVersionId.HasValue)
        {
            var dv = versions.FirstOrDefault(v => v.VersionId == template.DraftVersionId.Value);
            if (dv is not null && schemas.TryGetValue(dv.VersionId, out var ds)) draft = ToVersionDetail(template, dv, ds);
        }
        PrescriptionTemplateVersionDetail? published = null;
        if (template.CurrentPublishedVersionId.HasValue)
        {
            var pv = versions.FirstOrDefault(v => v.VersionId == template.CurrentPublishedVersionId.Value);
            if (pv is not null && schemas.TryGetValue(pv.VersionId, out var ps)) published = ToVersionDetail(template, pv, ps);
        }
        return new PrescriptionTemplateDetails(ToSummary(template, versions, schemas), draft, published);
    }

    public async Task<Result<PrescriptionTemplatePage>> ListTemplatesAsync(
        MembershipContext ctx, Guid orgId, string? status, string? category, string? search,
        int page, int pageSize, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplatePage>.Fail(gate.Error!);
        if (!string.IsNullOrWhiteSpace(status) && !PrescriptionTemplateStatuses.IsKnown(status))
            return Result<PrescriptionTemplatePage>.Fail(Errors.Validation("Unknown template status."));
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 50 : pageSize, 1, 100);
        var result = await store.ListTemplatesAsync(orgId,
            string.IsNullOrWhiteSpace(status) ? null : status.Trim(),
            string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), page, pageSize, ct);
        var ids = result.Items.Select(t => t.TemplateId).ToList();
        var versions = await store.ListVersionsByTemplateIdsAsync(orgId, ids, ct);
        var byTemplate = versions.GroupBy(v => v.TemplateId).ToDictionary(g => g.Key, g => g.ToList());
        var schemas = new Dictionary<Guid, PrescriptionTemplateSchema>();
        foreach (var v in versions)
        {
            var d = await ReadSchemaAsync(v, ct);
            if (d.IsSuccess) schemas[v.VersionId] = d.Value;
        }
        var items = result.Items.Select(t => ToSummary(t,
            byTemplate.TryGetValue(t.TemplateId, out var list) ? list : [],
            schemas)).ToList();
        return Result<PrescriptionTemplatePage>.Ok(new PrescriptionTemplatePage(items, result.Total, page, pageSize));
    }

    public async Task<Result<PrescriptionTemplateDetails>> GetTemplateAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    public async Task<Result<PrescriptionTemplateDetails>> CreateTemplateAsync(
        MembershipContext ctx, Guid orgId, PrescriptionTemplateCreateInput input, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!TemplateCodeRegex().IsMatch(code))
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(
                "Template code must match ^[A-Z0-9][A-Z0-9_-]{2,39}$."));
        if (await store.GetTemplateByCodeAsync(orgId, code, ct) is not null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("A template with this code already exists."));
        var schema = input.Schema ?? new PrescriptionTemplateSchema();
        Hydrate(schema);
        var validation = PrescriptionSchemaValidator.Validate(schema, strictForPublish: false);
        if (!validation.IsValid)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(FormatIssues(validation)));
        var now = clock.UtcNow;
        var template = new PrescriptionTemplate
        {
            TemplateId = Guid.NewGuid(), OrgId = orgId, Code = code,
            Name = SchemaName(schema, schema.DefaultLanguage), Description = SchemaDescription(schema, schema.DefaultLanguage),
            ProductCategory = schema.ProductCategory.Trim(), DefaultLanguage = schema.DefaultLanguage,
            SupportedLanguagesCsv = string.Join(',', schema.SupportedLanguages),
            Status = PrescriptionTemplateStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new PrescriptionTemplateVersion
        {
            VersionId = Guid.NewGuid(), OrgId = orgId, TemplateId = template.TemplateId,
            VersionNumber = 1, Status = PrescriptionVersionStatuses.Draft,
            SchemaJson = PrescriptionJson.Serialize(schema),
            SchemaHash = PrescriptionJson.Sha256Hex(PrescriptionJson.Serialize(schema)),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        template.DraftVersionId = version.VersionId;
        await store.AddTemplateAsync(template, ct);
        await store.AddVersionAsync(version, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.template-created", "prescription-template", template.TemplateId.ToString(),
            "success", detail: $"{template.Code} v1", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Template code already exists.")); }
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    public async Task<Result<PrescriptionTemplateDetails>> UpdateDraftAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, PrescriptionTemplateDraftInput input,
        CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        if (template.Status == PrescriptionTemplateStatuses.Archived)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Archived templates cannot be edited."));
        var schema = input.Schema ?? new PrescriptionTemplateSchema();
        Hydrate(schema);
        var validation = PrescriptionSchemaValidator.Validate(schema, strictForPublish: false);
        if (!validation.IsValid)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(FormatIssues(validation)));
        var now = clock.UtcNow;
        var json = PrescriptionJson.Serialize(schema);
        PrescriptionTemplateVersion? draft = null;
        if (template.DraftVersionId.HasValue)
            draft = await store.GetVersionAsync(orgId, template.DraftVersionId.Value, ct);
        if (draft is not null && draft.Status == PrescriptionVersionStatuses.Draft)
        {
            draft.SchemaJson = json;
            draft.SchemaHash = PrescriptionJson.Sha256Hex(json);
            draft.UpdatedAtUtc = now;
            await store.UpdateVersionAsync(draft, ct);
        }
        else
        {
            var next = await store.GetMaxVersionNumberAsync(orgId, templateId, ct) + 1;
            draft = new PrescriptionTemplateVersion
            {
                VersionId = Guid.NewGuid(), OrgId = orgId, TemplateId = templateId,
                VersionNumber = next, Status = PrescriptionVersionStatuses.Draft,
                SchemaJson = json, SchemaHash = PrescriptionJson.Sha256Hex(json),
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddVersionAsync(draft, ct);
            template.DraftVersionId = draft.VersionId;
        }
        template.Name = SchemaName(schema, schema.DefaultLanguage);
        template.Description = SchemaDescription(schema, schema.DefaultLanguage);
        template.ProductCategory = schema.ProductCategory.Trim();
        template.DefaultLanguage = schema.DefaultLanguage;
        template.SupportedLanguagesCsv = string.Join(',', schema.SupportedLanguages);
        template.UpdatedAtUtc = now;
        await store.UpdateTemplateAsync(template, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.template-draft-updated", "prescription-template", templateId.ToString(),
            "success", detail: $"draft v{draft.VersionNumber}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Template version conflicted; retry.")); }
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    private async Task<(PrescriptionTemplate Template, PrescriptionTemplateVersion Version, PrescriptionTemplateSchema Schema)?> LoadDraftOrPublishedAsync(
        Guid orgId, Guid templateId, CancellationToken ct)
    {
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null) return null;
        PrescriptionTemplateVersion? version = null;
        if (template.DraftVersionId.HasValue)
            version = await store.GetVersionAsync(orgId, template.DraftVersionId.Value, ct);
        version ??= template.CurrentPublishedVersionId.HasValue
            ? await store.GetVersionAsync(orgId, template.CurrentPublishedVersionId.Value, ct)
            : null;
        if (version is null) return null;
        var schema = await ReadSchemaAsync(version, ct);
        if (schema.IsFailure) return null;
        return (template, version, schema.Value);
    }

    public async Task<Result<PrescriptionTemplateValidateView>> ValidateDraftAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateValidateView>.Fail(gate.Error!);
        var loaded = await LoadDraftOrPublishedAsync(orgId, templateId, ct);
        if (loaded is null)
            return Result<PrescriptionTemplateValidateView>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var (_, _, schema) = loaded.Value;
        var snapshot = await lookups.BuildSnapshotAsync(orgId, ct);
        var report = PrescriptionSchemaValidator.Validate(schema, strictForPublish: true, snapshot);
        var bindings = schema.Sections.SelectMany(s => s.Fields)
            .Where(f => !string.IsNullOrWhiteSpace(f.Binding)).Select(f => f.Binding!).Distinct().ToList();
        var missing = PrescriptionBindings.RequiredForPublish.Where(b => !bindings.Contains(b)).ToList();
        return Result<PrescriptionTemplateValidateView>.Ok(new PrescriptionTemplateValidateView(
            report.IsValid, report.Errors, report.Warnings, schema.Sections.Count, FieldCount(schema),
            bindings, missing));
    }

    public async Task<Result<PrescriptionTemplatePreviewView>> PreviewAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, PrescriptionTemplatePreviewInput input,
        CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplatePreviewView>.Fail(gate.Error!);
        var loaded = await LoadDraftOrPublishedAsync(orgId, templateId, ct);
        if (loaded is null)
            return Result<PrescriptionTemplatePreviewView>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var (_, version, schema) = loaded.Value;
        var report = PrescriptionSchemaValidator.Validate(schema, strictForPublish: false);
        if (!report.IsValid)
            return Result<PrescriptionTemplatePreviewView>.Ok(new PrescriptionTemplatePreviewView(
                false, version.Status == PrescriptionVersionStatuses.Draft ? "Draft" : "Published",
                version.VersionNumber, report.Errors, report.Warnings,
                new Dictionary<string, object?>(), new Dictionary<string, string>(), 0, null, 0));
        var snapshot = await lookups.BuildSnapshotAsync(orgId, ct);
        var values = input.Values ?? new Dictionary<string, System.Text.Json.JsonElement>();
        var validation = PrescriptionValueValidator.Validate(schema, values, snapshot, null, requireBindings: false);
        return Result<PrescriptionTemplatePreviewView>.Ok(new PrescriptionTemplatePreviewView(
            validation.IsValid,
            version.Status == PrescriptionVersionStatuses.Draft ? "Draft" : "Published",
            version.VersionNumber, validation.Errors, validation.Warnings,
            validation.NormalizedValues, validation.DisplayValues,
            validation.HiddenFieldCount, validation.PatientRef, validation.CaseLines.Count));
    }

    public async Task<Result<PrescriptionTemplateDetails>> PublishAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, PrescriptionTemplatePublishInput? input,
        CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        if (template.Status == PrescriptionTemplateStatuses.Archived)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Archived templates cannot be published."));
        var draft = template.DraftVersionId.HasValue
            ? await store.GetVersionAsync(orgId, template.DraftVersionId.Value, ct)
            : null;
        if (draft is null || draft.Status != PrescriptionVersionStatuses.Draft)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("There is no draft version to publish."));
        var parsed = await ReadSchemaAsync(draft, ct);
        if (parsed.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(parsed.Error!);
        var schema = parsed.Value;
        Hydrate(schema);
        var snapshot = await lookups.BuildSnapshotAsync(orgId, ct);
        var validation = PrescriptionSchemaValidator.Validate(schema, strictForPublish: true, snapshot);
        if (!validation.IsValid)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(FormatIssues(validation)));
        var notes = input?.VersionNotes?.Trim();
        if (notes is { Length: > 500 })
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation("Version notes are limited to 500 characters."));
        var now = clock.UtcNow;
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var previous = template.CurrentPublishedVersionId.HasValue
            ? await store.GetVersionAsync(orgId, template.CurrentPublishedVersionId.Value, ct)
            : null;
        if (previous is not null && previous.Status == PrescriptionVersionStatuses.Published
            && previous.VersionId != draft.VersionId)
        {
            // Persist the archive step first so the filtered unique index
            // (one Published row per template) never sees two Published rows.
            previous.Status = PrescriptionVersionStatuses.Archived;
            previous.UpdatedAtUtc = now;
            await store.UpdateVersionAsync(previous, ct);
            await uow.SaveChangesAsync(ct);
        }
        draft.SchemaJson = PrescriptionJson.Serialize(schema);
        draft.SchemaHash = PrescriptionJson.Sha256Hex(draft.SchemaJson);
        draft.Status = PrescriptionVersionStatuses.Published;
        draft.VersionNotes = notes;
        draft.PublishedByMembershipId = ctx.MembershipId;
        draft.PublishedAtUtc = now;
        draft.UpdatedAtUtc = now;
        await store.UpdateVersionAsync(draft, ct);
        template.CurrentPublishedVersionId = draft.VersionId;
        template.DraftVersionId = null;
        template.Status = PrescriptionTemplateStatuses.Published;
        template.Name = SchemaName(schema, schema.DefaultLanguage);
        template.Description = SchemaDescription(schema, schema.DefaultLanguage);
        template.ProductCategory = schema.ProductCategory.Trim();
        template.DefaultLanguage = schema.DefaultLanguage;
        template.SupportedLanguagesCsv = string.Join(',', schema.SupportedLanguages);
        template.UpdatedAtUtc = now;
        await store.UpdateTemplateAsync(template, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.template-published", "prescription-template-version", draft.VersionId.ToString(),
            "success", detail: $"{template.Code} v{draft.VersionNumber}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Template version conflicted; refresh and retry.")); }
        catch (ConcurrencyConflictException) { return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Template changed concurrently; refresh and retry.")); }
        await tx.CommitAsync(ct);
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    public async Task<Result<PrescriptionTemplateDetails>> ArchiveAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        if (template.Status == PrescriptionTemplateStatuses.Archived)
            return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
        var now = clock.UtcNow;
        template.Status = PrescriptionTemplateStatuses.Archived;
        template.ArchivedAtUtc = now;
        template.DraftVersionId = null;
        template.UpdatedAtUtc = now;
        await store.UpdateTemplateAsync(template, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.template-archived", "prescription-template", templateId.ToString(),
            "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    public async Task<Result<PrescriptionTemplateDetails>> DuplicateAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, PrescriptionTemplateDuplicateInput input,
        CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(gate.Error!);
        var source = await store.GetTemplateAsync(orgId, templateId, ct);
        if (source is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!TemplateCodeRegex().IsMatch(code))
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(
                "Template code must match ^[A-Z0-9][A-Z0-9_-]{2,39}$."));
        if (await store.GetTemplateByCodeAsync(orgId, code, ct) is not null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("A template with this code already exists."));
        var sourceVersion = source.CurrentPublishedVersionId.HasValue
            ? await store.GetVersionAsync(orgId, source.CurrentPublishedVersionId.Value, ct)
            : null;
        sourceVersion ??= source.DraftVersionId.HasValue
            ? await store.GetVersionAsync(orgId, source.DraftVersionId.Value, ct)
            : null;
        if (sourceVersion is null)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Source template has no schema version."));
        var parsed = await ReadSchemaAsync(sourceVersion, ct);
        if (parsed.IsFailure) return Result<PrescriptionTemplateDetails>.Fail(parsed.Error!);
        var schema = parsed.Value;
        if (!string.IsNullOrWhiteSpace(input.Name))
        {
            schema.Name = input.Name.Trim();
            schema.NameTranslations[schema.DefaultLanguage] = schema.Name;
            if (schema.SupportedLanguages.Count == 1) schema.NameTranslations[schema.SupportedLanguages[0]] = schema.Name;
        }
        Hydrate(schema);
        var validation = PrescriptionSchemaValidator.Validate(schema, strictForPublish: false);
        if (!validation.IsValid)
            return Result<PrescriptionTemplateDetails>.Fail(Errors.Validation(FormatIssues(validation)));
        var now = clock.UtcNow;
        var template = new PrescriptionTemplate
        {
            TemplateId = Guid.NewGuid(), OrgId = orgId, Code = code,
            Name = SchemaName(schema, schema.DefaultLanguage), Description = SchemaDescription(schema, schema.DefaultLanguage),
            ProductCategory = schema.ProductCategory.Trim(), DefaultLanguage = schema.DefaultLanguage,
            SupportedLanguagesCsv = string.Join(',', schema.SupportedLanguages),
            Status = PrescriptionTemplateStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new PrescriptionTemplateVersion
        {
            VersionId = Guid.NewGuid(), OrgId = orgId, TemplateId = template.TemplateId,
            VersionNumber = 1, Status = PrescriptionVersionStatuses.Draft,
            SchemaJson = PrescriptionJson.Serialize(schema),
            SchemaHash = PrescriptionJson.Sha256Hex(PrescriptionJson.Serialize(schema)),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now,
            VersionNotes = $"Duplicated from {source.Code} v{sourceVersion.VersionNumber}"
        };
        template.DraftVersionId = version.VersionId;
        await store.AddTemplateAsync(template, ct);
        await store.AddVersionAsync(version, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.template-duplicated", "prescription-template", template.TemplateId.ToString(),
            "success", detail: $"from {source.Code} v{sourceVersion.VersionNumber}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionTemplateDetails>.Fail(Errors.Conflict("Template code already exists.")); }
        return Result<PrescriptionTemplateDetails>.Ok(await BuildDetailsAsync(template, ct));
    }

    public async Task<Result<IReadOnlyList<PrescriptionTemplateVersionSummary>>> ListVersionsAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<PrescriptionTemplateVersionSummary>>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<IReadOnlyList<PrescriptionTemplateVersionSummary>>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var versions = await store.ListVersionsAsync(orgId, templateId, ct);
        var output = new List<PrescriptionTemplateVersionSummary>();
        foreach (var v in versions)
        {
            var parsed = await ReadSchemaAsync(v, ct);
            output.Add(ToVersionSummary(v, parsed.IsSuccess ? parsed.Value : null));
        }
        return Result<IReadOnlyList<PrescriptionTemplateVersionSummary>>.Ok(output);
    }

    public async Task<Result<PrescriptionTemplateVersionDetail>> GetVersionAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, Guid versionId, CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionTemplateVersionDetail>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null)
            return Result<PrescriptionTemplateVersionDetail>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var version = await store.GetVersionAsync(orgId, versionId, ct);
        if (version is null || version.TemplateId != templateId)
            return Result<PrescriptionTemplateVersionDetail>.Fail(Errors.NotFound("prescription-template-version", versionId.ToString()));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return Result<PrescriptionTemplateVersionDetail>.Fail(parsed.Error!);
        return Result<PrescriptionTemplateVersionDetail>.Ok(ToVersionDetail(template, version, parsed.Value));
    }

    public async Task<Result<PrescriptionVersionCompareView>> CompareVersionsAsync(
        MembershipContext ctx, Guid orgId, Guid templateId, Guid fromVersionId, Guid toVersionId,
        CancellationToken ct = default)
    {
        var gate = await EnsureManageAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionVersionCompareView>.Fail(gate.Error!);
        var from = await store.GetVersionAsync(orgId, fromVersionId, ct);
        var to = await store.GetVersionAsync(orgId, toVersionId, ct);
        if (from is null || from.TemplateId != templateId || to is null || to.TemplateId != templateId)
            return Result<PrescriptionVersionCompareView>.Fail(Errors.NotFound("prescription-template-version", fromVersionId + ":" + toVersionId));
        var fromSchema = await ReadSchemaAsync(from, ct);
        var toSchema = await ReadSchemaAsync(to, ct);
        if (fromSchema.IsFailure) return Result<PrescriptionVersionCompareView>.Fail(fromSchema.Error!);
        if (toSchema.IsFailure) return Result<PrescriptionVersionCompareView>.Fail(toSchema.Error!);
        var diff = PrescriptionSchemaDiff.Compare(fromSchema.Value, toSchema.Value, from.VersionNumber, to.VersionNumber);
        return Result<PrescriptionVersionCompareView>.Ok(new PrescriptionVersionCompareView(
            from.VersionNumber, to.VersionNumber, diff));
    }

    // ------------------------------------------------------------------
    // Clinic discovery (published active templates only)
    // ------------------------------------------------------------------

    private async Task<Result<Organization>> EnsurePortalReadAsync(
        MembershipContext ctx, bool write, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<Organization>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<Organization>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<Organization>.Fail(Errors.Forbidden("This organization is not available; contact the laboratory."));
        if (write && !ctx.Has("portal.orders.create"))
            return Result<Organization>.Fail(Errors.Forbidden("Clinic orders require portal.orders.create."));
        return Result<Organization>.Ok(org);
    }

    public async Task<Result<IReadOnlyList<PortalPrescriptionTemplateSummary>>> ListPortalTemplatesAsync(
        MembershipContext ctx, string? lang, CancellationToken ct = default)
    {
        var gate = await EnsurePortalReadAsync(ctx, false, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<PortalPrescriptionTemplateSummary>>.Fail(gate.Error!);
        var useLang = NormalizeLang(lang);
        var page = await store.ListTemplatesAsync(ctx.OrgId, PrescriptionTemplateStatuses.Published, null, null, 1, 100, ct);
        var versions = await store.ListVersionsByTemplateIdsAsync(ctx.OrgId,
            page.Items.Select(t => t.TemplateId).ToList(), ct);
        var output = new List<PortalPrescriptionTemplateSummary>();
        foreach (var t in page.Items)
        {
            var pv = versions.FirstOrDefault(v => v.VersionId == t.CurrentPublishedVersionId
                && v.Status == PrescriptionVersionStatuses.Published);
            if (pv is null) continue;
            var parsed = await ReadSchemaAsync(pv, ct);
            if (parsed.IsFailure) continue;
            var schema = parsed.Value;
            output.Add(new PortalPrescriptionTemplateSummary(
                t.TemplateId, t.Code, SchemaName(schema, useLang), SchemaDescription(schema, useLang),
                t.ProductCategory, pv.VersionId, pv.VersionNumber, schema.DefaultLanguage,
                schema.SupportedLanguages, FieldCount(schema), schema.Sections.Count,
                schema.Sections.SelectMany(s => s.Fields).Count(f => f.Type == PrescriptionFieldTypes.Attachment),
                pv.PublishedAtUtc ?? t.UpdatedAtUtc));
        }
        return Result<IReadOnlyList<PortalPrescriptionTemplateSummary>>.Ok(output);
    }

    public async Task<Result<PortalPrescriptionTemplateDetails>> GetPortalTemplateAsync(
        MembershipContext ctx, Guid templateId, string? lang, CancellationToken ct = default)
    {
        var gate = await EnsurePortalReadAsync(ctx, false, ct);
        if (gate.IsFailure) return Result<PortalPrescriptionTemplateDetails>.Fail(gate.Error!);
        var template = await store.GetTemplateAsync(ctx.OrgId, templateId, ct);
        if (template is null || template.Status != PrescriptionTemplateStatuses.Published
            || !template.CurrentPublishedVersionId.HasValue)
            return Result<PortalPrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var pv = await store.GetVersionAsync(ctx.OrgId, template.CurrentPublishedVersionId.Value, ct);
        if (pv is null || pv.Status != PrescriptionVersionStatuses.Published)
            return Result<PortalPrescriptionTemplateDetails>.Fail(Errors.NotFound("prescription-template", templateId.ToString()));
        var parsed = await ReadSchemaAsync(pv, ct);
        if (parsed.IsFailure) return Result<PortalPrescriptionTemplateDetails>.Fail(parsed.Error!);
        var schema = parsed.Value;
        var useLang = NormalizeLang(lang ?? schema.DefaultLanguage);
        var catalog = await lookups.GetPortalLookupsAsync(ctx.OrgId, ct);
        return Result<PortalPrescriptionTemplateDetails>.Ok(new PortalPrescriptionTemplateDetails(
            template.TemplateId, template.Code, SchemaName(schema, useLang), SchemaDescription(schema, useLang),
            template.ProductCategory, pv.VersionId, pv.VersionNumber, schema.DefaultLanguage,
            schema.SupportedLanguages, schema, catalog, pv.PublishedAtUtc ?? template.UpdatedAtUtc));
    }

    public static string NormalizeLang(string? lang)
    {
        var l = (lang ?? "fa").Trim().ToLowerInvariant();
        return PrescriptionLimits.Languages.Contains(l) ? l : "fa";
    }

    private static string FormatIssues(PrescriptionValidationReport report)
    {
        var parts = report.Errors.Take(6).Select(e => $"[{e.Code}] {e.Message}");
        var joined = string.Join(" ", parts);
        if (report.Errors.Count > 6) joined += $" (+{report.Errors.Count - 6} more)";
        return joined.Length > 900 ? joined[..900] : joined;
    }
}

public sealed record PrescriptionTemplatePage(
    IReadOnlyList<PrescriptionTemplateSummary> Items, int Total, int Page, int PageSize)
{
    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
