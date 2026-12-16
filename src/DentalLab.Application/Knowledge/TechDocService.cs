// Batch85: controlled technical documents. A document is an identity +
// lifecycle state; revisions are immutable snapshots (upload never implies
// verification). Verification is an explicit human act per revision.
// Restricted-access docs are invisible to read-only members (blind 404).

using DentalLab.Application.Audit;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Knowledge;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Knowledge;

public sealed record TechDocDetails(
    Guid DocId, string Title, string Type, string Access, string Status,
    Guid? CurrentRevisionId, int? CurrentRevisionNumber, string? CurrentVerification,
    Guid? SupersedesDocId, Guid? ReviewerMembershipId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record TechDocRevisionDetails(
    Guid RevisionId, Guid DocId, int RevisionNumber, string Title,
    Guid? AssetId, string? AssetFileName, string? AssetSha256,
    string? ExternalUrl, string SourceType, string? SourceUrl,
    DateTimeOffset? RetrievedAtUtc, DateOnly? PublicationDate, string? Language,
    string Verification, Guid? VerifiedByMembershipId, DateTimeOffset? VerifiedAtUtc,
    string? LicenseNote, string? Reason, Guid? SupersedesRevisionId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record TechDocStepDetails(Guid StepId, int Position, string Text);

public sealed record TechDocLinkDetails(
    Guid LinkId, Guid DocId, string TargetKind, Guid TargetId, string TargetLabel,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record TechDocFull(
    TechDocDetails Doc,
    IReadOnlyList<TechDocRevisionDetails> Revisions,
    IReadOnlyList<TechDocStepDetails> CurrentSteps,
    IReadOnlyList<TechDocLinkDetails> Links);

public sealed class TechDocService(
    ITechDocStore docs,
    ITechDocRevisionStore revisions,
    ITechDocStepStore steps,
    ITechDocLinkStore links,
    IManufacturerStore manufacturers,
    IKnowledgeProductStore productStore,
    IAssetStore assets,
    IInventoryItemStore items,
    IEquipmentStore equipment,
    ICatalogStore catalog,
    IMembershipStore memberships,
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

    private static bool CanSeeRestricted(MembershipContext ctx) =>
        ctx.Has("knowledge.manage") || ctx.Has("knowledge.verify") || ctx.Has("knowledge.approve");

    private static bool TryParseType(string? v, out TechDocType type) =>
        Enum.TryParse(v, ignoreCase: true, out type) && Enum.IsDefined(type);

    private static bool TryParseAccess(string? v, out TechDocAccess access) =>
        Enum.TryParse(v, ignoreCase: true, out access) && Enum.IsDefined(access);

    private static bool TryParseStatus(string? v, out TechDocStatus status) =>
        Enum.TryParse(v, ignoreCase: true, out status) && Enum.IsDefined(status);

    private static bool TryParseSource(string? v, out DocSourceType source) =>
        Enum.TryParse(v, ignoreCase: true, out source) && Enum.IsDefined(source);

    private static bool TryParseKind(string? v, out DocTargetKind kind) =>
        Enum.TryParse(v, ignoreCase: true, out kind) && Enum.IsDefined(kind);

    private async Task<Result<TechDocument>> LoadVisibleAsync(MembershipContext ctx, Guid docId, CancellationToken ct)
    {
        var doc = await docs.GetAsync(docId, ct);
        if (doc is null || doc.OrgId != ctx.OrgId)
            return Result<TechDocument>.Fail(Errors.NotFound("document", docId.ToString()));
        if (doc.Access == TechDocAccess.Restricted && !CanSeeRestricted(ctx))
            return Result<TechDocument>.Fail(Errors.NotFound("document", docId.ToString()));
        if (!CanSeeRestricted(ctx) && doc.Status != TechDocStatus.Released)
            return Result<TechDocument>.Fail(Errors.NotFound("document", docId.ToString()));
        return Result<TechDocument>.Ok(doc);
    }

    private async Task<TechDocRevisionDetails> ToRevisionDetailsAsync(TechDocRevision r, CancellationToken ct)
    {
        string? fileName = null;
        string? sha = null;
        if (r.AssetId.HasValue)
        {
            var asset = await assets.GetAsync(r.AssetId.Value, ct);
            if (asset is not null)
            {
                fileName = asset.FileName;
                sha = asset.Sha256;
            }
        }
        return new TechDocRevisionDetails(
            r.RevisionId, r.DocId, r.RevisionNumber, r.Title, r.AssetId, fileName, sha,
            r.ExternalUrl, r.SourceType.ToString(), r.SourceUrl, r.RetrievedAtUtc,
            r.PublicationDate, r.Language, r.Verification.ToString(), r.VerifiedByMembershipId,
            r.VerifiedAtUtc, r.LicenseNote, r.Reason, r.SupersedesRevisionId,
            r.CreatedByMembershipId, r.CreatedAtUtc);
    }

    private async Task<string> TargetLabelAsync(Guid orgId, DocTargetKind kind, Guid targetId, CancellationToken ct) =>
        kind switch
        {
            DocTargetKind.InventoryItem => await items.GetAsync(targetId, ct) is { } i && i.OrgId == orgId
                ? $"{i.Sku} · {i.Name}" : "?",
            DocTargetKind.Equipment => await equipment.GetAsync(targetId, ct) is { } e && e.OrgId == orgId
                ? $"{e.Name} · {e.Serial}" : "?",
            DocTargetKind.CatalogItem => await catalog.GetAsync(targetId, ct) is { } c && c.OrgId == orgId
                ? $"{c.Code} · {c.Name}" : "?",
            DocTargetKind.ProcedureDoc => await docs.GetAsync(targetId, ct) is { } d && d.OrgId == orgId
                ? d.Title : "?",
            _ => "?"
        };

    private async Task<TechDocLinkDetails> ToLinkDetailsAsync(TechDocLink l, CancellationToken ct) => new(
        l.LinkId, l.DocId, l.TargetKind.ToString(), l.TargetId,
        await TargetLabelAsync(l.OrgId, l.TargetKind, l.TargetId, ct),
        l.CreatedByMembershipId, l.CreatedAtUtc);

    public async Task<Result<TechDocFull>> GetAsync(MembershipContext ctx, Guid docId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<TechDocFull>.Fail(Errors.Forbidden());
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocFull>.Fail(loaded.Error);
        var doc = loaded.Value;
        var revs = await revisions.ListForDocAsync(ctx.OrgId, docId, ct);
        var details = new List<TechDocRevisionDetails>();
        foreach (var r in revs) details.Add(await ToRevisionDetailsAsync(r, ct));
        var currentSteps = new List<TechDocStepDetails>();
        if (doc.CurrentRevisionId.HasValue)
        {
            var srows = await steps.ListForRevisionAsync(ctx.OrgId, doc.CurrentRevisionId.Value, ct);
            currentSteps.AddRange(srows.Select(s => new TechDocStepDetails(s.StepId, s.Position, s.Text)));
        }
        var lrows = await links.ListForDocAsync(ctx.OrgId, docId, ct);
        var ldetails = new List<TechDocLinkDetails>();
        foreach (var l in lrows) ldetails.Add(await ToLinkDetailsAsync(l, ct));
        return Result<TechDocFull>.Ok(new TechDocFull(ToDetails(doc, revs), details, currentSteps, ldetails));
    }

    public async Task<Result<IReadOnlyList<TechDocDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? type, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        TechDocType? t = null;
        if (BlankToNull(type) is not null)
        {
            if (!TryParseType(type, out var parsed))
                return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Validation("Unknown document type."));
            t = parsed;
        }
        TechDocStatus? s = null;
        if (BlankToNull(status) is not null)
        {
            if (!TryParseStatus(status, out var parsed))
                return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Validation("Unknown document status."));
            s = parsed;
        }
        var rows = await docs.SearchAsync(ctx.OrgId, query, t, s, null, 50, ct);
        if (!CanSeeRestricted(ctx)) rows = rows.Where(d => d.Status == TechDocStatus.Released && d.Access == TechDocAccess.Internal).ToList();
        else if (s is null) rows = rows.Where(d => d.Status != TechDocStatus.Archived).ToList();
        else if (s == TechDocStatus.Archived) { /* explicit archive listing */ }
        var details = new List<TechDocDetails>();
        foreach (var d in rows)
        {
            var revs = await revisions.ListForDocAsync(ctx.OrgId, d.DocId, ct);
            details.Add(ToDetails(d, revs));
        }
        return Result<IReadOnlyList<TechDocDetails>>.Ok(details);
    }

    public async Task<Result<IReadOnlyList<TechDocDetails>>> VerificationQueueAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Forbidden());
        if (!CanSeeRestricted(ctx))
            return Result<IReadOnlyList<TechDocDetails>>.Fail(Errors.Forbidden());
        var rows = await docs.ListVerificationQueueAsync(ctx.OrgId, 50, ct);
        var details = new List<TechDocDetails>();
        foreach (var d in rows)
        {
            var revs = await revisions.ListForDocAsync(ctx.OrgId, d.DocId, ct);
            details.Add(ToDetails(d, revs));
        }
        return Result<IReadOnlyList<TechDocDetails>>.Ok(details);
    }

    public async Task<Result<TechDocDetails>> CreateAsync(
        MembershipContext ctx, string title, string type, string access,
        Guid? supersedesDocId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200)
            return Result<TechDocDetails>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        if (!TryParseType(type, out var t))
            return Result<TechDocDetails>.Fail(Errors.Validation("Unknown document type."));
        if (!TryParseAccess(access, out var a))
            return Result<TechDocDetails>.Fail(Errors.Validation("Access must be Internal or Restricted."));
        if (supersedesDocId.HasValue)
        {
            var prior = await docs.GetAsync(supersedesDocId.Value, ct);
            if (prior is null || prior.OrgId != ctx.OrgId)
                return Result<TechDocDetails>.Fail(Errors.NotFound("document", supersedesDocId.Value.ToString()));
            if (prior.Status == TechDocStatus.Archived)
                return Result<TechDocDetails>.Fail(Errors.Conflict("An archived document cannot be superseded by reference."));
        }
        if (await docs.GetByTitleAsync(ctx.OrgId, title, t.ToString(), ct) is not null)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"A '{t}' document titled '{title}' already exists."));
        var doc = new TechDocument
        {
            DocId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Title = title,
            Type = t,
            Access = a,
            Status = TechDocStatus.Draft,
            SupersedesDocId = supersedesDocId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await docs.AddAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.created",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: title, ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, null));
    }

    public async Task<Result<TechDocDetails>> UpdateAsync(
        MembershipContext ctx, Guid docId, string title, string type, string access, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status is TechDocStatus.Approved or TechDocStatus.Released or TechDocStatus.Superseded or TechDocStatus.Archived)
            return Result<TechDocDetails>.Fail(Errors.Conflict(
                $"A {doc.Status} document is frozen; record a new revision or supersede it instead."));
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200)
            return Result<TechDocDetails>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        if (!TryParseType(type, out var t))
            return Result<TechDocDetails>.Fail(Errors.Validation("Unknown document type."));
        if (!TryParseAccess(access, out var a))
            return Result<TechDocDetails>.Fail(Errors.Validation("Access must be Internal or Restricted."));
        if ((!string.Equals(doc.Title, title, StringComparison.Ordinal) || doc.Type != t)
            && await docs.GetByTitleAsync(ctx.OrgId, title, t.ToString(), ct) is { } clash && clash.DocId != docId)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"A '{t}' document titled '{title}' already exists."));
        doc.Title = title;
        doc.Type = t;
        doc.Access = a;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.updated",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: title, ct: ct);
        var revs = await revisions.ListForDocAsync(ctx.OrgId, docId, ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, revs));
    }

    public async Task<Result<TechDocRevisionDetails>> AddRevisionAsync(
        MembershipContext ctx, Guid docId, Guid? assetId, string? externalUrl,
        string sourceType, string? sourceUrl, DateOnly? publicationDate, string? language,
        string? licenseNote, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocRevisionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocRevisionDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocRevisionDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status is TechDocStatus.Superseded or TechDocStatus.Archived)
            return Result<TechDocRevisionDetails>.Fail(Errors.Conflict(
                $"No new revisions on a {doc.Status} document."));
        externalUrl = BlankToNull(externalUrl);
        if (assetId.HasValue == externalUrl is not null)
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation(
                "Provide exactly one source: an uploaded file or an external URL."));
        if (assetId.HasValue)
        {
            var asset = await assets.GetAsync(assetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<TechDocRevisionDetails>.Fail(Errors.NotFound("asset", assetId.Value.ToString()));
        }
        if (externalUrl is not null && (externalUrl.Length > 2000 ||
            !Uri.TryCreate(externalUrl, UriKind.Absolute, out var eu) ||
            (eu.Scheme != Uri.UriSchemeHttp && eu.Scheme != Uri.UriSchemeHttps)))
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation(
                "External URL must be an absolute http(s) URL (max 2000 characters)."));
        if (!TryParseSource(sourceType, out var st))
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation("Unknown source type."));
        sourceUrl = BlankToNull(sourceUrl);
        if (sourceUrl is not null && (sourceUrl.Length > 2000 || !Uri.TryCreate(sourceUrl, UriKind.Absolute, out _)))
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation(
                "Source URL must be an absolute URL (max 2000 characters) when provided."));
        language = BlankToNull(language);
        if (language is not null && language.Length > 16)
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation("Language is limited to 16 characters."));
        licenseNote = BlankToNull(licenseNote);
        if (licenseNote is not null && licenseNote.Length > 500)
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation("License note is limited to 500 characters."));
        reason = BlankToNull(reason);
        if (reason is not null && reason.Length > 1000)
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation("Reason is limited to 1000 characters."));
        var existing = await revisions.ListForDocAsync(ctx.OrgId, docId, ct);
        var next = existing.Count == 0 ? 1 : existing.Max(r => r.RevisionNumber) + 1;
        var rev = new TechDocRevision
        {
            RevisionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            DocId = docId,
            RevisionNumber = next,
            Title = doc.Title,
            AssetId = assetId,
            ExternalUrl = externalUrl,
            SourceType = st,
            SourceUrl = sourceUrl,
            RetrievedAtUtc = sourceUrl is not null || externalUrl is not null ? clock.UtcNow : null,
            PublicationDate = publicationDate,
            Language = language,
            Verification = DocVerification.Unverified,
            LicenseNote = licenseNote,
            Reason = reason,
            SupersedesRevisionId = doc.CurrentRevisionId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await revisions.AddAsync(rev, ct);
        doc.CurrentRevisionId = rev.RevisionId;
        if (doc.Status is TechDocStatus.Approved or TechDocStatus.Released or TechDocStatus.InReview)
            doc.Status = TechDocStatus.Draft;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocRevisionDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.revision.created",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: $"r{next}", ct: ct);
        return Result<TechDocRevisionDetails>.Ok(await ToRevisionDetailsAsync(rev, ct));
    }

    public async Task<Result<TechDocDetails>> SubmitAsync(
        MembershipContext ctx, Guid docId, Guid? reviewerMembershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status != TechDocStatus.Draft)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"Only a draft can be submitted (current: {doc.Status})."));
        if (doc.CurrentRevisionId is null)
            return Result<TechDocDetails>.Fail(Errors.Validation("A document needs at least one revision before review."));
        if (reviewerMembershipId.HasValue)
        {
            var member = await memberships.GetAsync(reviewerMembershipId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<TechDocDetails>.Fail(Errors.Validation("Reviewer must be an active member of this organization."));
            doc.ReviewerMembershipId = member.MembershipId;
        }
        var current = await revisions.GetAsync(doc.CurrentRevisionId.Value, ct);
        if (current is not null && current.OrgId == ctx.OrgId &&
            current.Verification is DocVerification.Unverified or DocVerification.Rejected)
        {
            current.Verification = DocVerification.PendingVerification;
            await revisions.UpdateAsync(current, ct);
        }
        doc.Status = TechDocStatus.InReview;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.submitted",
            "knowledge-doc", doc.DocId.ToString(), "success", ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, await revisions.ListForDocAsync(ctx.OrgId, docId, ct)));
    }

    public async Task<Result<TechDocRevisionDetails>> VerifyAsync(
        MembershipContext ctx, Guid revisionId, string decision, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.verify")) return Result<TechDocRevisionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocRevisionDetails>.Fail(writable.Error);
        var rev = await revisions.GetAsync(revisionId, ct);
        if (rev is null || rev.OrgId != ctx.OrgId)
            return Result<TechDocRevisionDetails>.Fail(Errors.NotFound("revision", revisionId.ToString()));
        var loaded = await LoadVisibleAsync(ctx, rev.DocId, ct);
        if (loaded.IsFailure) return Result<TechDocRevisionDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status is TechDocStatus.Released or TechDocStatus.Superseded or TechDocStatus.Archived)
            return Result<TechDocRevisionDetails>.Fail(Errors.Conflict(
                $"A {doc.Status} document's revisions are frozen."));
        var wantVerified = string.Equals(decision, "Verified", StringComparison.OrdinalIgnoreCase);
        var wantRejected = string.Equals(decision, "Rejected", StringComparison.OrdinalIgnoreCase);
        if (!wantVerified && !wantRejected)
            return Result<TechDocRevisionDetails>.Fail(Errors.Validation("Decision must be Verified or Rejected."));
        if (rev.Verification is DocVerification.Verified or DocVerification.Rejected)
            return Result<TechDocRevisionDetails>.Fail(Errors.Conflict(
                $"Revision r{rev.RevisionNumber} is already {rev.Verification}; it cannot be re-decided."));
        rev.Verification = wantVerified ? DocVerification.Verified : DocVerification.Rejected;
        rev.VerifiedByMembershipId = ctx.MembershipId;
        rev.VerifiedAtUtc = clock.UtcNow;
        await revisions.UpdateAsync(rev, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocRevisionDetails>.Fail(Errors.Conflict("Revision changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.revision.verified",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: $"r{rev.RevisionNumber}={rev.Verification}", ct: ct);
        return Result<TechDocRevisionDetails>.Ok(await ToRevisionDetailsAsync(rev, ct));
    }

    public async Task<Result<TechDocDetails>> ApproveAsync(
        MembershipContext ctx, Guid docId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.approve")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status != TechDocStatus.InReview)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"Only a document in review can be approved (current: {doc.Status})."));
        var revs = await revisions.ListForDocAsync(ctx.OrgId, docId, ct);
        var current = revs.FirstOrDefault(r => r.RevisionId == doc.CurrentRevisionId);
        if (current is null)
            return Result<TechDocDetails>.Fail(Errors.Validation("A document needs a current revision before approval."));
        if (current.Verification != DocVerification.Verified)
            return Result<TechDocDetails>.Fail(Errors.Conflict(
                $"The current revision must be verified before approval (current: {current.Verification})."));
        doc.Status = TechDocStatus.Approved;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.approved",
            "knowledge-doc", doc.DocId.ToString(), "success", ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, revs));
    }

    public async Task<Result<TechDocDetails>> ReleaseAsync(
        MembershipContext ctx, Guid docId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.approve")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status != TechDocStatus.Approved)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"Only an approved document can be released (current: {doc.Status})."));
        doc.Status = TechDocStatus.Released;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.released",
            "knowledge-doc", doc.DocId.ToString(), "success", ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, await revisions.ListForDocAsync(ctx.OrgId, docId, ct)));
    }

    public async Task<Result<TechDocDetails>> RequestChangesAsync(
        MembershipContext ctx, Guid docId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status != TechDocStatus.InReview)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"Only a document in review can be sent back (current: {doc.Status})."));
        doc.Status = TechDocStatus.Draft;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.changes-requested",
            "knowledge-doc", doc.DocId.ToString(), "success", ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, await revisions.ListForDocAsync(ctx.OrgId, docId, ct)));
    }

    public async Task<Result<TechDocDetails>> SupersedeAsync(
        MembershipContext ctx, Guid docId, Guid supersedingDocId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status != TechDocStatus.Released)
            return Result<TechDocDetails>.Fail(Errors.Conflict($"Only a released document can be superseded (current: {doc.Status})."));
        if (supersedingDocId == docId)
            return Result<TechDocDetails>.Fail(Errors.Validation("A document cannot supersede itself."));
        var next = await docs.GetAsync(supersedingDocId, ct);
        if (next is null || next.OrgId != ctx.OrgId)
            return Result<TechDocDetails>.Fail(Errors.NotFound("document", supersedingDocId.ToString()));
        if (next.Status == TechDocStatus.Archived)
            return Result<TechDocDetails>.Fail(Errors.Conflict("An archived document cannot supersede."));
        doc.Status = TechDocStatus.Superseded;
        next.SupersedesDocId = docId;
        await docs.UpdateAsync(doc, ct);
        await docs.UpdateAsync(next, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.superseded",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: supersedingDocId.ToString(), ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, await revisions.ListForDocAsync(ctx.OrgId, docId, ct)));
    }

    public async Task<Result<TechDocDetails>> ArchiveAsync(
        MembershipContext ctx, Guid docId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status == TechDocStatus.Archived)
            return Result<TechDocDetails>.Fail(Errors.Conflict("The document is already archived."));
        doc.Status = TechDocStatus.Archived;
        await docs.UpdateAsync(doc, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocDetails>.Fail(Errors.Conflict("Document changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.doc.archived",
            "knowledge-doc", doc.DocId.ToString(), "success", ct: ct);
        return Result<TechDocDetails>.Ok(ToDetails(doc, await revisions.ListForDocAsync(ctx.OrgId, docId, ct)));
    }

    public async Task<Result<IReadOnlyList<TechDocStepDetails>>> SetStepsAsync(
        MembershipContext ctx, Guid revisionId, IReadOnlyList<string> stepTexts, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IReadOnlyList<TechDocStepDetails>>.Fail(writable.Error);
        var rev = await revisions.GetAsync(revisionId, ct);
        if (rev is null || rev.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.NotFound("revision", revisionId.ToString()));
        var loaded = await LoadVisibleAsync(ctx, rev.DocId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<TechDocStepDetails>>.Fail(loaded.Error);
        if (loaded.Value.Status is not (TechDocStatus.Draft or TechDocStatus.InReview))
            return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Conflict(
                $"Steps can only be edited while the document is a draft or in review (current: {loaded.Value.Status})."));
        var doc = loaded.Value;
        if (rev.RevisionId != doc.CurrentRevisionId)
            return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Conflict(
                "Steps can only be edited on the current revision; cut a new revision first."));
        // Any content change invalidates a prior verification decision:
        // steps edited after Verify must be re-verified before Approve.
        if (rev.Verification is DocVerification.Verified or DocVerification.Rejected)
        {
            rev.Verification = doc.Status == TechDocStatus.InReview
                ? DocVerification.PendingVerification
                : DocVerification.Unverified;
            rev.VerifiedByMembershipId = null;
            rev.VerifiedAtUtc = null;
            await revisions.UpdateAsync(rev, ct);
        }
        if (stepTexts is null || stepTexts.Count is < 1 or > 100)
            return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Validation("Provide 1-100 steps."));
        var cleaned = new List<string>();
        foreach (var s in stepTexts)
        {
            var text = (s ?? string.Empty).Trim();
            if (text.Length is < 1 or > 2000)
                return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Validation("Each step is required (1-2000 characters)."));
            cleaned.Add(text);
        }
        await steps.ClearForRevisionAsync(ctx.OrgId, revisionId, ct);
        for (var i = 0; i < cleaned.Count; i++)
            await steps.AddAsync(new TechDocStep
            {
                StepId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                DocId = rev.DocId,
                RevisionId = revisionId,
                Position = i + 1,
                Text = cleaned[i]
            }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<IReadOnlyList<TechDocStepDetails>>.Fail(Errors.Conflict("Steps changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.steps.set",
            "knowledge-doc", rev.DocId.ToString(), "success", detail: $"{cleaned.Count} step(s)", ct: ct);
        var rows = await steps.ListForRevisionAsync(ctx.OrgId, revisionId, ct);
        return Result<IReadOnlyList<TechDocStepDetails>>.Ok(
            rows.Select(s => new TechDocStepDetails(s.StepId, s.Position, s.Text)).ToList());
    }

    public async Task<Result<TechDocLinkDetails>> AddLinkAsync(
        MembershipContext ctx, Guid docId, string targetKind, Guid targetId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<TechDocLinkDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechDocLinkDetails>.Fail(writable.Error);
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result<TechDocLinkDetails>.Fail(loaded.Error);
        var doc = loaded.Value;
        if (doc.Status == TechDocStatus.Archived)
            return Result<TechDocLinkDetails>.Fail(Errors.Conflict("Links cannot be added to an archived document."));
        if (!TryParseKind(targetKind, out var kind))
            return Result<TechDocLinkDetails>.Fail(Errors.Validation("Unknown link target kind."));
        var targetOk = kind switch
        {
            DocTargetKind.InventoryItem => await items.GetAsync(targetId, ct) is { } i && i.OrgId == ctx.OrgId,
            DocTargetKind.Equipment => await equipment.GetAsync(targetId, ct) is { } e && e.OrgId == ctx.OrgId,
            DocTargetKind.CatalogItem => await catalog.GetAsync(targetId, ct) is { } c && c.OrgId == ctx.OrgId,
            DocTargetKind.ProcedureDoc => await docs.GetAsync(targetId, ct) is { } d && d.OrgId == ctx.OrgId && d.DocId != docId,
            _ => false
        };
        if (!targetOk)
            return Result<TechDocLinkDetails>.Fail(Errors.NotFound("link-target", targetId.ToString()));
        if (await links.ExistsAsync(ctx.OrgId, docId, kind, targetId, ct))
            return Result<TechDocLinkDetails>.Fail(Errors.Conflict("This link already exists."));
        var link = new TechDocLink
        {
            LinkId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            DocId = docId,
            TargetKind = kind,
            TargetId = targetId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await links.AddAsync(link, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechDocLinkDetails>.Fail(Errors.Conflict("Link changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.link.created",
            "knowledge-doc", doc.DocId.ToString(), "success", detail: $"{kind}:{targetId}", ct: ct);
        return Result<TechDocLinkDetails>.Ok(await ToLinkDetailsAsync(link, ct));
    }

    public async Task<Result> RemoveLinkAsync(
        MembershipContext ctx, Guid docId, Guid linkId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var loaded = await LoadVisibleAsync(ctx, docId, ct);
        if (loaded.IsFailure) return Result.Fail(loaded.Error);
        if (loaded.Value.Status == TechDocStatus.Archived)
            return Result.Fail(Errors.Conflict("Links cannot be removed from an archived document."));
        var link = await links.GetAsync(linkId, ct);
        if (link is null || link.OrgId != ctx.OrgId || link.DocId != docId)
            return Result.Fail(Errors.NotFound("link", linkId.ToString()));
        await links.RemoveAsync(link, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Link changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "knowledge.link.removed",
            "knowledge-doc", docId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    private static TechDocDetails ToDetails(TechDocument d, List<TechDocRevision>? revs)
    {
        TechDocRevision? current = null;
        if (revs is not null && d.CurrentRevisionId.HasValue)
            current = revs.FirstOrDefault(r => r.RevisionId == d.CurrentRevisionId.Value);
        return new TechDocDetails(
            d.DocId, d.Title, d.Type.ToString(), d.Access.ToString(), d.Status.ToString(),
            d.CurrentRevisionId, current?.RevisionNumber, current?.Verification.ToString(),
            d.SupersedesDocId, d.ReviewerMembershipId,
            d.CreatedByMembershipId, d.CreatedAtUtc);
    }
}
