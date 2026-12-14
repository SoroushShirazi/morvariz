// Studio application service: case-scoped surface measurements.
// Security: every call re-checks org + case; the asset must actually be attached to that case,
// so a foreign asset id (or another org's case) is a blind 404. Distances are recomputed on the
// server from the stored points — a client cannot declare a distance that its own points deny.
// Units: STL/PLY/OBJ do not carry a physical unit. ScaleIsMillimetres is stored only as an
// explicit operator assertion; the API never invents millimetres.
// Permissions: design.read (list) · design.upload (create/delete).

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Studio;

public sealed record MeasurementPoint(double X, double Y, double Z);

public sealed record MeasurementDetails(Guid MeasurementId, Guid CaseId, Guid AssetId, string Label, MeasurementPoint A, MeasurementPoint B, double DistanceModelUnits, bool ScaleIsMillimetres, DateTimeOffset CreatedAtUtc, Guid CreatedByMembershipId, string? Tooth = null);

public sealed record MeasurementInput(Guid AssetId, string? Label, double AX, double AY, double AZ, double BX, double BY, double BZ, bool ScaleIsMillimetres, string? Tooth = null);

public sealed class StudioService(IMeasurementStore measurements, ICaseAssetLinkStore links, ICaseStore cases, ICaseHistoryStore history, IAuditWriter audit, IUnitOfWork uow, IClock clock, IOrganizationStore orgs)
{
    private const double MaxCoordinate = 1_000_000d;

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<MeasurementDetails>>> ListAsync(MembershipContext ctx, Guid caseId, Guid? assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<IReadOnlyList<MeasurementDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<MeasurementDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));

        if (assetId.HasValue && !await links.ExistsAsync(ctx.OrgId, caseId, assetId.Value, ct))
            return Result<IReadOnlyList<MeasurementDetails>>.Fail(Errors.NotFound("asset", assetId.Value.ToString()));

        var rows = (await measurements.ListAsync(ctx.OrgId, caseId, assetId, ct))
            .Where(m => m.Type == MeasurementTypes.Distance && m.ArchivedAtUtc is null).ToList();
        return Result<IReadOnlyList<MeasurementDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<MeasurementDetails>> CreateAsync(MembershipContext ctx, Guid caseId, MeasurementInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<MeasurementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MeasurementDetails>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<MeasurementDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        // The asset must be attached to THIS case; a bare asset id from another case/org is a 404.
        if (!await links.ExistsAsync(ctx.OrgId, caseId, input.AssetId, ct))
            return Result<MeasurementDetails>.Fail(Errors.NotFound("asset", input.AssetId.ToString()));

        var points = new[] { input.AX, input.AY, input.AZ, input.BX, input.BY, input.BZ };
        if (points.Any(p => !double.IsFinite(p) || Math.Abs(p) > MaxCoordinate))
            return Result<MeasurementDetails>.Fail(
                Errors.Validation("Measurement points must be finite and within the supported range."));

        var label = string.IsNullOrWhiteSpace(input.Label) ? "Measurement" : input.Label.Trim();
        if (label.Length > 80)
            return Result<MeasurementDetails>.Fail(Errors.Validation("The label must be 80 characters or fewer."));
        var tooth = string.IsNullOrWhiteSpace(input.Tooth) ? null : input.Tooth.Trim();
        if (tooth is not null && !ToothNumbering.IsValidFdi(tooth))
            return Result<MeasurementDetails>.Fail(Errors.Validation("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));

        var distance = Distance(input.AX, input.AY, input.AZ, input.BX, input.BY, input.BZ);
        if (distance <= 0d)
            return Result<MeasurementDetails>.Fail(Errors.Validation("The two points must be distinct."));

        var row = new CaseMeasurement
        {
            CaseMeasurementId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = input.AssetId,
            Label = label,
            Tooth = tooth,
            AX = input.AX,
            AY = input.AY,
            AZ = input.AZ,
            BX = input.BX,
            BY = input.BY,
            BZ = input.BZ,
            DistanceModelUnits = distance,
            ScaleIsMillimetres = input.ScaleIsMillimetres,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await measurements.AddAsync(row, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.measurement-added",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"{label} = {distance:0.###} {(input.ScaleIsMillimetres ? "mm" : "unit")}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "measurement.created",
            "case", caseId.ToString(), "success",
            detail: $"{label} ({distance:0.###})", ct: ct);
        return Result<MeasurementDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<MeasurementDetails>> RenameAsync(
        MembershipContext ctx, Guid caseId, Guid measurementId, string? label, CancellationToken ct = default)
    {
        // Rename is a design-data modification like create/delete: design.upload governs it
        // (no finer-grained measurement permission exists in the catalog; adding one would
        // require role-seed changes with no product requirement behind them).
        if (!ctx.Has("design.upload")) return Result<MeasurementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MeasurementDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<MeasurementDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        var row = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
        if (row is null || row.CaseId != caseId)
            return Result<MeasurementDetails>.Fail(Errors.NotFound("measurement", measurementId.ToString()));

        // Same normalization as create: blank reverts to the default label (never empty).
        var next = string.IsNullOrWhiteSpace(label) ? "Measurement" : label.Trim();
        if (next.Length > 80)
            return Result<MeasurementDetails>.Fail(Errors.Validation("The label must be 80 characters or fewer."));
        if (next == row.Label)
            return Result<MeasurementDetails>.Ok(ToDetails(row));

        row.Label = next;
        await measurements.UpdateAsync(row, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.measurement-renamed",
            ActorMembershipId = ctx.MembershipId,
            Detail = next,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<MeasurementDetails>.Fail(Errors.Conflict("Measurement changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "measurement.renamed",
            "case", caseId.ToString(), "success", detail: next, ct: ct);
        return Result<MeasurementDetails>.Ok(ToDetails(row));
    }

    public async Task<Result> DeleteAsync(MembershipContext ctx, Guid caseId, Guid measurementId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));

        var row = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
        if (row is null || row.CaseId != caseId)
            return Result.Fail(Errors.NotFound("measurement", measurementId.ToString()));

        await measurements.DeleteAsync(ctx.OrgId, caseId, measurementId, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.measurement-removed",
            ActorMembershipId = ctx.MembershipId,
            Detail = row.Label,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "measurement.deleted",
            "case", caseId.ToString(), "success", detail: row.Label, ct: ct);
        return Result.Ok();
    }

    private static double Distance(double ax, double ay, double az, double bx, double by, double bz)
    {
        var dx = ax - bx;
        var dy = ay - by;
        var dz = az - bz;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static MeasurementDetails ToDetails(CaseMeasurement m) => new(m.CaseMeasurementId, m.CaseId, m.AssetId, m.Label, new MeasurementPoint(m.AX, m.AY, m.AZ), new MeasurementPoint(m.BX, m.BY, m.BZ), m.DistanceModelUnits, m.ScaleIsMillimetres, m.CreatedAtUtc, m.CreatedByMembershipId, m.Tooth);
}
