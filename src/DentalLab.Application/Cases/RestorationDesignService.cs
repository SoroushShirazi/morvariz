// MP13: Restoration Design Workspace projection + design brief commands.
// This service composes existing authorities into one case-scoped read model:
// case/lines (prescription), catalog names, case asset versions + scan roles,
// measurements, version-anchored observations, approvals/pin, and handoffs.
// It never copies those into a second source of truth.
//
// The only new persisted data is the technician-authored design brief and its
// immutable specification revisions. No geometry is authored; asset version chains
// remain the file-history authority. No clinical/manufacturing suitability is
// inferred. Permissions: design.read (read) / design.upload (brief + revision).
// Cross-org/unknown ids are blind 404s.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Cases;

public sealed record DesignWorkspaceLine(
    Guid CaseLineId, string Tooth, string CatalogCode, string CatalogName,
    string Shade, string? ShadeSystem, string? Material, int Quantity, string Status,
    Guid? ProsthesisGroupId, string? UnitRole, string? Notes);

public sealed record DesignWorkspaceAsset(
    Guid AssetId, string FileName, string ContentType, long SizeBytes, int Version,
    Guid? SupersedesAssetId, string? Role, DateTimeOffset CreatedAtUtc, string Sha256);

public sealed record DesignWorkspaceBrief(
    Guid DesignId, string Objective, string Constraints, string HandoffNotes,
    Guid? SourceAssetId, int? SourceAssetVersion,
    Guid UpdatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    string RowVersion);

public sealed record DesignWorkspaceRevision(
    Guid RevisionId, int RevisionNumber, string Objective, string Constraints,
    string HandoffNotes, Guid? SourceAssetId, int? SourceAssetVersion,
    string ChangeSummary, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record DesignWorkspaceAnnotation(
    Guid RequestId, Guid AssetId, int AssetVersion, string? Tooth, string Body,
    string Status, string? ResolutionNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, Guid? ResolvedByMembershipId, DateTimeOffset? ResolvedAtUtc);

public sealed record DesignWorkspaceApproval(
    Guid ApprovalId, Guid AssetId, int AssetVersion, string Decision, string Reason,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record DesignWorkspaceHandoff(
    Guid HandoffId, Guid AssetId, int AssetVersion, Guid? TaskId, Guid? SupersedesHandoffId,
    int? SourceRevisionNumber, string? Note, string Status, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc);

public sealed record DesignWorkspaceMeasurement(
    Guid MeasurementId, Guid AssetId, string Label, double DistanceModelUnits,
    bool ScaleIsMillimetres, string? Tooth, DateTimeOffset CreatedAtUtc);

public sealed record DesignWorkspace(
    Guid CaseId, string CaseNumber, string CaseStatus, string PatientRef,
    string ClinicName, string? DentistName, string Priority, DateOnly? DueDate,
    Guid? AssignedMembershipId, string NumberingSystem, string? CaseNotes,
    IReadOnlyList<DesignWorkspaceLine> Lines,
    IReadOnlyList<DesignWorkspaceAsset> Assets,
    DesignWorkspaceBrief? Design,
    IReadOnlyList<DesignWorkspaceRevision> Revisions,
    IReadOnlyList<DesignWorkspaceAnnotation> Annotations,
    IReadOnlyList<DesignWorkspaceApproval> Approvals,
    Guid? PinnedApprovalId,
    IReadOnlyList<DesignWorkspaceHandoff> Handoffs,
    IReadOnlyList<DesignWorkspaceMeasurement> Measurements,
    bool CanEdit, bool CanReview, bool CanHandoff, bool CanDownloadAssets);

public sealed record DesignBriefInput(
    string? Objective, string? Constraints, string? HandoffNotes,
    Guid? SourceAssetId, string? ExpectedRowVersion);

public sealed record DesignRevisionInput(
    string ChangeSummary, Guid? SourceAssetId);

public sealed class RestorationDesignService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICatalogStore catalog,
    IClinicStore clinics,
    IDentistStore dentists,
    ICaseAssetLinkStore caseAssets,
    IMeasurementStore measurements,
    IDesignRevisionRequestStore observations,
    IDesignApprovalStore approvals,
    IDesignHandoffStore handoffs,
    IRestorationDesignStore designs,
    ICaseHistoryStore history,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int MaxObjective = 2000;
    private const int MaxConstraints = 2000;
    private const int MaxHandoff = 1000;

    public async Task<Result<DesignWorkspace>> GetWorkspaceAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read") && !ctx.Has("cases.read"))
            return Result<DesignWorkspace>.Fail(Errors.Forbidden());

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<DesignWorkspace>.Fail(Errors.NotFound("case", caseId.ToString()));

        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var items = (await catalog.GetManyAsync(ctx.OrgId, caseLines.Select(l => l.CatalogItemId).ToHashSet(), ct))
            .ToDictionary(i => i.ItemId);

        var linkedAssets = ctx.Has("assets.read")
            ? await caseAssets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct)
            : [];
        var links = ctx.Has("assets.read")
            ? await caseAssets.ListLinksAsync(ctx.OrgId, caseId, ct)
            : [];
        var roleByAsset = links.GroupBy(l => l.AssetId).ToDictionary(g => g.Key, g => g.First().Role);

        var design = await designs.GetByCaseAsync(ctx.OrgId, caseId, ct);
        var revisions = design is null
            ? []
            : (await designs.ListRevisionsAsync(ctx.OrgId, caseId, ct)).Select(ToRevision).ToList();

        var annotationRows = await observations.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var approvalResult = await approvals.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var pin = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        var handoffRows = ctx.Has("tasks.read")
            ? await handoffs.ListForCaseAsync(ctx.OrgId, caseId, ct)
            : [];
        var measurementRows = ctx.Has("design.read")
            ? (await measurements.ListAsync(ctx.OrgId, caseId, null, ct))
                .Where(m => m.Type == MeasurementTypes.Distance && m.ArchivedAtUtc is null).ToList()
            : [];

        var terminal = kase.Status is CaseStatus.Completed or CaseStatus.Cancelled or CaseStatus.Rejected;
        var canEdit = ctx.Has("design.upload") && !terminal;
        var canReview = ctx.Has("cases.update") && !terminal;
        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        var dentist = kase.DentistId.HasValue ? await dentists.GetAsync(kase.DentistId.Value, ct) : null;

        return Result<DesignWorkspace>.Ok(new DesignWorkspace(
            kase.CaseId, kase.CaseNumber, kase.Status.ToString(), kase.PatientRef,
            clinic?.Name ?? "—", dentist?.FullName,
            kase.Priority.ToString(), kase.DueDate, kase.AssignedMembershipId,
            kase.NumberingSystem, kase.Notes,
            caseLines.Select(l =>
            {
                var item = items.GetValueOrDefault(l.CatalogItemId);
                return new DesignWorkspaceLine(
                    l.CaseLineId, l.Tooth, item?.Code ?? "—", item?.Name ?? "—",
                    l.Shade, l.ShadeSystem, l.Material, l.Quantity, l.Status.ToString(),
                    l.ProsthesisGroupId, l.UnitRole, l.Notes);
            }).ToList(),
            linkedAssets.Select(a => new DesignWorkspaceAsset(
                a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.Version,
                a.SupersedesAssetId,
                roleByAsset.TryGetValue(a.AssetId, out var role) ? role : null,
                a.CreatedAtUtc, a.Sha256))
                .OrderByDescending(a => a.CreatedAtUtc).ToList(),
            design is null ? null : ToBrief(design),
            revisions,
            annotationRows.Select(a => new DesignWorkspaceAnnotation(
                a.RequestId, a.AssetId, a.AssetVersion, a.Tooth, a.Body, a.Status,
                a.ResolutionNote, a.CreatedByMembershipId, a.CreatedAtUtc,
                a.ResolvedByMembershipId, a.ResolvedAtUtc)).ToList(),
            approvalResult.Select(a => new DesignWorkspaceApproval(
                a.ApprovalId, a.AssetId, a.AssetVersion, a.Decision, a.Reason,
                a.CreatedByMembershipId, a.CreatedAtUtc)).ToList(),
            pin?.ApprovalId,
            handoffRows.Select(h => new DesignWorkspaceHandoff(
                h.HandoffId, h.AssetId, h.AssetVersion, h.TaskId, h.SupersedesHandoffId,
                h.SourceRevisionNumber, h.Note, h.Status.ToString(),
                h.CreatedByMembershipId, h.CreatedAtUtc)).ToList(),
            measurementRows.Select(m => new DesignWorkspaceMeasurement(
                m.CaseMeasurementId, m.AssetId, m.Label, m.DistanceModelUnits,
                m.ScaleIsMillimetres, m.Tooth, m.CreatedAtUtc)).ToList(),
            canEdit, canReview,
            ctx.Has("tasks.create") && kase.Status == CaseStatus.Accepted,
            ctx.Has("assets.download")));
    }

    public async Task<Result<DesignWorkspaceBrief>> SaveBriefAsync(
        MembershipContext ctx, Guid caseId, DesignBriefInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<DesignWorkspaceBrief>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DesignWorkspaceBrief>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<DesignWorkspaceBrief>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status is CaseStatus.Completed or CaseStatus.Cancelled or CaseStatus.Rejected)
            return Result<DesignWorkspaceBrief>.Fail(
                Errors.Conflict("This case is closed; the design brief is read-only."));

        var objective = Normalize(input.Objective);
        var constraints = Normalize(input.Constraints);
        var handoffNotes = Normalize(input.HandoffNotes);
        if (objective.Length > MaxObjective)
            return Result<DesignWorkspaceBrief>.Fail(Errors.Validation("Design objective must be 2000 characters or fewer."));
        if (constraints.Length > MaxConstraints)
            return Result<DesignWorkspaceBrief>.Fail(Errors.Validation("Constraints must be 2000 characters or fewer."));
        if (handoffNotes.Length > MaxHandoff)
            return Result<DesignWorkspaceBrief>.Fail(Errors.Validation("Handoff notes must be 1000 characters or fewer."));
        if (objective.Length + constraints.Length + handoffNotes.Length == 0)
            return Result<DesignWorkspaceBrief>.Fail(
                Errors.Validation("Record at least one design objective, constraint, or handoff note."));

        Guid? sourceAssetId = input.SourceAssetId;
        int? sourceVersion = null;
        if (sourceAssetId.HasValue)
        {
            var asset = await ValidateSourceAssetAsync(ctx, caseId, sourceAssetId.Value, ct);
            if (asset is null)
                return Result<DesignWorkspaceBrief>.Fail(Errors.Validation("The source asset must be linked to this case."));
            sourceVersion = asset.Version;
        }

        var existing = await designs.GetByCaseAsync(ctx.OrgId, caseId, ct);
        RestorationDesign row;
        if (existing is null)
        {
            row = new RestorationDesign
            {
                DesignId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                CaseId = caseId,
                Objective = objective,
                Constraints = constraints,
                HandoffNotes = handoffNotes,
                SourceAssetId = sourceAssetId,
                SourceAssetVersion = sourceVersion,
                CreatedByMembershipId = ctx.MembershipId,
                UpdatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow,
                UpdatedAtUtc = clock.UtcNow
            };
            await designs.AddAsync(row, ct);
        }
        else
        {
            var expected = ParseRowVersion(input.ExpectedRowVersion);
            if (expected is null)
                return Result<DesignWorkspaceBrief>.Fail(
                    Errors.Validation("Reload the workspace before saving; the current design version is required."));
            row = existing;
            row.Objective = objective;
            row.Constraints = constraints;
            row.HandoffNotes = handoffNotes;
            row.SourceAssetId = sourceAssetId;
            row.SourceAssetVersion = sourceVersion;
            row.UpdatedByMembershipId = ctx.MembershipId;
            row.UpdatedAtUtc = clock.UtcNow;
            await designs.UpdateAsync(row, expected, ct);
        }

        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = existing is null ? "case.design-brief-created" : "case.design-brief-updated",
            ActorMembershipId = ctx.MembershipId,
            Detail = objective.Length > 0 ? objective[..Math.Min(objective.Length, 160)] : "Design brief saved",
            CreatedAtUtc = clock.UtcNow
        }, ct);

        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<DesignWorkspaceBrief>.Fail(
                Errors.Conflict("The design brief changed in another session; reload before saving."));
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            existing is null ? "design.brief-created" : "design.brief-updated",
            "case", caseId.ToString(), "success", ct: ct);

        return Result<DesignWorkspaceBrief>.Ok(ToBrief(row));
    }

    public async Task<Result<DesignWorkspaceRevision>> CreateRevisionAsync(
        MembershipContext ctx, Guid caseId, DesignRevisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<DesignWorkspaceRevision>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DesignWorkspaceRevision>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<DesignWorkspaceRevision>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status is CaseStatus.Completed or CaseStatus.Cancelled or CaseStatus.Rejected)
            return Result<DesignWorkspaceRevision>.Fail(
                Errors.Conflict("This case is closed; design revisions are read-only."));

        var design = await designs.GetByCaseAsync(ctx.OrgId, caseId, ct);
        if (design is null)
            return Result<DesignWorkspaceRevision>.Fail(
                Errors.Validation("Save the design brief before creating a revision."));

        var summary = Normalize(input.ChangeSummary);
        if (summary.Length < 3 || summary.Length > 500)
            return Result<DesignWorkspaceRevision>.Fail(
                Errors.Validation("A change summary of 3-500 characters is required."));

        var sourceAssetId = input.SourceAssetId ?? design.SourceAssetId;
        int? sourceVersion = input.SourceAssetId is null ? design.SourceAssetVersion : null;
        if (input.SourceAssetId.HasValue)
        {
            var asset = await ValidateSourceAssetAsync(ctx, caseId, input.SourceAssetId.Value, ct);
            if (asset is null)
                return Result<DesignWorkspaceRevision>.Fail(
                    Errors.Validation("The source asset must be linked to this case."));
            sourceVersion = asset.Version;
        }

        var number = await designs.CountRevisionsAsync(ctx.OrgId, design.DesignId, ct) + 1;
        var revision = new RestorationDesignRevision
        {
            RevisionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            DesignId = design.DesignId,
            RevisionNumber = number,
            Objective = design.Objective,
            Constraints = design.Constraints,
            HandoffNotes = design.HandoffNotes,
            SourceAssetId = sourceAssetId,
            SourceAssetVersion = sourceVersion,
            ChangeSummary = summary,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await designs.AddRevisionAsync(revision, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.design-revision-created",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"r{number}: {summary[..Math.Min(summary.Length, 160)]}",
            CreatedAtUtc = clock.UtcNow
        }, ct);

        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<DesignWorkspaceRevision>.Fail(
                Errors.Conflict("A revision was created concurrently; reload and retry."));
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "design.revision-created", "case", caseId.ToString(), "success",
            detail: $"r{number}", ct: ct);

        return Result<DesignWorkspaceRevision>.Ok(ToRevision(revision));
    }

    private async Task<DigitalAsset?> ValidateSourceAssetAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct)
    {
        if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct)) return null;
        var assets = await caseAssets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        return assets.FirstOrDefault(a => a.AssetId == assetId);
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim();

    private static byte[]? ParseRowVersion(string? value) =>
        RowVersionCodec.TryDecode(value, out var bytes) ? bytes : null;

    private static DesignWorkspaceBrief ToBrief(RestorationDesign d) => new(
        d.DesignId, d.Objective, d.Constraints, d.HandoffNotes,
        d.SourceAssetId, d.SourceAssetVersion, d.UpdatedByMembershipId,
        d.CreatedAtUtc, d.UpdatedAtUtc, RowVersionCodec.ToToken(d.RowVersion));

    private static DesignWorkspaceRevision ToRevision(RestorationDesignRevision r) => new(
        r.RevisionId, r.RevisionNumber, r.Objective, r.Constraints, r.HandoffNotes,
        r.SourceAssetId, r.SourceAssetVersion, r.ChangeSummary,
        r.CreatedByMembershipId, r.CreatedAtUtc);
}
