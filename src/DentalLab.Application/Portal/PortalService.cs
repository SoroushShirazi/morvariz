// G06-S2: read-only dentist-portal case surface. Every operation forces the
// clinic from the server-side scope (never a route param) and returns only
// clinic-safe fields: no price snapshots, no assignees, no workflow
// internals, no staff identities, no internal notes/diffs.
// Feature 37/38 additions (recovered 2026-11-11): account gates, tracking
// hooks, note attachments, unit-level order notes, revision + prescription history.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Portal;

public sealed record PortalCaseLine(
    Guid CaseLineId, Guid CatalogItemId, string Tooth, string Shade, string? Material, int Quantity, string Status,
    string? ShadeSystem = null, string? ImplantSystem = null, string? ImplantComponentRef = null, string? Notes = null);

/// <summary>Phase 45: wizard line input. No price, no snapshot - intake only.</summary>
public sealed record PortalOrderLineInput(
    Guid CatalogItemId, string Tooth, string Shade, string? Material, int Quantity,
    string? ShadeSystem = null, string? ImplantSystem = null, string? ImplantComponentRef = null, string? Notes = null);

public sealed record PortalCaseItem(
    Guid CaseId, string CaseNumber, string Status, string ClinicName, string? DentistName,
    string PatientRef, string Priority, DateOnly? DueDate, int LineCount, DateTimeOffset CreatedAtUtc);

public sealed record PortalCaseDetail(
    Guid CaseId, string CaseNumber, string Status, string ClinicName, string? DentistName,
    string PatientRef, string Priority, DateOnly? DueDate, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<PortalCaseLine> Lines);

/// <summary>G06-S3: a conversation note visible in the portal. Only
/// Message-kind notes ever surface; authorship is reduced to mine vs the
/// laboratory so staff identities never leak.</summary>
public sealed record PortalNote(
    Guid NoteId, string Body, DateTimeOffset CreatedAtUtc, bool IsMine, Guid? ReplyToNoteId,
    Guid? AttachmentAssetId = null);

public sealed record PortalFile(
    Guid AssetId, string FileName, string ContentType, long SizeBytes, DateTimeOffset CreatedAtUtc, int Version = 1);

public sealed record PortalCasePage(IReadOnlyList<PortalCaseItem> Items, int Total);

// Feature 37/38: portal account + prescription-history shapes.
public sealed record PortalAccountContext(
    Guid ClinicId, string ClinicName, string? AccountStatus, bool CanRead, bool CanWrite);

public sealed record PortalPrescriptionEvent(string Action, DateTimeOffset OccurredAtUtc, bool IsMine);

public sealed record PortalPrescriptionHistory(
    Guid CaseId, string CaseNumber, string Status, DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? DecidedAtUtc, IReadOnlyList<PortalPrescriptionEvent> Events,
    IReadOnlyList<PortalPrescriptionRevision> Revisions);

public sealed record PortalPrescriptionRevision(
    int RevisionNumber, DateTimeOffset CreatedAtUtc, bool IsMine, string? Reason);

public sealed class PortalService(ICaseStore cases, ICaseLineStore lines, ICaseHistoryStore history, IClinicStore clinics, IDentistStore dentists, IShipmentStore shipments, DigitalAssetService files, IAuditWriter audit, IUnitOfWork uow, IClock clock, CaseService caseSvc, CatalogService catalog, IUserAccounts users, IOrganizationStore orgs, ICustomerAccountStore customerAccounts, ICaseTrackingRealtimePublisher trackingRealtime, ICaseTrackingNotifier trackingNotifier, ICaseAssetLinkStore assetLinks, IAssetStore assets)
{
    private static readonly IReadOnlySet<string> PrescriptionEventActions = new HashSet<string>(StringComparer.Ordinal) { "case.created", "case.submitted", "case.accepted", "case.rejected", "case.revised", "case.intake-corrected", "case.completed", "case.cancelled" };

    private static bool TryPortalClinic(MembershipContext ctx, out Guid clinicId)
    {
        clinicId = ctx.PortalClinicId ?? Guid.Empty;
        return ctx.Has("portal.read") && ctx.PortalClinicId.HasValue;
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        Organization org = await orgs.GetAsync(orgId, ct);
        Result result;
        if (org == null)
        {
            result = Result.Fail(Errors.NotFound("organization", orgId.ToString()));
        }
        else
        {
            result = ((org.Status != OrgStatus.Active) ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked.")) : Result.Ok());
        }
        return result;
    }

    private async Task<Result> EnsurePortalAccountAccessAsync(MembershipContext ctx, Guid clinicId, bool write, CancellationToken ct)
    {
        CustomerAccountStatus? status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
        {
            return Result.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        }
        if (write && !CustomerAccountPolicy.AllowsPortalWrite(status))
        {
            return Result.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        return Result.Ok();
    }

    public async Task<Result<PortalAccountContext>> GetMyAccountAsync(MembershipContext ctx, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalAccountContext>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Clinic clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic == null || clinic.OrgId != ctx.OrgId)
        {
            return Result<PortalAccountContext>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        }
        CustomerAccountStatus? status = (await customerAccounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status;
        return Result<PortalAccountContext>.Ok(new PortalAccountContext(clinicId, clinic.Name, status?.ToString(), CustomerAccountPolicy.AllowsPortalRead(status), CustomerAccountPolicy.AllowsPortalWrite(status)));
    }

    public async Task<Result<PortalCasePage>> SearchMyCasesAsync(MembershipContext ctx, string? status, int page, int pageSize, string? query = null, string? sort = null, CancellationToken ct = default(CancellationToken), string? bucket = null)
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalCasePage>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<PortalCasePage>.Fail(accountGate.Error);
        }
        if (status != null && !Enum.TryParse<CaseStatus>(status, ignoreCase: true, out var _))
        {
            return Result<PortalCasePage>.Fail(Errors.Validation("Unknown status filter."));
        }
        var normalizedSort = string.IsNullOrWhiteSpace(sort) ? "due" : sort.Trim().ToLowerInvariant();
        if (normalizedSort is not ("due" or "number" or "newest"))
        {
            return Result<PortalCasePage>.Fail(Errors.Validation("Unknown sort option."));
        }
        var normalizedBucket = string.IsNullOrWhiteSpace(bucket) ? null : bucket.Trim().ToLowerInvariant();
        if (normalizedBucket is not (null or "active"))
        {
            return Result<PortalCasePage>.Fail(Errors.Validation("Unknown case filter."));
        }
        if (normalizedBucket is not null && status is not null)
        {
            return Result<PortalCasePage>.Fail(Errors.Validation("Status and bucket filters cannot be combined."));
        }
        var search = (query ?? string.Empty).Trim();
        if (search.Length > 100)
        {
            return Result<PortalCasePage>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        }
        ICaseStore caseStore = cases;
        Guid orgId = ctx.OrgId;
        Guid? clinicId2 = clinicId;
        int page2 = ((page <= 0) ? 1 : page);
        int size = ((pageSize < 1 || pageSize > 200) ? 50 : pageSize);
        DentalLab.Application.Cases.Ports.CasePage result2 = await caseStore.SearchPortalAsync(orgId, clinicId, string.IsNullOrEmpty(search) ? null : search, status, normalizedSort, page2, size, ct, normalizedBucket);
        List<PortalCaseItem> items = new List<PortalCaseItem>();
        foreach (Case kase in result2.Items)
        {
            items.Add(await ToItemAsync(ctx.OrgId, kase, ct));
        }
        return Result<PortalCasePage>.Ok(new PortalCasePage(items, result2.Total));
    }

    public async Task<Result<PortalCaseDetail>> GetMyCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalCaseDetail>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<PortalCaseDetail>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<PortalCaseDetail>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Clinic clinic = await clinics.GetAsync(kase.ClinicId, ct);
        string dentistName = null;
        if (kase.DentistId.HasValue)
        {
            Dentist dentist = await dentists.GetAsync(kase.DentistId.Value, ct);
            if (dentist != null && dentist.OrgId == ctx.OrgId)
            {
                dentistName = dentist.FullName;
            }
        }
        return Result<PortalCaseDetail>.Ok(new PortalCaseDetail(Lines: (await lines.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct)).Select((CaseLine l) => new PortalCaseLine(l.CaseLineId, l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Status.ToString(), l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef, l.Notes)).ToList(), CaseId: kase.CaseId, CaseNumber: kase.CaseNumber, Status: kase.Status.ToString(), ClinicName: clinic?.Name ?? "?", DentistName: dentistName, PatientRef: kase.PatientRef, Priority: kase.Priority.ToString(), DueDate: kase.DueDate, CreatedAtUtc: kase.CreatedAtUtc));
    }

    public async Task<Result<IReadOnlyList<PortalFile>>> ListMyFilesAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<IReadOnlyList<PortalFile>>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<IReadOnlyList<PortalFile>>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<IReadOnlyList<PortalFile>>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Result<IReadOnlyList<AssetDetails>> outcome = await files.ListPortalAsync(ctx, kase.CaseId, ct);
        if (outcome.IsFailure)
        {
            return Result<IReadOnlyList<PortalFile>>.Fail(outcome.Error);
        }
        return Result<IReadOnlyList<PortalFile>>.Ok(outcome.Value.Select((AssetDetails a) => new PortalFile(a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc, a.Version)).ToList());
    }

    public async Task<Result<PortalFile>> PostMyFileAsync(MembershipContext ctx, Guid caseId, string fileName, string contentType, long declaredSize, Stream content, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalFile>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return Result<PortalFile>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<PortalFile>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Result<AssetDetails> outcome = await files.UploadPortalAsync(ctx, kase.CaseId, fileName, contentType, declaredSize, content, ct);
        if (outcome.IsFailure)
        {
            return Result<PortalFile>.Fail(outcome.Error);
        }
        AssetDetails a = outcome.Value;
        trackingRealtime.Publish(ctx.OrgId, kase.ClinicId, kase.CaseId, "attachment", a.AssetId);
        return Result<PortalFile>.Ok(new PortalFile(a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc, a.Version));
    }

    public async Task<Result<DownloadedAsset>> DownloadMyFileAsync(MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<DownloadedAsset>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<DownloadedAsset>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<DownloadedAsset>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        return await files.DownloadPortalAsync(ctx, kase.CaseId, assetId, ct);
    }

    private async Task<PortalCaseItem> ToItemAsync(Guid orgId, Case kase, CancellationToken ct)
    {
        Clinic clinic = await clinics.GetAsync(kase.ClinicId, ct);
        string dentistName = null;
        if (kase.DentistId.HasValue)
        {
            Dentist dentist = await dentists.GetAsync(kase.DentistId.Value, ct);
            if (dentist != null && dentist.OrgId == orgId)
            {
                dentistName = dentist.FullName;
            }
        }
        return new PortalCaseItem(LineCount: (await lines.ListByCaseAsync(orgId, kase.CaseId, ct)).Count, CaseId: kase.CaseId, CaseNumber: kase.CaseNumber, Status: kase.Status.ToString(), ClinicName: clinic?.Name ?? "?", DentistName: dentistName, PatientRef: kase.PatientRef, Priority: kase.Priority.ToString(), DueDate: kase.DueDate, CreatedAtUtc: kase.CreatedAtUtc);
    }

    public async Task<Result<IReadOnlyList<ShipmentDetails>>> ListMyShipmentsAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<IReadOnlyList<ShipmentDetails>>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<IReadOnlyList<ShipmentDetails>>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<IReadOnlyList<ShipmentDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Clinic clinic = await clinics.GetAsync(kase.ClinicId, ct);
        return Result<IReadOnlyList<ShipmentDetails>>.Ok((await shipments.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct)).Select((Shipment s) => new ShipmentDetails(s.ShipmentId, s.ShipmentNumber, s.CaseId, kase.CaseNumber, s.ClinicId, clinic?.Name ?? "?", s.Status.ToString(), s.Method?.ToString(), s.TrackingRef, s.AddressSnapshot, s.ReceiverName, s.ProofNote, s.FailureReason, s.ReturnReason, s.HandedOverAtUtc, s.DeliveredAtUtc, s.CreatedAtUtc)).ToList());
    }

    public async Task<Result<IReadOnlyList<PortalNote>>> ListMyNotesAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<IReadOnlyList<PortalNote>>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<IReadOnlyList<PortalNote>>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<IReadOnlyList<PortalNote>>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        return Result<IReadOnlyList<PortalNote>>.Ok((from n in await history.ListNotesAsync(ctx.OrgId, kase.CaseId, ct)
            where n.Kind == "Message"
            orderby n.CreatedAtUtc
            select new PortalNote(n.CaseNoteId, n.Body, n.CreatedAtUtc, n.AuthorMembershipId == ctx.MembershipId, n.ReplyToNoteId, n.AttachmentAssetId)).ToList());
    }

    public async Task<Result<PortalNote>> PostMyNoteAsync(MembershipContext ctx, Guid caseId, string body, Guid? replyToNoteId, Guid? attachmentAssetId = null, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalNote>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return Result<PortalNote>.Fail(accountGate.Error);
        }
        Result writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure)
        {
            return Result<PortalNote>.Fail(writable.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<PortalNote>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        body = (body ?? string.Empty).Trim();
        int length = body.Length;
        if ((length < 1 || length > 2000) ? true : false)
        {
            return Result<PortalNote>.Fail(Errors.Validation("Reply must be 1-2000 characters."));
        }
        if (replyToNoteId.HasValue)
        {
            CaseNote parent = await history.GetNoteAsync(replyToNoteId.Value, ct);
            if (parent == null || parent.OrgId != ctx.OrgId || parent.CaseId != kase.CaseId || parent.Kind != "Message")
            {
                return Result<PortalNote>.Fail(Errors.NotFound("case-note", replyToNoteId.Value.ToString()));
            }
        }
        Guid? attachmentId = null;
        if (attachmentAssetId.HasValue)
        {
            DigitalAsset asset = await assets.GetAsync(attachmentAssetId.Value, ct);
            if (asset == null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            {
                return Result<PortalNote>.Fail(Errors.NotFound("asset", attachmentAssetId.Value.ToString()));
            }
            CaseAssetLink link = await assetLinks.GetLinkAsync(ctx.OrgId, kase.CaseId, asset.AssetId, ct);
            if (link == null)
            {
                return Result<PortalNote>.Fail(Errors.Validation("Attachment must be a file linked to this case."));
            }
            if (!link.PortalVisible && asset.UploadedByMembershipId != ctx.MembershipId)
            {
                return Result<PortalNote>.Fail(Errors.NotFound("asset", attachmentAssetId.Value.ToString()));
            }
            attachmentId = asset.AssetId;
        }
        CaseNote note = new CaseNote
        {
            CaseNoteId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = kase.CaseId,
            AuthorMembershipId = ctx.MembershipId,
            Body = body,
            Kind = "Message",
            ReplyToNoteId = replyToNoteId,
            AttachmentAssetId = attachmentId,
            CreatedAtUtc = clock.UtcNow
        };
        await history.AddNoteAsync(note, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.note-added", "case", kase.CaseId.ToString(), "success", null, null, null, ct);
        trackingRealtime.Publish(ctx.OrgId, kase.ClinicId, kase.CaseId, "comment", note.CaseNoteId);
        try
        {
            await trackingNotifier.CustomerCommentAsync(ctx, kase, note.CaseNoteId, ct);
        }
        catch
        {
        }
        return Result<PortalNote>.Ok(new PortalNote(note.CaseNoteId, note.Body, note.CreatedAtUtc, IsMine: true, note.ReplyToNoteId, note.AttachmentAssetId));
    }

    private static bool TryPortalOrders(MembershipContext ctx, out Guid clinicId)
    {
        clinicId = ctx.PortalClinicId ?? Guid.Empty;
        return ctx.Has("portal.orders.create") && ctx.PortalClinicId.HasValue;
    }

    public async Task<Result<(Guid CaseId, IReadOnlyList<string> DuplicateWarnings, bool Replay)>> CreateMyOrderAsync(MembershipContext ctx, string patientRef, string priority, DateOnly? dueDate, string? notes, Guid? dentistId, IReadOnlyList<PortalOrderLineInput> lines, string? idempotencyKey = null, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalOrders(ctx, out var clinicId))
        {
            return Result<(Guid, IReadOnlyList<string>, bool)>.Fail(Errors.Forbidden("Portal orders require a clinic-scoped membership with order permission."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return Result<(Guid, IReadOnlyList<string>, bool)>.Fail(accountGate.Error);
        }
        Guid? guid = dentistId;
        Guid? guid2;
        if (guid.HasValue)
        {
            guid2 = guid;
        }
        else
        {
            Guid? guid3;
            dentistId = (guid3 = await ResolveMyDentistIdAsync(ctx, clinicId, ct));
            guid2 = guid3;
        }
        _ = guid2;
        List<CaseLineInput> mapped = lines.Select((PortalOrderLineInput l) => new CaseLineInput(l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes, l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef)).ToList();
        Result<(Guid CaseId, IReadOnlyList<DuplicateSuspicion> Warnings, bool Replay)> outcome = await caseSvc.CreateAsync(ctx, clinicId, dentistId, patientRef, priority, dueDate, notes, mapped, null, idempotencyKey, ct);
        if (outcome.IsFailure)
        {
            return Result<(Guid, IReadOnlyList<string>, bool)>.Fail(outcome.Error);
        }
        return Result<(Guid, IReadOnlyList<string>, bool)>.Ok((outcome.Value.CaseId, outcome.Value.Warnings.Select((DuplicateSuspicion w) => w.CaseNumber).ToList(), outcome.Value.Replay));
    }

    public async Task<Result> UpdateMyDraftAsync(MembershipContext ctx, Guid caseId, string patientRef, string priority, DateOnly? dueDate, string? notes, Guid? dentistId, IReadOnlyList<PortalOrderLineInput> lines, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalOrders(ctx, out var clinicId))
        {
            return Result.Fail(Errors.Forbidden("Portal orders require a clinic-scoped membership with order permission."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return accountGate;
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Guid? guid = dentistId;
        Guid? guid2;
        if (guid.HasValue)
        {
            guid2 = guid;
        }
        else
        {
            Guid? guid3;
            dentistId = (guid3 = await ResolveMyDentistIdAsync(ctx, clinicId, ct));
            guid2 = guid3;
        }
        _ = guid2;
        List<CaseLineInput> mapped = lines.Select((PortalOrderLineInput l) => new CaseLineInput(l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes, l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef)).ToList();
        return await caseSvc.UpdateDraftAsync(ctx, caseId, patientRef, priority, dueDate, notes, dentistId, mapped, ct);
    }

    public async Task<Result> SubmitMyOrderAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalOrders(ctx, out var clinicId))
        {
            return Result.Fail(Errors.Forbidden("Portal orders require a clinic-scoped membership with order permission."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return accountGate;
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        Result outcome = await caseSvc.SubmitAsync(ctx, caseId, ct);
        if (outcome.IsFailure && outcome.Error?.Code == "conflict")
        {
            Case current = await cases.GetAsync(caseId, ct);
            if (current != null && current.OrgId == ctx.OrgId && current.ClinicId == clinicId && current.Status == CaseStatus.Submitted)
            {
                return Result.Ok();
            }
        }
        if (outcome.IsSuccess)
        {
            trackingRealtime.Publish(ctx.OrgId, kase.ClinicId, kase.CaseId, "status");
        }
        return outcome;
    }

    private async Task<Guid?> ResolveMyDentistIdAsync(MembershipContext ctx, Guid clinicId, CancellationToken ct)
    {
        UserRef user = await users.FindByIdAsync(ctx.UserId, ct);
        if (string.IsNullOrWhiteSpace(user?.Email))
        {
            return null;
        }
        List<Dentist> mine = (await dentists.ListByClinicAsync(ctx.OrgId, clinicId, includeInactive: false, ct)).Where((Dentist d) => d.IsActive && string.Equals(d.Email, user.Email, StringComparison.OrdinalIgnoreCase)).ToList();
        return (mine.Count == 1) ? new Guid?(mine[0].DentistId) : ((Guid?)null);
    }

    public async Task<Result> ReviseMyOrderAsync(MembershipContext ctx, Guid caseId, string reason, string? notes, DateOnly? dueDate, string? priority, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalOrders(ctx, out var clinicId))
        {
            return Result.Fail(Errors.Forbidden("Portal orders require a clinic-scoped membership with order permission."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: true, ct);
        if (accountGate.IsFailure)
        {
            return accountGate;
        }
        Result writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure)
        {
            return writable;
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        return await caseSvc.ReviseAsync(ctx, caseId, reason, notes, dueDate, priority, null, ct);
    }

    public async Task<Result<PortalPrescriptionHistory>> GetMyPrescriptionHistoryAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default(CancellationToken))
    {
        if (!TryPortalClinic(ctx, out var clinicId))
        {
            return Result<PortalPrescriptionHistory>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Result accountGate = await EnsurePortalAccountAccessAsync(ctx, clinicId, write: false, ct);
        if (accountGate.IsFailure)
        {
            return Result<PortalPrescriptionHistory>.Fail(accountGate.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<PortalPrescriptionHistory>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        return Result<PortalPrescriptionHistory>.Ok(new PortalPrescriptionHistory(Events: (from e in await history.ListEventsAsync(ctx.OrgId, caseId, ct)
            where PrescriptionEventActions.Contains(e.Action)
            orderby e.CreatedAtUtc
            select new PortalPrescriptionEvent(e.Action, e.CreatedAtUtc, e.ActorMembershipId == ctx.MembershipId)).ToList(), Revisions: (from r in await history.ListRevisionsAsync(ctx.OrgId, caseId, ct)
            orderby r.RevisionNumber
            select new PortalPrescriptionRevision(r.RevisionNumber, r.CreatedAtUtc, r.ChangedByMembershipId == ctx.MembershipId, (r.ChangedByMembershipId == ctx.MembershipId) ? r.Reason : null)).ToList(), CaseId: kase.CaseId, CaseNumber: kase.CaseNumber, Status: kase.Status.ToString(), SubmittedAtUtc: kase.SubmittedAtUtc, DecidedAtUtc: kase.DecidedAtUtc));
    }
}

