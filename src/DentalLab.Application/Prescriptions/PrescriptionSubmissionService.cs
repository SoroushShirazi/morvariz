// Module 03: clinic prescription workflow (drafts, uploads, authoritative
// validation, transactional submission to Case Management, snapshots, details,
// revision requests and amendments). No parallel case store is created:
// submitted prescriptions create real Cases through CaseService.

using System.Data;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Collaboration.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Prescriptions.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public sealed class PrescriptionSubmissionService(
    IPrescriptionStore store,
    PrescriptionLookupService lookups,
    CaseService caseService,
    ICaseStore cases,
    ICaseHistoryStore history,
    ICaseAssetLinkStore caseLinks,
    IAssetStore assets,
    IFileStore files,
    DigitalAssetService digitalAssets,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    ICollaborationStore collabStore,
    NotificationService notifications,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record PortalActor(Guid OrgId, Guid ClinicId, Guid MembershipId, Guid UserId);

    private async Task<Result<PortalActor>> ResolvePortalAsync(
        MembershipContext ctx, bool write, bool requireOrders, CancellationToken ct)
    {
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.OrgId != ctx.OrgId
            || membership.Status != MembershipStatus.Active
            || membership.TokenVersion != ctx.TokenVersion)
            return Result<PortalActor>.Fail(Errors.AuthenticationFailed());
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is not { } clinicId)
            return Result<PortalActor>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
            return Result<PortalActor>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<PortalActor>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<PortalActor>.Fail(Errors.Forbidden("This organization is not available; contact the laboratory."));
        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
            return Result<PortalActor>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        if (write && !CustomerAccountPolicy.AllowsPortalWrite(account?.Status))
            return Result<PortalActor>.Fail(Errors.Forbidden("This customer account is read-only."));
        if (requireOrders && !ctx.Has("portal.orders.create"))
            return Result<PortalActor>.Fail(Errors.Forbidden("Clinic prescriptions require portal.orders.create."));
        return Result<PortalActor>.Ok(new PortalActor(ctx.OrgId, clinicId, ctx.MembershipId, ctx.UserId));
    }

    private async Task<Result<Organization>> ResolveStaffAsync(
        MembershipContext ctx, Guid orgId, bool write, CancellationToken ct)
    {
        if (ctx.OrgId != orgId) return Result<Organization>.Fail(Errors.Forbidden());
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.OrgId != ctx.OrgId
            || membership.Status != MembershipStatus.Active
            || membership.TokenVersion != ctx.TokenVersion)
            return Result<Organization>.Fail(Errors.AuthenticationFailed());
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<Organization>.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (write && org.Status != OrgStatus.Active)
            return Result<Organization>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        return Result<Organization>.Ok(org);
    }

    private async Task<Result<PrescriptionTemplateSchema>> ReadSchemaAsync(
        PrescriptionTemplateVersion version, CancellationToken ct)
    {
        _ = ct;
        if (PrescriptionJson.TryDeserialize<PrescriptionTemplateSchema>(version.SchemaJson, out var schema, out var error)
            && schema is not null)
            return Result<PrescriptionTemplateSchema>.Ok(schema);
        return Result<PrescriptionTemplateSchema>.Fail(Errors.Conflict($"Stored template schema is unreadable: {error}"));
    }

    private static Dictionary<string, JsonElement> ParseValues(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, PrescriptionJson.Options);
            return parsed is null
                ? new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                : new Dictionary<string, JsonElement>(parsed, StringComparer.Ordinal);
        }
        catch
        {
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }
    }

    private static Dictionary<string, string> ParseDisplay(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, PrescriptionJson.Options)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch { return new Dictionary<string, string>(StringComparer.Ordinal); }
    }

    private static string? BindingKey(PrescriptionTemplateSchema schema, string binding) =>
        schema.Sections.SelectMany(s => s.Fields).FirstOrDefault(f => f.Binding == binding)?.Key;

    private static string SchemaName(PrescriptionTemplateSchema schema, string lang) =>
        PrescriptionValueValidator.Localized(schema.NameTranslations, lang, schema.Name) ?? schema.Name;

    private static string SchemaDescription(PrescriptionTemplateSchema schema, string lang) =>
        PrescriptionValueValidator.Localized(schema.DescriptionTranslations, lang, schema.Description) ?? schema.Description;

    private async Task<Result<(PrescriptionTemplate Template, PrescriptionTemplateVersion Version, PrescriptionTemplateSchema Schema)>>
        LoadCurrentPublishedAsync(Guid orgId, Guid templateId, CancellationToken ct)
    {
        var template = await store.GetTemplateAsync(orgId, templateId, ct);
        if (template is null || template.Status != PrescriptionTemplateStatuses.Published
            || !template.CurrentPublishedVersionId.HasValue)
            return Result<(PrescriptionTemplate, PrescriptionTemplateVersion, PrescriptionTemplateSchema)>.Fail(
                Errors.NotFound("prescription-template", templateId.ToString()));
        var version = await store.GetVersionAsync(orgId, template.CurrentPublishedVersionId.Value, ct);
        if (version is null || version.TemplateId != templateId || version.Status != PrescriptionVersionStatuses.Published)
            return Result<(PrescriptionTemplate, PrescriptionTemplateVersion, PrescriptionTemplateSchema)>.Fail(
                Errors.NotFound("prescription-template", templateId.ToString()));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure)
            return Result<(PrescriptionTemplate, PrescriptionTemplateVersion, PrescriptionTemplateSchema)>.Fail(parsed.Error!);
        return Result<(PrescriptionTemplate, PrescriptionTemplateVersion, PrescriptionTemplateSchema)>.Ok(
            (template, version, parsed.Value));
    }

    private static List<Guid> ExtractAttachmentIds(
        PrescriptionTemplateSchema schema, IReadOnlyDictionary<string, JsonElement> values)
    {
        var ids = new List<Guid>();
        var attachmentKeys = schema.Sections.SelectMany(s => s.Fields)
            .Where(f => f.Type == PrescriptionFieldTypes.Attachment).Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var key in attachmentKeys)
        {
            if (!values.TryGetValue(key, out var raw) || raw.ValueKind != JsonValueKind.Array) continue;
            foreach (var el in raw.EnumerateArray())
                if (el.ValueKind == JsonValueKind.String && Guid.TryParse(el.GetString(), out var id) && !ids.Contains(id))
                    ids.Add(id);
        }
        return ids;
    }

    /// <summary>Resolves attachment metadata for referenced asset ids. Owned,
    /// unlinked uploads are accepted; during amendments, assets from prior
    /// submissions of the same case remain valid.</summary>
    private async Task<(Dictionary<Guid, PrescriptionAttachmentMeta> Meta, List<Guid> Invalid)> ResolveAttachmentMetaAsync(
        Guid orgId, Guid actorMembershipId, PrescriptionTemplateSchema schema,
        IReadOnlyDictionary<string, JsonElement> values, bool allowExisting,
        IReadOnlyDictionary<Guid, PrescriptionAttachmentMeta>? existing, CancellationToken ct)
    {
        var ids = ExtractAttachmentIds(schema, values);
        var meta = new Dictionary<Guid, PrescriptionAttachmentMeta>();
        var invalid = new List<Guid>();
        foreach (var id in ids)
        {
            if (existing is not null && existing.TryGetValue(id, out var existingMeta))
            {
                var current = await assets.GetAsync(id, ct);
                if (current is not null && current.OrgId == orgId && !current.IsDeleted)
                    meta[id] = new PrescriptionAttachmentMeta(id, current.FileName, current.ContentType,
                        current.SizeBytes, current.Version);
                else invalid.Add(id);
                continue;
            }
            var asset = await assets.GetAsync(id, ct);
            if (asset is null || asset.OrgId != orgId || asset.IsDeleted
                || asset.UploadedByMembershipId != actorMembershipId)
            {
                invalid.Add(id);
                continue;
            }
            var linked = await caseLinks.HasLinksAsync(orgId, id, ct);
            if (linked && !allowExisting)
            {
                invalid.Add(id);
                continue;
            }
            meta[id] = new PrescriptionAttachmentMeta(id, asset.FileName, asset.ContentType,
                asset.SizeBytes, asset.Version);
        }
        return (meta, invalid);
    }

    // ------------------------------------------------------------------
    // Uploads / downloads
    // ------------------------------------------------------------------

    public async Task<Result<PrescriptionUploadView>> UploadAttachmentAsync(
        MembershipContext ctx, string fileName, string contentType, long sizeBytes, Stream content,
        CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionUploadView>.Fail(gate.Error!);
        var uploaded = await digitalAssets.UploadPrescriptionAssetAsync(
            ctx, fileName, contentType, sizeBytes, content, ct);
        if (uploaded.IsFailure) return Result<PrescriptionUploadView>.Fail(uploaded.Error!);
        var d = uploaded.Value;
        return Result<PrescriptionUploadView>.Ok(new PrescriptionUploadView(
            d.AssetId, d.FileName, d.ContentType, d.SizeBytes, d.Version));
    }

    public async Task<Result<DownloadedAsset>> DownloadUploadAssetAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: false, ct);
        if (gate.IsFailure) return Result<DownloadedAsset>.Fail(gate.Error!);
        var actor = gate.Value;
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != actor.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var owned = asset.UploadedByMembershipId == actor.MembershipId;
        var inSubmission = owned
            || await store.IsAssetInClinicSubmissionAsync(actor.OrgId, actor.ClinicId, assetId, ct);
        if (!inSubmission) return Result<DownloadedAsset>.Fail(Errors.NotFound("asset", assetId.ToString()));
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, actor.OrgId, ct);
            if (opened.IsFailure) return Result<DownloadedAsset>.Fail(opened.Error);
            var file = opened.Value;
            return Result<DownloadedAsset>.Ok(new DownloadedAsset(
                file.Content, asset.FileName, asset.ContentType, asset.SizeBytes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<DownloadedAsset>.Fail(Errors.DependencyUnavailable("file storage"));
        }
    }

    // ------------------------------------------------------------------
    // Drafts
    // ------------------------------------------------------------------

    private async Task<Result<PrescriptionDraft>> LoadOwnDraftAsync(
        PortalActor actor, Guid draftId, bool write, CancellationToken ct)
    {
        _ = write;
        var draft = await store.GetDraftAsync(actor.OrgId, draftId, ct);
        if (draft is null || draft.ClinicId != actor.ClinicId || draft.CreatedByMembershipId != actor.MembershipId)
            return Result<PrescriptionDraft>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        return Result<PrescriptionDraft>.Ok(draft);
    }

    private async Task<PrescriptionDraftDetails> MapDraftAsync(
        PortalActor actor, PrescriptionDraft draft, PrescriptionTemplate template,
        PrescriptionTemplateVersion version, PrescriptionTemplateSchema schema, CancellationToken ct)
    {
        var values = ParseValues(draft.ValuesJson);
        var (meta, _) = await ResolveAttachmentMetaAsync(
            actor.OrgId, actor.MembershipId, schema, values, allowExisting: true, existing: null, ct);
        var attachmentViews = meta.Values.Select(m => new PrescriptionUploadView(
            m.AssetId, m.FileName, m.ContentType, m.SizeBytes, m.Version)).ToList();
        var currentTemplate = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var stale = currentTemplate is null
            || currentTemplate.Status != PrescriptionTemplateStatuses.Published
            || currentTemplate.CurrentPublishedVersionId != draft.TemplateVersionId;
        return new PrescriptionDraftDetails(
            draft.DraftId, draft.TemplateId, draft.TemplateVersionId, draft.TemplateVersionNumber,
            template.Code, SchemaName(schema, schema.DefaultLanguage), template.ProductCategory,
            draft.Status, values, draft.PatientRef, attachmentViews, stale,
            currentTemplate?.CurrentPublishedVersionId, draft.CreatedAtUtc, draft.UpdatedAtUtc,
            draft.SubmittedAtUtc, draft.SubmissionId, RowVersionCodec.ToToken(draft.RowVersion) ?? string.Empty);
    }

    public async Task<Result<PrescriptionDraftDetails>> CreateDraftAsync(
        MembershipContext ctx, PrescriptionDraftCreateInput input, string? idempotencyKey,
        CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > 100 })
            return Result<PrescriptionDraftDetails>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        if (key is not null)
        {
            var existing = await store.FindDraftByIdempotencyKeyAsync(actor.OrgId, key, ct);
            if (existing is not null)
            {
                if (existing.ClinicId != actor.ClinicId || existing.CreatedByMembershipId != actor.MembershipId
                    || existing.TemplateId != input.TemplateId || existing.Status != PrescriptionDraftStatuses.Draft)
                    return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Idempotency key was already used."));
                var loaded = await store.GetDraftAsync(actor.OrgId, existing.DraftId, ct);
                var replayTemplate = await store.GetTemplateAsync(actor.OrgId, existing.TemplateId, ct);
                var replayVersion = await store.GetVersionAsync(actor.OrgId, existing.TemplateVersionId, ct);
                if (loaded is null || replayTemplate is null || replayVersion is null)
                    return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Idempotent draft is unavailable."));
                var replaySchema = await ReadSchemaAsync(replayVersion, ct);
                if (replaySchema.IsFailure)
                    return Result<PrescriptionDraftDetails>.Fail(replaySchema.Error!);
                return Result<PrescriptionDraftDetails>.Ok(await MapDraftAsync(
                    actor, loaded, replayTemplate, replayVersion, replaySchema.Value, ct));
            }
        }
        var published = await LoadCurrentPublishedAsync(actor.OrgId, input.TemplateId, ct);
        if (published.IsFailure) return Result<PrescriptionDraftDetails>.Fail(published.Error!);
        var (template, version, schema) = published.Value;
        var values = input.Values ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var prepared = await PrepareDraftValuesAsync(actor, schema, values, ct);
        if (prepared.Issues.Count > 0)
            return Result<PrescriptionDraftDetails>.Fail(Errors.Validation(FormatIssues(prepared.Issues)));
        var now = clock.UtcNow;
        var draft = new PrescriptionDraft
        {
            DraftId = Guid.NewGuid(), OrgId = actor.OrgId, ClinicId = actor.ClinicId,
            TemplateId = template.TemplateId, TemplateVersionId = version.VersionId,
            TemplateVersionNumber = version.VersionNumber, Status = PrescriptionDraftStatuses.Draft,
            PatientRef = prepared.PatientRef, ValuesJson = prepared.ValuesJson,
            IdempotencyKey = key, CreatedByMembershipId = actor.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddDraftAsync(draft, ct);
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "prescription.draft-created", "prescription-draft", draft.DraftId.ToString(),
            "success", detail: $"{template.Code} v{version.VersionNumber}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) { return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Draft conflicted; retry.")); }
        return Result<PrescriptionDraftDetails>.Ok(await MapDraftAsync(actor, draft, template, version, schema, ct));
    }

    private sealed record PreparedDraft(string ValuesJson, string? PatientRef, List<PrescriptionValidationIssue> Issues);

    private async Task<PreparedDraft> PrepareDraftValuesAsync(
        PortalActor actor, PrescriptionTemplateSchema schema,
        IReadOnlyDictionary<string, JsonElement> values, CancellationToken ct)
    {
        var issues = new List<PrescriptionValidationIssue>();
        var fields = PrescriptionConditionEvaluator.FieldMap(schema);
        if (values.Count > 200) issues.Add(new("values", "values_limit", "Too many values were saved."));
        foreach (var key in values.Keys)
            if (!fields.ContainsKey(key))
                issues.Add(new($"values.{(key.Length > 80 ? key[..80] : key)}", "unknown_field",
                    $"Field '{key}' is not part of this template version.", key.Length <= 64 ? key : null));
        var json = PrescriptionJson.Serialize(values);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > PrescriptionLimits.MaxValuesBytes)
            issues.Add(new("values", "values_too_large", "Draft values exceed the size limit."));
        var attachmentKeys = schema.Sections.SelectMany(s => s.Fields)
            .Where(f => f.Type == PrescriptionFieldTypes.Attachment).Select(f => f.Key);
        foreach (var key in attachmentKeys)
        {
            if (!values.TryGetValue(key, out var raw)) continue;
            if (raw.ValueKind == JsonValueKind.Array)
            {
                if (raw.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
                    issues.Add(new($"values.{key}", "attachment_invalid", "Attachment values must be asset ids.", key));
            }
            else if (raw.ValueKind != JsonValueKind.Null)
                issues.Add(new($"values.{key}", "attachment_invalid", "Attachment values must be a list of asset ids.", key));
        }
        var (_, invalid) = await ResolveAttachmentMetaAsync(
            actor.OrgId, actor.MembershipId, schema, values, allowExisting: false, existing: null, ct);
        foreach (var field in schema.Sections.SelectMany(s => s.Fields).Where(f => f.Type == PrescriptionFieldTypes.Attachment))
        {
            var invalidInField = ExtractAttachmentIds(schema, new Dictionary<string, JsonElement> { [field.Key] = values.GetValueOrDefault(field.Key) })
                .Where(invalid.Contains).ToList();
            if (invalidInField.Count > 0)
                issues.Add(new($"values.{field.Key}", "attachment_unavailable",
                    "One or more attachments are missing or cannot be used in this draft.", field.Key));
        }
        string? patientRef = null;
        var prKey = BindingKey(schema, PrescriptionBindings.PatientRef);
        if (prKey is not null && values.TryGetValue(prKey, out var prRaw) && prRaw.ValueKind == JsonValueKind.String)
        {
            var text = prRaw.GetString()?.Trim();
            if (text is { Length: > 100 })
                issues.Add(new($"values.{prKey}", "binding_length", "Patient reference is limited to 100 characters.", prKey));
            else patientRef = string.IsNullOrEmpty(text) ? null : text;
        }
        return new PreparedDraft(json, patientRef, issues);
    }

    public async Task<Result<PrescriptionDraftListView>> ListDraftsAsync(
        MembershipContext ctx, int page, int pageSize, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftListView>.Fail(gate.Error!);
        var actor = gate.Value;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 50);
        var result = await store.ListDraftsAsync(actor.OrgId, actor.ClinicId, actor.MembershipId,
            PrescriptionDraftStatuses.Draft, page, pageSize, ct);
        var templateCache = new Dictionary<Guid, PrescriptionTemplate?>();
        var items = new List<PrescriptionDraftSummary>();
        foreach (var d in result.Items)
        {
            if (!templateCache.TryGetValue(d.TemplateId, out var template))
            {
                template = await store.GetTemplateAsync(actor.OrgId, d.TemplateId, ct);
                templateCache[d.TemplateId] = template;
            }
            items.Add(new PrescriptionDraftSummary(
                d.DraftId, d.TemplateId, d.TemplateVersionId, d.TemplateVersionNumber,
                template?.Code ?? string.Empty, template?.Name ?? string.Empty,
                template?.ProductCategory ?? string.Empty, d.Status, d.PatientRef,
                d.CreatedAtUtc, d.UpdatedAtUtc));
        }
        return Result<PrescriptionDraftListView>.Ok(new PrescriptionDraftListView(items, result.Total, page, pageSize));
    }

    public async Task<Result<PrescriptionDraftDetails>> GetDraftAsync(
        MembershipContext ctx, Guid draftId, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var own = await LoadOwnDraftAsync(actor, draftId, false, ct);
        if (own.IsFailure) return Result<PrescriptionDraftDetails>.Fail(own.Error!);
        var draft = own.Value;
        var template = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var version = await store.GetVersionAsync(actor.OrgId, draft.TemplateVersionId, ct);
        if (template is null || version is null)
            return Result<PrescriptionDraftDetails>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return Result<PrescriptionDraftDetails>.Fail(parsed.Error!);
        return Result<PrescriptionDraftDetails>.Ok(await MapDraftAsync(actor, draft, template, version, parsed.Value, ct));
    }

    public async Task<Result<PrescriptionDraftDetails>> UpdateDraftAsync(
        MembershipContext ctx, Guid draftId, PrescriptionDraftUpdateInput input, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var own = await LoadOwnDraftAsync(actor, draftId, true, ct);
        if (own.IsFailure) return Result<PrescriptionDraftDetails>.Fail(own.Error!);
        var draft = own.Value;
        if (draft.Status != PrescriptionDraftStatuses.Draft)
            return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Only draft prescriptions can be edited."));
        if (!string.IsNullOrWhiteSpace(input.ExpectedRowVersion)
            && !RowVersionCodec.Matches(input.ExpectedRowVersion, draft.RowVersion))
            return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Draft changed in another session; reload before saving."));
        var template = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var version = await store.GetVersionAsync(actor.OrgId, draft.TemplateVersionId, ct);
        if (template is null || version is null)
            return Result<PrescriptionDraftDetails>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        if (template.Status != PrescriptionTemplateStatuses.Published
            || template.CurrentPublishedVersionId != draft.TemplateVersionId)
            return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict(
                "This template has been updated; start a new prescription from the latest version.",
                "conflict"));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return Result<PrescriptionDraftDetails>.Fail(parsed.Error!);
        var schema = parsed.Value;
        var values = input.Values ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var prepared = await PrepareDraftValuesAsync(actor, schema, values, ct);
        if (prepared.Issues.Count > 0)
            return Result<PrescriptionDraftDetails>.Fail(Errors.Validation(FormatIssues(prepared.Issues)));
        var now = clock.UtcNow;
        draft.ValuesJson = prepared.ValuesJson;
        draft.PatientRef = prepared.PatientRef;
        draft.UpdatedAtUtc = now;
        await store.UpdateDraftAsync(draft, ct);
        await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
            "prescription.draft-updated", "prescription-draft", draftId.ToString(), "success", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<PrescriptionDraftDetails>.Fail(Errors.Conflict("Draft changed concurrently; refresh and retry.")); }
        return Result<PrescriptionDraftDetails>.Ok(await MapDraftAsync(actor, draft, template, version, schema, ct));
    }

    public async Task<Result<PrescriptionDraftValidationView>> ValidateDraftAsync(
        MembershipContext ctx, Guid draftId, Dictionary<string, JsonElement>? valuesOverride,
        CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftValidationView>.Fail(gate.Error!);
        var actor = gate.Value;
        var own = await LoadOwnDraftAsync(actor, draftId, false, ct);
        if (own.IsFailure) return Result<PrescriptionDraftValidationView>.Fail(own.Error!);
        var draft = own.Value;
        if (draft.Status == PrescriptionDraftStatuses.Discarded)
            return Result<PrescriptionDraftValidationView>.Fail(Errors.Conflict("Draft was discarded."));
        var template = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var version = await store.GetVersionAsync(actor.OrgId, draft.TemplateVersionId, ct);
        if (template is null || version is null)
            return Result<PrescriptionDraftValidationView>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        var stale = template.Status != PrescriptionTemplateStatuses.Published
            || template.CurrentPublishedVersionId != draft.TemplateVersionId;
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return Result<PrescriptionDraftValidationView>.Fail(parsed.Error!);
        var schema = parsed.Value;
        if (stale)
            return Result<PrescriptionDraftValidationView>.Ok(new PrescriptionDraftValidationView(
                false, true, [new("template", "conflict",
                    "This template has been updated; start a new prescription from the latest version.")],
                [], new Dictionary<string, string>()));
        var rawValues = valuesOverride ?? ParseValues(draft.ValuesJson);
        var validation = await ValidateValuesAsync(actor, schema, rawValues, null, ct);
        return Result<PrescriptionDraftValidationView>.Ok(new PrescriptionDraftValidationView(
            validation.IsValid, false, validation.Errors, validation.Warnings, validation.DisplayValues));
    }

    public async Task<Result<PrescriptionDraftDetails>> DiscardDraftAsync(
        MembershipContext ctx, Guid draftId, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return Result<PrescriptionDraftDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var own = await LoadOwnDraftAsync(actor, draftId, true, ct);
        if (own.IsFailure) return Result<PrescriptionDraftDetails>.Fail(own.Error!);
        var draft = own.Value;
        if (draft.Status == PrescriptionDraftStatuses.Draft)
        {
            draft.Status = PrescriptionDraftStatuses.Discarded;
            draft.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateDraftAsync(draft, ct);
            await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
                "prescription.draft-discarded", "prescription-draft", draftId.ToString(), "success", ct: ct);
            await uow.SaveChangesAsync(ct);
        }
        var template = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var version = await store.GetVersionAsync(actor.OrgId, draft.TemplateVersionId, ct);
        if (template is null || version is null)
            return Result<PrescriptionDraftDetails>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return Result<PrescriptionDraftDetails>.Fail(parsed.Error!);
        return Result<PrescriptionDraftDetails>.Ok(await MapDraftAsync(actor, draft, template, version, parsed.Value, ct));
    }

    private async Task<PrescriptionValuesValidationResult> ValidateValuesAsync(
        PortalActor actor, PrescriptionTemplateSchema schema,
        IReadOnlyDictionary<string, JsonElement> rawValues,
        IReadOnlyDictionary<Guid, PrescriptionAttachmentMeta>? existingAttachments,
        CancellationToken ct, bool checkDueDate = true)
    {
        var lookupsSnapshot = await lookups.BuildSnapshotAsync(actor.OrgId, ct);
        var (meta, _) = await ResolveAttachmentMetaAsync(
            actor.OrgId, actor.MembershipId, schema, rawValues, allowExisting: existingAttachments is not null,
            existing: existingAttachments, ct);
        var validation = PrescriptionValueValidator.Validate(
            schema, rawValues, lookupsSnapshot, meta, requireBindings: true);
        if (checkDueDate && validation.DueDate.HasValue)
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            if (validation.DueDate.Value < today)
            {
                var key = BindingKey(schema, PrescriptionBindings.DueDate) ?? "dueDate";
                validation.Errors.Add(new($"values.{key}", "field_range", "Due date cannot be in the past.", key));
            }
        }
        return validation;
    }

    // ------------------------------------------------------------------
    // Submission
    // ------------------------------------------------------------------

    public async Task<PrescriptionOutcome<PrescriptionSubmissionDetails>> SubmitDraftAsync(
        MembershipContext ctx, Guid draftId, string? idempotencyKey, string? lang,
        CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var own = await LoadOwnDraftAsync(actor, draftId, true, ct);
        if (own.IsFailure) return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(own.Error!);
        var draft = own.Value;
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > 100 })
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(
                Errors.Validation("Idempotency key is limited to 100 characters."));

        if (draft.Status == PrescriptionDraftStatuses.Submitted && draft.SubmissionId.HasValue)
        {
            var existing = await store.GetSubmissionAsync(actor.OrgId, draft.SubmissionId.Value, ct);
            if (existing is not null && existing.ClinicId == actor.ClinicId)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Ok(
                    await BuildPortalSubmissionDetailsAsync(actor, existing, lang, ct));
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Draft was already submitted."));
        }
        if (draft.Status != PrescriptionDraftStatuses.Draft)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Only draft prescriptions can be submitted."));
        if (key is not null)
        {
            var existingByKey = await store.FindSubmissionByIdempotencyKeyAsync(actor.OrgId, key, ct);
            if (existingByKey is not null)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(
                    Errors.Conflict("Idempotency key was already used for another submission."));
        }
        var template = await store.GetTemplateAsync(actor.OrgId, draft.TemplateId, ct);
        var version = await store.GetVersionAsync(actor.OrgId, draft.TemplateVersionId, ct);
        if (template is null || version is null)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.NotFound("prescription-draft", draftId.ToString()));
        if (template.Status != PrescriptionTemplateStatuses.Published
            || template.CurrentPublishedVersionId != draft.TemplateVersionId
            || version.Status != PrescriptionVersionStatuses.Published)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict(
                "This template has been updated; start a new prescription from the latest version.",
                "conflict"));
        var parsed = await ReadSchemaAsync(version, ct);
        if (parsed.IsFailure) return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(parsed.Error!);
        var schema = parsed.Value;
        var rawValues = ParseValues(draft.ValuesJson);
        var validation = await ValidateValuesAsync(actor, schema, rawValues, null, ct);
        if (!validation.IsValid)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Invalid(validation.Errors);
        if (validation.CatalogItemId == Guid.Empty || validation.Teeth.Count == 0
            || string.IsNullOrWhiteSpace(validation.PatientRef) || validation.Shade.Length == 0)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Invalid(
            [
                new("values", "binding_required", "The prescription is missing required case data.")
            ]);

        var now = clock.UtcNow;
        var submissionId = Guid.NewGuid();
        PrescriptionSubmission? submission = null;
        await using (var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct))
        {
            var create = await caseService.CreateAsync(ctx, actor.ClinicId, null,
                validation.PatientRef!, validation.Priority, validation.DueDate, validation.Notes,
                validation.CaseLines, branchId: null, idempotencyKey: null, ct);
            if (create.IsFailure)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(create.Error!);
            var caseId = create.Value.CaseId;
            var submit = await caseService.SubmitAsync(ctx, caseId, ct);
            if (submit.IsFailure)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(submit.Error!);

            var valuesJson = PrescriptionJson.Serialize(validation.NormalizedValues);
            var displayJson = PrescriptionJson.Serialize(validation.DisplayValues);
            var schemaJson = PrescriptionJson.Serialize(schema);
            var valuesHash = PrescriptionJson.Sha256Hex(valuesJson);
            submission = new PrescriptionSubmission
            {
                SubmissionId = submissionId, OrgId = actor.OrgId, ClinicId = actor.ClinicId,
                CaseId = caseId, TemplateId = template.TemplateId, TemplateVersionId = version.VersionId,
                TemplateVersionNumber = version.VersionNumber, RevisionNumber = 1,
                Status = "Submitted", PatientRef = validation.PatientRef!, Priority = validation.Priority,
                DueDate = validation.DueDate, ValuesJson = valuesJson, DisplayValuesJson = displayJson,
                SchemaSnapshotJson = schemaJson,
                ValidationSnapshotJson = PrescriptionJson.Serialize(new
                {
                    valid = true, validatedAtUtc = now, templateVersionId = version.VersionId,
                    schemaHash = version.SchemaHash, valuesHash,
                    hiddenFieldCount = validation.HiddenFieldCount, caseLineCount = validation.CaseLines.Count
                }),
                ValuesHash = valuesHash, IdempotencyKey = key,
                SubmittedByMembershipId = actor.MembershipId, SubmittedAtUtc = now
            };
            await store.AddSubmissionAsync(submission, ct);
            await AddSubmissionRowsAsync(submission, schema, validation, now, ct);
            await LinkSubmissionAttachmentsAsync(actor, caseId, validation, now, ct);
            await history.AddEventAsync(new CaseEvent
            {
                CaseEventId = Guid.NewGuid(), OrgId = actor.OrgId, CaseId = caseId,
                Action = "prescription.submitted", ActorMembershipId = actor.MembershipId,
                Detail = $"r1 template {template.Code} v{version.VersionNumber}", CreatedAtUtc = now
            }, ct);
            draft.Status = PrescriptionDraftStatuses.Submitted;
            draft.SubmittedAtUtc = now;
            draft.SubmissionId = submissionId;
            draft.UpdatedAtUtc = now;
            await store.UpdateDraftAsync(draft, ct);
            await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
                "prescription.submitted", "prescription-submission", submissionId.ToString(),
                "success", detail: $"case {caseId} r1 {template.Code} v{version.VersionNumber}", ct: ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Prescription changed concurrently; retry.")); }
            await tx.CommitAsync(ct);
        }
        await NotifyLabAsync(actor.OrgId, "prescription-submitted", submissionId, submission!.CaseId,
            actor.MembershipId, new[] { "catalog.manage" }, ct);
        return PrescriptionOutcome<PrescriptionSubmissionDetails>.Ok(
            await BuildPortalSubmissionDetailsAsync(actor, submission, lang, ct));
    }

    private async Task AddSubmissionRowsAsync(
        PrescriptionSubmission submission, PrescriptionTemplateSchema schema,
        PrescriptionValuesValidationResult validation, DateTimeOffset now, CancellationToken ct)
    {
        var fieldByKey = PrescriptionConditionEvaluator.FieldMap(schema);
        var sectionByField = schema.Sections
            .SelectMany(s => s.Fields.Select(f => (FieldKey: f.Key, SectionKey: s.Key)))
            .GroupBy(x => x.FieldKey)
            .ToDictionary(g => g.Key, g => g.First().SectionKey, StringComparer.Ordinal);
        var values = new List<PrescriptionSubmissionValue>();
        foreach (var (key, value) in validation.NormalizedValues)
        {
            if (!fieldByKey.TryGetValue(key, out var field)) continue;
            var valueJson = PrescriptionJson.Serialize(value);
            var display = validation.DisplayValues.TryGetValue(key, out var d) ? d : null;
            if (display is { Length: > 1000 }) display = display[..1000];
            values.Add(new PrescriptionSubmissionValue
            {
                SubmissionId = submission.SubmissionId, FieldKey = key, OrgId = submission.OrgId,
                SectionKey = sectionByField.GetValueOrDefault(key, "general"), FieldType = field.Type,
                ValueJson = valueJson, DisplayText = display
            });
        }
        await store.AddSubmissionValuesAsync(values, ct);
        var attachments = validation.Attachments.Select(a => new PrescriptionSubmissionAttachment
        {
            SubmissionId = submission.SubmissionId, AssetId = a.AssetId, OrgId = submission.OrgId,
            FieldKey = a.FieldKey, FileName = a.FileName, ContentType = a.ContentType,
            SizeBytes = a.SizeBytes, AssetVersion = a.Version, CreatedAtUtc = now
        }).ToList();
        await store.AddSubmissionAttachmentsAsync(attachments, ct);
    }

    private async Task LinkSubmissionAttachmentsAsync(
        PortalActor actor, Guid caseId, PrescriptionValuesValidationResult validation,
        DateTimeOffset now, CancellationToken ct)
    {
        foreach (var att in validation.Attachments)
        {
            if (await caseLinks.ExistsAsync(actor.OrgId, caseId, att.AssetId, ct)) continue;
            await caseLinks.AddAsync(new CaseAssetLink
            {
                CaseAssetLinkId = Guid.NewGuid(), OrgId = actor.OrgId, CaseId = caseId,
                AssetId = att.AssetId, Role = null, PortalVisible = true,
                CreatedAtUtc = now, CreatedByMembershipId = actor.MembershipId
            }, ct);
        }
    }

    // ------------------------------------------------------------------
    // Submission details / lists
    // ------------------------------------------------------------------

    private async Task<PrescriptionSubmissionDetails> BuildPortalSubmissionDetailsAsync(
        PortalActor actor, PrescriptionSubmission submission, string? lang, CancellationToken ct)
    {
        if (submission.ClinicId != actor.ClinicId)
            throw new InvalidOperationException("Cross-clinic submission mapping is not allowed.");
        return await BuildSubmissionDetailsAsync(submission, null, lang, includeActor: false, ct);
    }

    private async Task<PrescriptionSubmissionDetails> BuildSubmissionDetailsAsync(
        PrescriptionSubmission submission, Guid? staffOrgId, string? lang, bool includeActor,
        CancellationToken ct)
    {
        if (staffOrgId.HasValue && submission.OrgId != staffOrgId.Value)
            throw new InvalidOperationException("Cross-tenant submission mapping is not allowed.");
        var schema = PrescriptionJson.TryDeserialize<PrescriptionTemplateSchema>(submission.SchemaSnapshotJson, out var s, out _)
            ? s! : new PrescriptionTemplateSchema();
        var useLang = PrescriptionTemplateService.NormalizeLang(lang ?? schema.DefaultLanguage);
        var values = ParseValues(submission.ValuesJson);
        var display = ParseDisplay(submission.DisplayValuesJson);
        var valuesRows = await store.ListSubmissionValuesAsync(submission.OrgId, [submission.SubmissionId], ct);
        var attachments = await store.ListSubmissionAttachmentsAsync(submission.OrgId, [submission.SubmissionId], ct);
        var amendments = await store.ListAmendmentsBySubmissionAsync(submission.OrgId, submission.SubmissionId, ct);
        var allCaseSubs = await store.ListSubmissionsByCaseAsync(submission.OrgId, submission.CaseId, ct);
        var latestId = allCaseSubs.OrderByDescending(x => x.RevisionNumber).FirstOrDefault()?.SubmissionId;
        var caseEntity = await cases.GetAsync(submission.CaseId, ct);
        var version = await store.GetVersionAsync(submission.OrgId, submission.TemplateVersionId, ct);
        var template = await store.GetTemplateAsync(submission.OrgId, submission.TemplateId, ct);

        var fields = new List<PrescriptionDisplayField>();
        foreach (var section in schema.Sections.OrderBy(x => x.Order))
        {
            var secLabel = PrescriptionValueValidator.Localized(section.Labels, useLang, section.Key) ?? section.Key;
            foreach (var field in section.Fields.OrderBy(x => x.Order))
            {
                if (!values.ContainsKey(field.Key) && !valuesRows.Any(v => v.FieldKey == field.Key)) continue;
                var label = PrescriptionValueValidator.Localized(field.Labels, useLang, field.Key) ?? field.Key;
                var displayValue = display.TryGetValue(field.Key, out var dv) ? dv
                    : valuesRows.FirstOrDefault(v => v.FieldKey == field.Key)?.DisplayText ?? string.Empty;
                var valueJson = values.TryGetValue(field.Key, out var raw) ? PrescriptionJson.NormalizeJson(raw)
                    : valuesRows.FirstOrDefault(v => v.FieldKey == field.Key)?.ValueJson;
                fields.Add(new PrescriptionDisplayField(
                    section.Key, secLabel, field.Key, label, field.Type, displayValue, valueJson));
            }
        }
        var attachmentViews = attachments.OrderBy(a => a.FieldKey).ThenBy(a => a.FileName)
            .Select(a => new PrescriptionAttachmentView(
                a.AssetId, a.FieldKey, a.FileName, a.ContentType, a.SizeBytes, a.AssetVersion)).ToList();
        var amendmentViews = amendments.OrderByDescending(a => a.RequestedAtUtc)
            .Select(a => ToAmendmentView(a, includeActor)).ToList();
        return new PrescriptionSubmissionDetails(
            submission.SubmissionId, submission.OrgId, submission.ClinicId, submission.CaseId,
            caseEntity?.CaseNumber, caseEntity?.Status.ToString(),
            submission.TemplateId, template?.Code ?? string.Empty,
            SchemaName(schema, useLang), schema.ProductCategory,
            submission.TemplateVersionId, submission.TemplateVersionNumber,
            version?.Status ?? "Historical", submission.RevisionNumber,
            submission.ParentSubmissionId, submission.SubmissionId == latestId,
            submission.Status, submission.PatientRef, submission.Priority, submission.DueDate,
            submission.SubmittedAtUtc, includeActor ? submission.SubmittedByMembershipId : null,
            values, display, fields, attachmentViews, amendmentViews,
            amendmentViews.FirstOrDefault(a => a.Status == PrescriptionAmendmentStatuses.Open),
            schema, schema.SupportedLanguages, schema.DefaultLanguage);
    }

    private static PrescriptionAmendmentView ToAmendmentView(
        PrescriptionAmendmentRequest a, bool includeActor) => new(
        a.AmendmentRequestId, a.SubmissionId, a.CaseId, a.TemplateId, a.TemplateVersionId,
        a.Reason, a.Status, includeActor ? a.RequestedByMembershipId : null,
        a.RequestedAtUtc, a.ResolvedAtUtc, a.AmendmentSubmissionId);

    public async Task<Result<PrescriptionPortalSubmissionDetailsPage>> ListPortalSubmissionsAsync(
        MembershipContext ctx, int page, int pageSize, string? lang, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: false, ct);
        if (gate.IsFailure) return Result<PrescriptionPortalSubmissionDetailsPage>.Fail(gate.Error!);
        var actor = gate.Value;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 50);
        var result = await store.ListSubmissionsByClinicAsync(actor.OrgId, actor.ClinicId, page, pageSize, ct);
        var allOrdered = result.Items;
        var latestByCase = new Dictionary<Guid, int>();
        foreach (var sub in allOrdered)
            if (sub.RevisionNumber > latestByCase.GetValueOrDefault(sub.CaseId)) latestByCase[sub.CaseId] = sub.RevisionNumber;
        var templateCache = new Dictionary<Guid, PrescriptionTemplate?>();
        var items = new List<PrescriptionSubmissionSummary>();
        foreach (var sub in allOrdered)
        {
            if (!templateCache.TryGetValue(sub.TemplateId, out var template))
            {
                template = await store.GetTemplateAsync(actor.OrgId, sub.TemplateId, ct);
                templateCache[sub.TemplateId] = template;
            }
            var schema = PrescriptionJson.TryDeserialize<PrescriptionTemplateSchema>(sub.SchemaSnapshotJson, out var s, out _)
                ? s! : new PrescriptionTemplateSchema();
            var caseEntity = await cases.GetAsync(sub.CaseId, ct);
            var open = await store.GetOpenAmendmentForSubmissionAsync(actor.OrgId, sub.SubmissionId, ct);
            items.Add(new PrescriptionSubmissionSummary(
                sub.SubmissionId, sub.CaseId, caseEntity?.CaseNumber, sub.TemplateId,
                template?.Code ?? string.Empty, SchemaName(schema, PrescriptionTemplateService.NormalizeLang(lang)),
                schema.ProductCategory, sub.TemplateVersionNumber, sub.RevisionNumber, sub.Status,
                sub.PatientRef, sub.SubmittedAtUtc,
                sub.RevisionNumber == latestByCase.GetValueOrDefault(sub.CaseId), open is not null));
        }
        return Result<PrescriptionPortalSubmissionDetailsPage>.Ok(
            new PrescriptionPortalSubmissionDetailsPage(items, result.Total, page, pageSize));
    }

    public async Task<Result<PrescriptionSubmissionDetails>> GetPortalSubmissionAsync(
        MembershipContext ctx, Guid submissionId, string? lang, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: false, requireOrders: false, ct);
        if (gate.IsFailure) return Result<PrescriptionSubmissionDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var submission = await store.GetSubmissionAsync(actor.OrgId, submissionId, ct);
        if (submission is null || submission.ClinicId != actor.ClinicId)
            return Result<PrescriptionSubmissionDetails>.Fail(Errors.NotFound("prescription-submission", submissionId.ToString()));
        return Result<PrescriptionSubmissionDetails>.Ok(
            await BuildPortalSubmissionDetailsAsync(actor, submission, lang, ct));
    }

    public async Task<Result<PrescriptionCaseView>> GetStaffCasePrescriptionsAsync(
        MembershipContext ctx, Guid orgId, Guid caseId, string? lang, CancellationToken ct = default)
    {
        var gate = await ResolveStaffAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionCaseView>.Fail(gate.Error!);
        if (!ctx.Has("cases.read") && !ctx.Has("cases.update") && !ctx.Has("catalog.manage"))
            return Result<PrescriptionCaseView>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != orgId)
            return Result<PrescriptionCaseView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var subs = await store.ListSubmissionsByCaseAsync(orgId, caseId, ct);
        var details = new List<PrescriptionSubmissionDetails>();
        foreach (var sub in subs.OrderBy(x => x.RevisionNumber))
            details.Add(await BuildSubmissionDetailsAsync(sub, orgId, lang, includeActor: true, ct));
        var amendments = (await store.ListAmendmentsByCaseAsync(orgId, caseId, ct))
            .Select(a => ToAmendmentView(a, true)).ToList();
        return Result<PrescriptionCaseView>.Ok(new PrescriptionCaseView(caseId, details, amendments));
    }

    public async Task<Result<PrescriptionSubmissionDetails>> GetStaffSubmissionAsync(
        MembershipContext ctx, Guid orgId, Guid submissionId, string? lang, CancellationToken ct = default)
    {
        var gate = await ResolveStaffAsync(ctx, orgId, false, ct);
        if (gate.IsFailure) return Result<PrescriptionSubmissionDetails>.Fail(gate.Error!);
        if (!ctx.Has("cases.read") && !ctx.Has("cases.update") && !ctx.Has("catalog.manage"))
            return Result<PrescriptionSubmissionDetails>.Fail(Errors.Forbidden());
        var sub = await store.GetSubmissionAsync(orgId, submissionId, ct);
        if (sub is null)
            return Result<PrescriptionSubmissionDetails>.Fail(Errors.NotFound("prescription-submission", submissionId.ToString()));
        return Result<PrescriptionSubmissionDetails>.Ok(
            await BuildSubmissionDetailsAsync(sub, orgId, lang, includeActor: true, ct));
    }

    // ------------------------------------------------------------------
    // Revision requests + amendments
    // ------------------------------------------------------------------

    public async Task<Result<PrescriptionAmendmentView>> RequestAmendmentAsync(
        MembershipContext ctx, Guid orgId, Guid submissionId, PrescriptionAmendmentRequestInput input,
        string? idempotencyKey, CancellationToken ct = default)
    {
        var gate = await ResolveStaffAsync(ctx, orgId, true, ct);
        if (gate.IsFailure) return Result<PrescriptionAmendmentView>.Fail(gate.Error!);
        if (!ctx.Has("cases.update"))
            return Result<PrescriptionAmendmentView>.Fail(Errors.Forbidden("Requesting a prescription revision requires cases.update."));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<PrescriptionAmendmentView>.Fail(Errors.Validation("Reason must be 3-500 characters."));
        var sub = await store.GetSubmissionAsync(orgId, submissionId, ct);
        if (sub is null)
            return Result<PrescriptionAmendmentView>.Fail(Errors.NotFound("prescription-submission", submissionId.ToString()));
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > 100 })
            return Result<PrescriptionAmendmentView>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        if (key is not null)
        {
            var existingKey = await store.FindAmendmentByIdempotencyKeyAsync(orgId, key, ct);
            if (existingKey is not null)
            {
                if (existingKey.SubmissionId != submissionId)
                    return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict("Idempotency key was already used."));
                return Result<PrescriptionAmendmentView>.Ok(ToAmendmentView(existingKey, true));
            }
        }
        var maxRev = await store.GetMaxSubmissionRevisionAsync(orgId, sub.CaseId, ct);
        if (sub.RevisionNumber != maxRev)
            return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict("Only the current prescription revision can be amended."));
        var kase = await cases.GetAsync(sub.CaseId, ct);
        if (kase is null || kase.OrgId != orgId)
            return Result<PrescriptionAmendmentView>.Fail(Errors.NotFound("case", sub.CaseId.ToString()));
        if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected or CaseStatus.Completed)
            return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict("Prescriptions on terminal cases cannot be amended."));
        if (await store.GetOpenAmendmentForSubmissionAsync(orgId, submissionId, ct) is not null)
            return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict(
                "An amendment request is already open for this prescription."));
        var now = clock.UtcNow;
        var amendment = new PrescriptionAmendmentRequest
        {
            AmendmentRequestId = Guid.NewGuid(), OrgId = orgId, ClinicId = sub.ClinicId,
            CaseId = sub.CaseId, SubmissionId = sub.SubmissionId, TemplateId = sub.TemplateId,
            TemplateVersionId = sub.TemplateVersionId, Reason = reason,
            Status = PrescriptionAmendmentStatuses.Open, RequestedByMembershipId = ctx.MembershipId,
            RequestedAtUtc = now, IdempotencyKey = key
        };
        await store.AddAmendmentAsync(amendment, ct);
        await history.AddEventAsync(new CaseEvent
        {
            CaseEventId = Guid.NewGuid(), OrgId = orgId, CaseId = sub.CaseId,
            Action = "prescription.amendment-requested", ActorMembershipId = ctx.MembershipId,
            Detail = $"amendment {amendment.AmendmentRequestId}", CreatedAtUtc = now
        }, ct);
        await audit.WriteAsync(orgId, "membership", ctx.MembershipId.ToString(),
            "prescription.amendment-requested", "prescription-amendment", amendment.AmendmentRequestId.ToString(),
            "success", detail: $"submission {submissionId}", ct: ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_RxAmendment_OneOpen")
        { return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict("An amendment request is already open.")); }
        catch (UniqueIndexConflictException)
        { return Result<PrescriptionAmendmentView>.Fail(Errors.Conflict("Amendment request conflicted; retry.")); }

        try
        {
            var clinicMembers = await collabStore.ListClinicPortalMembersAsync(orgId, sub.ClinicId, ct);
            foreach (var member in clinicMembers)
                await notifications.CreateAsync(orgId, member.UserId,
                    NotificationEvents.PrescriptionAmendmentRequested, "case",
                    "prescription-submission", sub.SubmissionId, sub.CaseId, ctx.MembershipId, ct,
                    dedupeKey: $"{NotificationEvents.PrescriptionAmendmentRequested}:{amendment.AmendmentRequestId:N}:{member.UserId:N}");
            await uow.SaveChangesAsync(ct);
        }
        catch { /* notification failure never loses the request */ }
        return Result<PrescriptionAmendmentView>.Ok(ToAmendmentView(amendment, true));
    }

    public async Task<PrescriptionOutcome<PrescriptionSubmissionDetails>> SubmitAmendmentAsync(
        MembershipContext ctx, Guid amendmentId, PrescriptionAmendmentSubmitInput input,
        string? idempotencyKey, string? lang, CancellationToken ct = default)
    {
        var gate = await ResolvePortalAsync(ctx, write: true, requireOrders: true, ct);
        if (gate.IsFailure) return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(gate.Error!);
        var actor = gate.Value;
        var amendment = await store.GetAmendmentAsync(actor.OrgId, amendmentId, ct);
        if (amendment is null || amendment.ClinicId != actor.ClinicId)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.NotFound("prescription-amendment", amendmentId.ToString()));
        if (amendment.Status == PrescriptionAmendmentStatuses.Cancelled)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("This amendment request was cancelled."));
        if (amendment.Status == PrescriptionAmendmentStatuses.Submitted && amendment.AmendmentSubmissionId.HasValue)
        {
            var done = await store.GetSubmissionAsync(actor.OrgId, amendment.AmendmentSubmissionId.Value, ct);
            if (done is not null)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Ok(
                    await BuildPortalSubmissionDetailsAsync(actor, done, lang, ct));
        }
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is { Length: > 100 })
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        if (key is not null)
        {
            var existingKey = await store.FindSubmissionByIdempotencyKeyAsync(actor.OrgId, key, ct);
            if (existingKey is not null)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Idempotency key was already used."));
        }
        if (amendment.Status != PrescriptionAmendmentStatuses.Open)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Amendments can only be submitted for open requests."));
        var original = await store.GetSubmissionAsync(actor.OrgId, amendment.SubmissionId, ct);
        var kase = await cases.GetAsync(amendment.CaseId, ct);
        if (original is null || kase is null || kase.OrgId != actor.OrgId || kase.ClinicId != actor.ClinicId)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.NotFound("prescription-amendment", amendmentId.ToString()));
        if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected or CaseStatus.Completed)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Prescriptions on terminal cases cannot be amended."));
        var maxRev = await store.GetMaxSubmissionRevisionAsync(actor.OrgId, amendment.CaseId, ct);
        if (original.RevisionNumber != maxRev)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("A newer prescription revision already exists."));
        var schemaVersion = await store.GetVersionAsync(actor.OrgId, original.TemplateVersionId, ct);
        if (schemaVersion is null)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Original template version is unavailable."));
        var parsedSchema = await ReadSchemaAsync(schemaVersion, ct); // ensure template definition exists
        if (parsedSchema.IsFailure) return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(parsedSchema.Error!);
        var schema = PrescriptionJson.TryDeserialize<PrescriptionTemplateSchema>(original.SchemaSnapshotJson, out var snapshotSchema, out var schemaErr)
            && snapshotSchema is not null ? snapshotSchema : parsedSchema.Value;
        // Existing assets from this case's submission history remain referenceable.
        var caseSubs = await store.ListSubmissionsByCaseAsync(actor.OrgId, amendment.CaseId, ct);
        var existingAttachments = new Dictionary<Guid, PrescriptionAttachmentMeta>();
        var existingRows = await store.ListSubmissionAttachmentsAsync(actor.OrgId,
            caseSubs.Select(s => s.SubmissionId).ToList(), ct);
        foreach (var row in existingRows)
            existingAttachments[row.AssetId] = new PrescriptionAttachmentMeta(
                row.AssetId, row.FileName, row.ContentType, row.SizeBytes, row.AssetVersion);
        var rawValues = input.Values ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var validation = await ValidateValuesAsync(actor, schema, rawValues, existingAttachments, ct);
        if (!validation.IsValid)
            return PrescriptionOutcome<PrescriptionSubmissionDetails>.Invalid(validation.Errors);

        var now = clock.UtcNow;
        PrescriptionSubmission? created = null;
        await using (var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct))
        {
            var amended = await caseService.AmendPrescriptionIntakeAsync(ctx, amendment.CaseId,
                validation.PatientRef!, validation.Priority, validation.DueDate, validation.Notes,
                validation.CaseLines, amendment.Reason, ct);
            if (amended.IsFailure)
                return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(amended.Error!);
            var valuesJson = PrescriptionJson.Serialize(validation.NormalizedValues);
            var displayJson = PrescriptionJson.Serialize(validation.DisplayValues);
            var schemaJson = original.SchemaSnapshotJson;
            var valuesHash = PrescriptionJson.Sha256Hex(valuesJson);
            var revision = maxRev + 1;
            created = new PrescriptionSubmission
            {
                SubmissionId = Guid.NewGuid(), OrgId = actor.OrgId, ClinicId = actor.ClinicId,
                CaseId = amendment.CaseId, TemplateId = original.TemplateId,
                TemplateVersionId = original.TemplateVersionId,
                TemplateVersionNumber = original.TemplateVersionNumber, RevisionNumber = revision,
                ParentSubmissionId = original.SubmissionId, RevisionReason = amendment.Reason,
                AmendmentRequestId = amendment.AmendmentRequestId, Status = "Submitted",
                PatientRef = validation.PatientRef!, Priority = validation.Priority,
                DueDate = validation.DueDate, ValuesJson = valuesJson, DisplayValuesJson = displayJson,
                SchemaSnapshotJson = schemaJson,
                ValidationSnapshotJson = PrescriptionJson.Serialize(new
                {
                    valid = true, validatedAtUtc = now, templateVersionId = original.TemplateVersionId,
                    schemaHash = schemaVersion.SchemaHash, valuesHash,
                    hiddenFieldCount = validation.HiddenFieldCount, caseLineCount = validation.CaseLines.Count,
                    amendmentRequestId = amendment.AmendmentRequestId
                }),
                ValuesHash = valuesHash, IdempotencyKey = key,
                SubmittedByMembershipId = actor.MembershipId, SubmittedAtUtc = now
            };
            await store.AddSubmissionAsync(created, ct);
            await AddSubmissionRowsAsync(created, schema, validation, now, ct);
            await LinkSubmissionAttachmentsAsync(actor, amendment.CaseId, validation, now, ct);
            amendment.Status = PrescriptionAmendmentStatuses.Submitted;
            amendment.ResolvedAtUtc = now;
            amendment.ResolvedByMembershipId = actor.MembershipId;
            amendment.AmendmentSubmissionId = created.SubmissionId;
            await store.UpdateAmendmentAsync(amendment, ct);
            await history.AddEventAsync(new CaseEvent
            {
                CaseEventId = Guid.NewGuid(), OrgId = actor.OrgId, CaseId = amendment.CaseId,
                Action = "prescription.amended", ActorMembershipId = actor.MembershipId,
                Detail = $"r{revision} amendment {amendment.AmendmentRequestId}", CreatedAtUtc = now
            }, ct);
            await audit.WriteAsync(actor.OrgId, "membership", actor.MembershipId.ToString(),
                "prescription.amendment-submitted", "prescription-submission", created.SubmissionId.ToString(),
                "success", detail: $"case {amendment.CaseId} r{revision}", ct: ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return PrescriptionOutcome<PrescriptionSubmissionDetails>.Fail(Errors.Conflict("Amendment changed concurrently; retry.")); }
            await tx.CommitAsync(ct);
        }
        await NotifyLabAsync(actor.OrgId, "prescription-amendment-submitted", created!.SubmissionId,
            amendment.CaseId, actor.MembershipId, new[] { "cases.update" }, ct);
        return PrescriptionOutcome<PrescriptionSubmissionDetails>.Ok(
            await BuildPortalSubmissionDetailsAsync(actor, created!, lang, ct));
    }

    private async Task NotifyLabAsync(
        Guid orgId, string eventType, Guid submissionId, Guid caseId, Guid actorMembershipId,
        IReadOnlyList<string> requiredPermissions, CancellationToken ct)
    {
        try
        {
            var staff = await collabStore.ListEligibleLabMembersAsync(orgId, requiredPermissions, ct);
            foreach (var member in staff)
                await notifications.CreateAsync(orgId, member.UserId, eventType, "case",
                    "prescription-submission", submissionId, caseId, actorMembershipId, ct,
                    dedupeKey: $"{eventType}:{submissionId:N}:{member.UserId:N}");
            await uow.SaveChangesAsync(ct);
        }
        catch { /* notification delivery is best-effort after commit */ }
    }

    private static string FormatIssues(List<PrescriptionValidationIssue> issues)
    {
        var joined = string.Join(" ", issues.Take(6).Select(i => $"[{i.Code}] {i.Message}"));
        if (issues.Count > 6) joined += $" (+{issues.Count - 6} more)";
        return joined.Length > 900 ? joined[..900] : joined;
    }
}

public sealed record PrescriptionPortalSubmissionDetailsPage(
    IReadOnlyList<PrescriptionSubmissionSummary> Items, int Total, int Page, int PageSize)
{
    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
