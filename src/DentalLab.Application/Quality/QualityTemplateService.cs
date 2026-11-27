// Batch87: versioned inspection templates. Lifecycle mirrors controlled
// documents (Draft → InReview → Approved → Released → Superseded →
// Archived); revisions are immutable checklist snapshots. Inspections
// stamp (TemplateId, RevisionNumber) at record time so history never
// shifts under them. Not a certification standard.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

/// <summary>Phase 35: a checklist item may carry a typed, sourced acceptance
/// criterion. Existing items remain backward-compatible as required checks.</summary>
public sealed record TemplateItem(
    string? Code, string Text, bool RequiresEvidence,
    string ResultType = "check", string? Unit = null, decimal? Min = null,
    decimal? Max = null, IReadOnlyList<string>? AllowedValues = null,
    string? Method = null, string? Source = null, bool Required = true);

public sealed record TemplateDetails(
    Guid TemplateId, string Title, string Category, string? Stage, string Status,
    Guid? CurrentRevisionId, int? CurrentRevisionNumber, int RevisionCount,
    Guid? SupersedesTemplateId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record TemplateRevisionDetails(
    Guid RevisionId, Guid TemplateId, int RevisionNumber, string Title,
    IReadOnlyList<TemplateItem> Items,
    Guid? SupersedesRevisionId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public static class TemplateItemParser
{
    private static readonly IReadOnlySet<string> ResultTypes = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase) { "check", "numeric", "categorical", "text", "document" };

    public static Result<IReadOnlyList<TemplateItem>> Parse(string? itemsJson)
    {
        if (string.IsNullOrWhiteSpace(itemsJson))
            return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("At least one checklist item is required."));
        JsonDocument doc;
        try { doc = JsonDocument.Parse(itemsJson); }
        catch (JsonException)
        { return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Items must be a JSON array.")); }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Items must be a JSON array."));
            var items = new List<TemplateItem>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object || items.Count >= 100)
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Provide 1-100 checklist objects."));
                var text = el.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString()?.Trim() : null;
                if (string.IsNullOrEmpty(text) || text.Length > 500)
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Each item needs text (1-500 characters)."));
                string? code = el.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String
                    ? c.GetString()?.Trim() : null;
                if (code is not null && code.Length > 32)
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Item codes are limited to 32 characters."));
                var req = el.TryGetProperty("requiresEvidence", out var r) && r.ValueKind is JsonValueKind.True;

                var resultType = "check";
                if (el.TryGetProperty("resultType", out var rt))
                {
                    if (rt.ValueKind != JsonValueKind.String)
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("resultType must be a string."));
                    resultType = rt.GetString()?.Trim().ToLowerInvariant() ?? "check";
                    if (!ResultTypes.Contains(resultType))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "resultType must be check, numeric, categorical, text, or document."));
                }
                string? unit = el.TryGetProperty("unit", out var u) && u.ValueKind == JsonValueKind.String
                    ? u.GetString()?.Trim() : null;
                if (unit is { Length: > 16 })
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion unit is limited to 16 characters."));
                decimal? min = null, max = null;
                if (el.TryGetProperty("min", out var mn) && mn.ValueKind != JsonValueKind.Null)
                {
                    if (mn.ValueKind != JsonValueKind.Number || !mn.TryGetDecimal(out var m))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion min must be a number."));
                    min = m;
                }
                if (el.TryGetProperty("max", out var mx) && mx.ValueKind != JsonValueKind.Null)
                {
                    if (mx.ValueKind != JsonValueKind.Number || !mx.TryGetDecimal(out var m))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion max must be a number."));
                    max = m;
                }
                if (min.HasValue && max.HasValue && min > max)
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion min cannot exceed max."));
                List<string>? allowed = null;
                if (el.TryGetProperty("allowedValues", out var av)
                    && av.ValueKind != JsonValueKind.Null)
                {
                    if (av.ValueKind != JsonValueKind.Array)
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("allowedValues must be an array."));
                    allowed = [];
                    foreach (var a in av.EnumerateArray())
                    {
                        if (a.ValueKind != JsonValueKind.String)
                            return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("allowedValues must contain strings."));
                        var value = a.GetString()?.Trim();
                        if (string.IsNullOrEmpty(value) || value.Length > 100)
                            return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Allowed values must be 1-100 characters."));
                        allowed.Add(value);
                    }
                    if (allowed.Count is < 1 or > 50)
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Provide 1-50 allowed values."));
                    allowed = allowed.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                }
                string? method = el.TryGetProperty("method", out var me) && me.ValueKind == JsonValueKind.String
                    ? me.GetString()?.Trim() : null;
                if (method is { Length: > 500 })
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion method is limited to 500 characters."));
                string? source = el.TryGetProperty("source", out var so) && so.ValueKind == JsonValueKind.String
                    ? so.GetString()?.Trim() : null;
                if (source is { Length: > 500 })
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("Criterion source is limited to 500 characters."));
                var required = true;
                if (el.TryGetProperty("required", out var rq))
                {
                    if (rq.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("required must be true or false."));
                    required = rq.ValueKind == JsonValueKind.True;
                }
                if (resultType == "numeric")
                {
                    if (string.IsNullOrWhiteSpace(unit))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "A numeric criterion requires a unit."));
                    if (!min.HasValue && !max.HasValue)
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "A numeric criterion requires min and/or max."));
                    if (string.IsNullOrWhiteSpace(source))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "A numeric criterion requires a named approved source."));
                }
                if (resultType == "categorical")
                {
                    if (allowed is null || allowed.Count == 0)
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "A categorical criterion requires allowedValues."));
                    if (string.IsNullOrWhiteSpace(source))
                        return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                            "A categorical criterion requires a named approved source."));
                }
                if ((resultType is "check" or "text" or "document")
                    && (min.HasValue || max.HasValue || allowed is not null || unit is not null))
                    return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation(
                        "Numeric/unit/allowed fields are only valid for numeric or categorical criteria."));
                items.Add(new TemplateItem(code, text, req, resultType, unit, min, max,
                    allowed, method, source, required));
            }
            if (items.Count == 0)
                return Result<IReadOnlyList<TemplateItem>>.Fail(Errors.Validation("At least one checklist item is required."));
            return Result<IReadOnlyList<TemplateItem>>.Ok(items);
        }
    }

    public static string Serialize(IReadOnlyList<TemplateItem> items) =>
        JsonSerializer.Serialize(items.Select(i => new
        {
            code = i.Code, text = i.Text, requiresEvidence = i.RequiresEvidence,
            resultType = i.ResultType, unit = i.Unit, min = i.Min, max = i.Max,
            allowedValues = i.AllowedValues, method = i.Method, source = i.Source,
            required = i.Required
        }));
}

public sealed class QualityTemplateService(
    IQualityTemplateStore templates,
    IQualityTemplateRevisionStore revisions,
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

    public async Task<Result<IReadOnlyList<TemplateDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? category, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<TemplateDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<TemplateDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        category = BlankToNull(category);
        if (category is not null && category.Length > 64)
            return Result<IReadOnlyList<TemplateDetails>>.Fail(Errors.Validation("Category is limited to 64 characters."));
        var rows = await templates.SearchAsync(ctx.OrgId, query, category, 50, ct);
        return Result<IReadOnlyList<TemplateDetails>>.Ok(await ToDetailsAsync(rows, ct));
    }

    public async Task<Result<TemplateDetails>> GetAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        return Result<TemplateDetails>.Ok((await ToDetailsAsync([row], ct)).Single());
    }

    public async Task<Result<IReadOnlyList<TemplateRevisionDetails>>> ListRevisionsAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<TemplateRevisionDetails>>.Fail(Errors.Forbidden());
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<TemplateRevisionDetails>>.Fail(Errors.NotFound("template", templateId.ToString()));
        var revs = await revisions.ListForTemplateAsync(ctx.OrgId, templateId, ct);
        return Result<IReadOnlyList<TemplateRevisionDetails>>.Ok(revs.Select(ToRevisionDetails).ToList());
    }

    public async Task<Result<TemplateDetails>> CreateAsync(
        MembershipContext ctx, string title, string? category, string? stage, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200)
            return Result<TemplateDetails>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        category = BlankToNull(category) ?? "General";
        if (category.Length > 64)
            return Result<TemplateDetails>.Fail(Errors.Validation("Category is limited to 64 characters."));
        stage = BlankToNull(stage);
        if (stage is not null && stage.Length > 64)
            return Result<TemplateDetails>.Fail(Errors.Validation("Stage is limited to 64 characters."));
        if (await templates.GetByTitleAsync(ctx.OrgId, title, ct) is not null)
            return Result<TemplateDetails>.Fail(Errors.Conflict($"A template titled '{title}' already exists."));
        var row = new QualityTemplate
        {
            TemplateId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Title = title,
            Category = category,
            Stage = stage,
            Status = QualityTemplateStatus.Draft,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await templates.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TemplateDetails>.Fail(Errors.Conflict($"A template titled '{title}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.template.created",
            "quality-template", row.TemplateId.ToString(), "success", detail: title, ct: ct);
        return Result<TemplateDetails>.Ok((await ToDetailsAsync([row], ct)).Single());
    }

    public async Task<Result<TemplateRevisionDetails>> AddRevisionAsync(
        MembershipContext ctx, Guid templateId, string? title, string itemsJson, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<TemplateRevisionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateRevisionDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateRevisionDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status is QualityTemplateStatus.Superseded or QualityTemplateStatus.Archived)
            return Result<TemplateRevisionDetails>.Fail(Errors.Conflict(
                $"No new revisions on a {row.Status} template."));
        title = BlankToNull(title) ?? row.Title;
        if (title.Length > 200)
            return Result<TemplateRevisionDetails>.Fail(Errors.Validation("Title is limited to 200 characters."));
        var parsed = TemplateItemParser.Parse(itemsJson);
        if (parsed.IsFailure) return Result<TemplateRevisionDetails>.Fail(parsed.Error);
        var existing = await revisions.ListForTemplateAsync(ctx.OrgId, templateId, ct);
        var next = existing.Count == 0 ? 1 : existing.Max(r => r.RevisionNumber) + 1;
        var rev = new QualityTemplateRevision
        {
            RevisionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            TemplateId = templateId,
            RevisionNumber = next,
            Title = title,
            ItemsJson = TemplateItemParser.Serialize(parsed.Value),
            SupersedesRevisionId = row.CurrentRevisionId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await revisions.AddAsync(rev, ct);
        row.CurrentRevisionId = rev.RevisionId;
        if (row.Status is QualityTemplateStatus.Approved or QualityTemplateStatus.Released or QualityTemplateStatus.InReview)
            row.Status = QualityTemplateStatus.Draft;
        await templates.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TemplateRevisionDetails>.Fail(Errors.Conflict("Template changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.template.revised",
            "quality-template", templateId.ToString(), "success", detail: $"r{next}", ct: ct);
        return Result<TemplateRevisionDetails>.Ok(ToRevisionDetails(rev));
    }

    public async Task<Result<TemplateDetails>> SubmitAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default) =>
        await TransitionAsync(ctx, templateId, QualityTemplateStatus.Draft, QualityTemplateStatus.InReview,
            "quality.inspect", "quality.template.submitted", ct);

    public async Task<Result<TemplateDetails>> ApproveAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status != QualityTemplateStatus.InReview)
            return Result<TemplateDetails>.Fail(Errors.Conflict($"Only a template in review can be approved (current: {row.Status})."));
        if (row.CurrentRevisionId is null)
            return Result<TemplateDetails>.Fail(Errors.Validation("A template needs at least one revision before approval."));
        return await SetStatusAsync(ctx, row, QualityTemplateStatus.Approved, "quality.template.approved", ct);
    }

    public async Task<Result<TemplateDetails>> ReleaseAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status != QualityTemplateStatus.Approved)
            return Result<TemplateDetails>.Fail(Errors.Conflict($"Only an approved template can be released (current: {row.Status})."));
        return await SetStatusAsync(ctx, row, QualityTemplateStatus.Released, "quality.template.released", ct);
    }

    public async Task<Result<TemplateDetails>> RequestChangesAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default) =>
        await TransitionAsync(ctx, templateId, QualityTemplateStatus.InReview, QualityTemplateStatus.Draft,
            "quality.inspect", "quality.template.changes-requested", ct);

    public async Task<Result<TemplateDetails>> SupersedeAsync(
        MembershipContext ctx, Guid templateId, Guid supersedingTemplateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status != QualityTemplateStatus.Released)
            return Result<TemplateDetails>.Fail(Errors.Conflict($"Only a released template can be superseded (current: {row.Status})."));
        if (supersedingTemplateId == templateId)
            return Result<TemplateDetails>.Fail(Errors.Validation("A template cannot supersede itself."));
        var next = await templates.GetAsync(supersedingTemplateId, ct);
        if (next is null || next.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", supersedingTemplateId.ToString()));
        if (next.Status == QualityTemplateStatus.Archived)
            return Result<TemplateDetails>.Fail(Errors.Conflict("An archived template cannot supersede."));
        row.Status = QualityTemplateStatus.Superseded;
        next.SupersedesTemplateId = templateId;
        await templates.UpdateAsync(row, ct);
        await templates.UpdateAsync(next, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TemplateDetails>.Fail(Errors.Conflict("Template changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.template.superseded",
            "quality-template", templateId.ToString(), "success", detail: supersedingTemplateId.ToString(), ct: ct);
        return Result<TemplateDetails>.Ok((await ToDetailsAsync([row], ct)).Single());
    }

    public async Task<Result<TemplateDetails>> ArchiveAsync(
        MembershipContext ctx, Guid templateId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status == QualityTemplateStatus.Archived)
            return Result<TemplateDetails>.Fail(Errors.Conflict("The template is already archived."));
        return await SetStatusAsync(ctx, row, QualityTemplateStatus.Archived, "quality.template.archived", ct);
    }

    private async Task<Result<TemplateDetails>> TransitionAsync(
        MembershipContext ctx, Guid templateId, QualityTemplateStatus from, QualityTemplateStatus to,
        string perm, string auditAction, CancellationToken ct)
    {
        if (!ctx.Has(perm)) return Result<TemplateDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TemplateDetails>.Fail(writable.Error);
        var row = await templates.GetAsync(templateId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<TemplateDetails>.Fail(Errors.NotFound("template", templateId.ToString()));
        if (row.Status != from)
            return Result<TemplateDetails>.Fail(Errors.Conflict($"Transition requires status {from} (current: {row.Status})."));
        if (to == QualityTemplateStatus.InReview && row.CurrentRevisionId is null)
            return Result<TemplateDetails>.Fail(Errors.Validation("A template needs at least one revision before review."));
        return await SetStatusAsync(ctx, row, to, auditAction, ct);
    }

    private async Task<Result<TemplateDetails>> SetStatusAsync(
        MembershipContext ctx, QualityTemplate row, QualityTemplateStatus status, string auditAction, CancellationToken ct)
    {
        row.Status = status;
        await templates.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TemplateDetails>.Fail(Errors.Conflict("Template changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "quality-template", row.TemplateId.ToString(), "success", ct: ct);
        return Result<TemplateDetails>.Ok((await ToDetailsAsync([row], ct)).Single());
    }

    private async Task<List<TemplateDetails>> ToDetailsAsync(IReadOnlyList<QualityTemplate> rows, CancellationToken ct)
    {
        var out_ = new List<TemplateDetails>();
        foreach (var r in rows)
        {
            var revs = await revisions.ListForTemplateAsync(r.OrgId, r.TemplateId, ct);
            var cur = revs.FirstOrDefault(x => x.RevisionId == r.CurrentRevisionId);
            out_.Add(new TemplateDetails(
                r.TemplateId, r.Title, r.Category, r.Stage, r.Status.ToString(),
                r.CurrentRevisionId, cur?.RevisionNumber, revs.Count,
                r.SupersedesTemplateId, r.CreatedByMembershipId, r.CreatedAtUtc));
        }
        return out_;
    }

    internal static TemplateRevisionDetails ToRevisionDetails(QualityTemplateRevision r)
    {
        var items = TemplateItemParser.Parse(r.ItemsJson);
        return new TemplateRevisionDetails(
            r.RevisionId, r.TemplateId, r.RevisionNumber, r.Title,
            items.IsSuccess ? items.Value : [],
            r.SupersedesRevisionId, r.CreatedByMembershipId, r.CreatedAtUtc);
    }
}
