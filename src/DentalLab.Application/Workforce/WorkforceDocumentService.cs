// Module 06: private workforce evidence documents. Bytes are stored only in
// the existing IFileStore (never SQL/public URLs); metadata lives in workforce.
// Formats are validated by magic bytes as well as declared content type.

using System.Security.Cryptography;
using DentalLab.Application.Audit;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;
using DentalLab.Application.Files.Ports;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceDocumentService(
    IWorkforceManagementStore store,
    IFileStore files,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg"
    };

    private async Task<WorkforceDocumentView> ToViewAsync(
        Guid orgId, WorkforceDocument d, Dictionary<Guid, string> names) => new(
        d.DocumentId, d.MembershipId, names.GetValueOrDefault(d.MembershipId, "?"), d.Kind, d.FileName,
        d.ContentType, d.SizeBytes, d.Sha256, d.LinkedEntityId, d.UploadedByMembershipId,
        names.GetValueOrDefault(d.UploadedByMembershipId), WorkforceSupport.Iso(d.CreatedAtUtc));

    private static bool CanRead(MembershipContext ctx, Guid membershipId) =>
        ctx.MembershipId == membershipId || ctx.Has("workforce.read") || ctx.Has("workforce.manage")
        || ctx.Has("workforce.assess") || ctx.Has("workforce.verify") || ctx.Has("workforce.documents.read");

    public async Task<Result<IReadOnlyList<WorkforceDocumentView>>> ListAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!CanRead(ctx, membershipId)) return Result<IReadOnlyList<WorkforceDocumentView>>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<IReadOnlyList<WorkforceDocumentView>>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<IReadOnlyList<WorkforceDocumentView>>.Fail(Errors.Forbidden());
        var docs = await store.ListDocumentsAsync(ctx.OrgId, membershipId, ct);
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var views = new List<WorkforceDocumentView>();
        foreach (var d in docs) views.Add(await ToViewAsync(ctx.OrgId, d, names));
        return Result<IReadOnlyList<WorkforceDocumentView>>.Ok(views);
    }

    public async Task<Result<WorkforceDocumentView>> UploadAsync(
        MembershipContext ctx, Guid membershipId, string kind, string fileName, string contentType,
        Stream content, Guid? linkedEntityId = null, CancellationToken ct = default)
    {
        var kindValue = (kind ?? string.Empty).Trim();
        if (!WorkforceDocumentKinds.IsKnown(kindValue))
            return Result<WorkforceDocumentView>.Fail(Errors.Validation("Unknown document kind."));
        var allowedUpload = ctx.MembershipId == membershipId || ctx.Has("workforce.manage")
            || (kindValue == WorkforceDocumentKinds.AssessmentEvidence && ctx.Has("workforce.assess"));
        if (!allowedUpload) return Result<WorkforceDocumentView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkforceDocumentView>.Fail(writable.Error);
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, membershipId, ct);
        if (member is null) return Result<WorkforceDocumentView>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        var ctValue = (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (!AllowedTypes.Contains(ctValue))
            return Result<WorkforceDocumentView>.Fail(Errors.Validation("Only PDF, PNG and JPEG documents are accepted."));
        var safeName = FileNameSanitizer.Sanitize(fileName);
        if (safeName == "file" || string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(safeName)))
            return Result<WorkforceDocumentView>.Fail(Errors.Validation("A valid document file name is required."));
        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
            {
                total += read;
                if (total > WorkforceSupport.MaxDocumentBytes)
                    return Result<WorkforceDocumentView>.Fail(Errors.Validation("Document exceeds the 10 MB size limit."));
                await ms.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            if (total == 0) return Result<WorkforceDocumentView>.Fail(Errors.Validation("Document is empty."));
            bytes = ms.ToArray();
        }
        bool magicOk = ctValue switch
        {
            "application/pdf" => bytes.Length >= 5 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D,
            "image/png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A,
            "image/jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            _ => false
        };
        if (!magicOk)
            return Result<WorkforceDocumentView>.Fail(Errors.Validation("File content does not match the declared document type."));
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var stored = await files.StoreAsync(new MemoryStream(bytes), ctValue, safeName, ctx.OrgId, ct);
        if (stored.IsFailure) return Result<WorkforceDocumentView>.Fail(stored.Error);
        var row = new WorkforceDocument
        {
            DocumentId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = membershipId, Kind = kindValue,
            FileName = safeName, ContentType = ctValue, SizeBytes = bytes.Length, Sha256 = sha,
            StorageKey = stored.Value.Key, LinkedEntityId = linkedEntityId,
            UploadedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddDocumentAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.document.uploaded",
            "workforce-document", row.DocumentId, "success", $"member={membershipId};kind={kindValue};size={row.SizeBytes};sha256={sha}", ct);
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<WorkforceDocumentView>.Ok(await ToViewAsync(ctx.OrgId, row, names));
    }

    public async Task<Result<WorkforceDocumentView>> GetAsync(
        MembershipContext ctx, Guid documentId, CancellationToken ct = default)
    {
        var doc = await store.GetDocumentAsync(ctx.OrgId, documentId, ct);
        if (doc is null) return Result<WorkforceDocumentView>.Fail(Errors.NotFound("workforce-document", documentId.ToString()));
        if (!CanRead(ctx, doc.MembershipId)) return Result<WorkforceDocumentView>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, doc.MembershipId, ct);
        if (member is null) return Result<WorkforceDocumentView>.Fail(Errors.NotFound("technician", doc.MembershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<WorkforceDocumentView>.Fail(Errors.Forbidden());
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        return Result<WorkforceDocumentView>.Ok(await ToViewAsync(ctx.OrgId, doc, names));
    }

    public async Task<Result<WorkforceDocumentFile>> DownloadAsync(
        MembershipContext ctx, Guid documentId, CancellationToken ct = default)
    {
        var doc = await store.GetDocumentAsync(ctx.OrgId, documentId, ct);
        if (doc is null) return Result<WorkforceDocumentFile>.Fail(Errors.NotFound("workforce-document", documentId.ToString()));
        if (!CanRead(ctx, doc.MembershipId)) return Result<WorkforceDocumentFile>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, doc.MembershipId, ct);
        if (member is null) return Result<WorkforceDocumentFile>.Fail(Errors.NotFound("technician", doc.MembershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<WorkforceDocumentFile>.Fail(Errors.Forbidden());
        var opened = await files.OpenReadAsync(doc.StorageKey, ctx.OrgId, ct);
        if (opened.IsFailure) return Result<WorkforceDocumentFile>.Fail(Errors.NotFound("workforce-document", documentId.ToString()));
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.document.downloaded",
            "workforce-document", doc.DocumentId, "success", $"member={doc.MembershipId};kind={doc.Kind}", ct);
        return Result<WorkforceDocumentFile>.Ok(new WorkforceDocumentFile(
            doc.DocumentId, doc.FileName, doc.ContentType, doc.SizeBytes, opened.Value.Content));
    }
}
