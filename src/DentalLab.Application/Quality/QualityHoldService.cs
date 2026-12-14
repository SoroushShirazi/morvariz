// Batch87: quality holds. Explicit authorized scopes only (case, task,
// asset, shipment) — never org-wide, never silent. Holds are advisory
// visibility plus one enforcement point (export-package gate); they
// never auto-block unrelated work and are never bypassed silently.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record QualityHoldDetails(
    Guid HoldId, string ScopeKind, Guid ScopeId, string ScopeLabel, string Reason,
    string Status, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    Guid? ReleasedByMembershipId, DateTimeOffset? ReleasedAtUtc, string? ReleaseNote);

public sealed class QualityHoldService(
    IQualityHoldStore holds,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IAssetStore assets,
    IShipmentStore shipments,
    IInventoryLotStore lots,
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

    private async Task<Result<string>> ScopeLabelAsync(MembershipContext ctx, HoldScopeKind kind, Guid scopeId, CancellationToken ct) =>
        kind switch
        {
            HoldScopeKind.Case => await cases.GetAsync(scopeId, ct) is { } c && c.OrgId == ctx.OrgId
                ? Result<string>.Ok($"{c.CaseNumber} ({c.Status})") : FailScope(scopeId),
            HoldScopeKind.Task => await tasks.GetAsync(scopeId, ct) is { } t && t.OrgId == ctx.OrgId
                ? Result<string>.Ok($"{t.Title} ({t.Status})") : FailScope(scopeId),
            HoldScopeKind.Asset => await assets.GetAsync(scopeId, ct) is { } a && a.OrgId == ctx.OrgId && !a.IsDeleted
                ? Result<string>.Ok($"{a.FileName} v{a.Version}") : FailScope(scopeId),
            HoldScopeKind.Shipment => await shipments.GetAsync(scopeId, ct) is { } s && s.OrgId == ctx.OrgId
                ? Result<string>.Ok($"{s.ShipmentNumber} ({s.Status})") : FailScope(scopeId),
            HoldScopeKind.InventoryLot => await lots.GetAsync(scopeId, ct) is { } l && l.OrgId == ctx.OrgId
                ? Result<string>.Ok($"{l.LotNumber} ({l.Status})") : FailScope(scopeId),
            _ => FailScope(scopeId)
        };

    private static Result<string> FailScope(Guid scopeId) =>
        Result<string>.Fail(Errors.NotFound("hold-scope", scopeId.ToString()));

    public async Task<Result<IReadOnlyList<QualityHoldDetails>>> ListRecentAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<QualityHoldDetails>>.Fail(Errors.Forbidden());
        var rows = await holds.ListRecentAsync(ctx.OrgId, 50, ct);
        return Result<IReadOnlyList<QualityHoldDetails>>.Ok(await ToDetailsAsync(ctx, rows, ct));
    }

    public async Task<Result<QualityHoldDetails>> CreateAsync(
        MembershipContext ctx, string scopeKind, Guid scopeId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<QualityHoldDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityHoldDetails>.Fail(writable.Error);
        if (!Enum.TryParse<HoldScopeKind>(scopeKind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            return Result<QualityHoldDetails>.Fail(Errors.Validation("Hold scope must be Case, Task, Asset, Shipment, or InventoryLot."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<QualityHoldDetails>.Fail(Errors.Validation("A hold reason is required (3-1000 characters)."));
        var label = await ScopeLabelAsync(ctx, kind, scopeId, ct);
        if (label.IsFailure) return Result<QualityHoldDetails>.Fail(label.Error);
        if ((await holds.ListActiveForScopeAsync(ctx.OrgId, kind, scopeId, ct)).Count > 0)
            return Result<QualityHoldDetails>.Fail(Errors.Conflict("This record already has an active hold."));
        var hold = new QualityHold
        {
            HoldId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ScopeKind = kind,
            ScopeId = scopeId,
            Reason = reason,
            Status = QualityHoldStatus.Active,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await holds.AddAsync(hold, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<QualityHoldDetails>.Fail(Errors.Conflict("Hold changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.hold.created",
            "hold", hold.HoldId.ToString(), "success", detail: $"{kind}:{scopeId}", ct: ct);
        return Result<QualityHoldDetails>.Ok((await ToDetailsAsync(ctx, [hold], ct)).Single());
    }

    public async Task<Result<QualityHoldDetails>> ReleaseAsync(
        MembershipContext ctx, Guid holdId, string releaseNote, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.override")) return Result<QualityHoldDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityHoldDetails>.Fail(writable.Error);
        var hold = await holds.GetAsync(holdId, ct);
        if (hold is null || hold.OrgId != ctx.OrgId)
            return Result<QualityHoldDetails>.Fail(Errors.NotFound("hold", holdId.ToString()));
        if (hold.Status != QualityHoldStatus.Active)
            return Result<QualityHoldDetails>.Fail(Errors.Conflict("Only an active hold can be released."));
        releaseNote = (releaseNote ?? string.Empty).Trim();
        if (releaseNote.Length is < 3 or > 1000)
            return Result<QualityHoldDetails>.Fail(Errors.Validation("A release note is required (3-1000 characters)."));
        hold.Status = QualityHoldStatus.Released;
        hold.ReleasedByMembershipId = ctx.MembershipId;
        hold.ReleasedAtUtc = clock.UtcNow;
        hold.ReleaseNote = releaseNote;
        await holds.UpdateAsync(hold, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<QualityHoldDetails>.Fail(Errors.Conflict("Hold changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.hold.released",
            "hold", hold.HoldId.ToString(), "success", ct: ct);
        return Result<QualityHoldDetails>.Ok((await ToDetailsAsync(ctx, [hold], ct)).Single());
    }

    private async Task<List<QualityHoldDetails>> ToDetailsAsync(
        MembershipContext ctx, IReadOnlyList<QualityHold> rows, CancellationToken ct)
    {
        var out_ = new List<QualityHoldDetails>();
        foreach (var h in rows)
        {
            var label = await ScopeLabelAsync(ctx, h.ScopeKind, h.ScopeId, ct);
            out_.Add(new QualityHoldDetails(
                h.HoldId, h.ScopeKind.ToString(), h.ScopeId,
                label.IsSuccess ? label.Value : "?",
                h.Reason, h.Status.ToString(), h.CreatedByMembershipId, h.CreatedAtUtc,
                h.ReleasedByMembershipId, h.ReleasedAtUtc, h.ReleaseNote));
        }
        return out_;
    }
}
