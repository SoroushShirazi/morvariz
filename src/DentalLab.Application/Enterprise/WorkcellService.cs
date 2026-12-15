// Batch88: workcells — named production groupings with explicit equipment
// links. No capacity promises, no rosters: capacity derives from recorded
// work, people assign via production tasks.

using DentalLab.Application.Audit;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Enterprise.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Enterprise;

public sealed record WorkcellDetails(
    Guid WorkcellId, Guid? BranchId, string? BranchName, string Name, string? Code,
    string? Category, bool IsActive, int EquipmentCount,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class WorkcellService(
    IWorkcellStore workcells,
    IWorkcellEquipmentLinkStore links,
    IEquipmentStore equipment,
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

    private async Task<Result<Domain.Organization.Branch>> LoadBranchAsync(
        MembershipContext ctx, Guid branchId, CancellationToken ct)
    {
        var all = await orgs.ListBranchesAsync(ctx.OrgId, ct);
        var branch = all.FirstOrDefault(b => b.BranchId == branchId);
        if (branch is null || branch.OrgId != ctx.OrgId)
            return Result<Domain.Organization.Branch>.Fail(Errors.NotFound("branch", branchId.ToString()));
        if (!branch.IsActive)
            return Result<Domain.Organization.Branch>.Fail(Errors.Validation("Workcells cannot attach to an inactive branch."));
        return Result<Domain.Organization.Branch>.Ok(branch);
    }

    public async Task<Result<IReadOnlyList<WorkcellDetails>>> SearchAsync(
        MembershipContext ctx, string? query, Guid? branchId, bool? isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<IReadOnlyList<WorkcellDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<WorkcellDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        if (branchId.HasValue)
        {
            var loaded = await LoadBranchAsync(ctx, branchId.Value, ct);
            if (loaded.IsFailure) return Result<IReadOnlyList<WorkcellDetails>>.Fail(loaded.Error);
        }
        // Feature 43: branch-scoped members search their branch only.
        if (BranchScope.IsScoped(ctx))
        {
            if (branchId.HasValue && branchId != ctx.BranchId)
                return Result<IReadOnlyList<WorkcellDetails>>.Fail(Errors.Forbidden(
                    "Branch-scoped members can only search their own branch."));
            branchId = ctx.BranchId;
        }
        var rows = await workcells.SearchAsync(ctx.OrgId, query, branchId, isActive, 50, ct);
        return Result<IReadOnlyList<WorkcellDetails>>.Ok(await ToDetailsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<WorkcellDetails>> GetAsync(
        MembershipContext ctx, Guid workcellId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.read")) return Result<WorkcellDetails>.Fail(Errors.Forbidden());
        var row = await workcells.GetAsync(workcellId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<WorkcellDetails>.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        // Feature 43: branch-scoped members only read their own branch's workcells.
        if (BranchScope.IsScoped(ctx) && row.BranchId != ctx.BranchId)
            return Result<WorkcellDetails>.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        return Result<WorkcellDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<WorkcellDetails>> CreateAsync(
        MembershipContext ctx, string name, string? code, string? category, Guid? branchId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result<WorkcellDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkcellDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<WorkcellDetails>.Fail(Errors.Validation("Name is required (2-200 characters)."));
        code = BlankToNull(code);
        if (code is not null)
        {
            if (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$"))
                return Result<WorkcellDetails>.Fail(Errors.Validation("Code must be 1-32 characters (letters, digits, dashes)."));
            if (await workcells.GetByCodeAsync(ctx.OrgId, code, ct) is not null)
                return Result<WorkcellDetails>.Fail(Errors.Conflict($"A workcell with code '{code}' already exists."));
        }
        category = BlankToNull(category);
        if (category is not null && category.Length > 64)
            return Result<WorkcellDetails>.Fail(Errors.Validation("Category is limited to 64 characters."));
        if (branchId.HasValue)
        {
            var loaded = await LoadBranchAsync(ctx, branchId.Value, ct);
            if (loaded.IsFailure) return Result<WorkcellDetails>.Fail(loaded.Error);
        }
        // Feature 43: branch-scoped members can only create workcells in their branch.
        if (BranchScope.IsScoped(ctx) && branchId != ctx.BranchId)
            return Result<WorkcellDetails>.Fail(Errors.Forbidden(
                "Branch-scoped members can only create workcells in their own branch."));
        var row = new Workcell
        {
            WorkcellId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            BranchId = branchId,
            Name = name,
            Code = code,
            Category = category,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await workcells.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkcellDetails>.Fail(Errors.Conflict("Workcell changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "enterprise.workcell.created",
            "workcell", row.WorkcellId.ToString(), "success", detail: name, ct: ct);
        return Result<WorkcellDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<WorkcellDetails>> SetStatusAsync(
        MembershipContext ctx, Guid workcellId, bool enable, CancellationToken ct = default)
    {
        var perm = enable ? "equipment.manage" : "equipment.retire";
        if (!ctx.Has(perm)) return Result<WorkcellDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<WorkcellDetails>.Fail(writable.Error);
        var row = await workcells.GetAsync(workcellId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<WorkcellDetails>.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, row.BranchId);
        if (scopeDenied is not null) return Result<WorkcellDetails>.Fail(scopeDenied);
        row.IsActive = enable;
        await workcells.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<WorkcellDetails>.Fail(Errors.Conflict("Workcell changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            enable ? "enterprise.workcell.enabled" : "enterprise.workcell.retired",
            "workcell", row.WorkcellId.ToString(), "success", ct: ct);
        return Result<WorkcellDetails>.Ok((await ToDetailsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result> LinkEquipmentAsync(
        MembershipContext ctx, Guid workcellId, Guid equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await workcells.GetAsync(workcellId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, row.BranchId);
        if (scopeDenied is not null) return Result.Fail(scopeDenied);
        var eq = await equipment.GetAsync(equipmentId, ct);
        if (eq is null || eq.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        if (await links.ExistsAsync(ctx.OrgId, workcellId, equipmentId, ct))
            return Result.Fail(Errors.Conflict("This equipment is already linked to the workcell."));
        await links.AddAsync(new WorkcellEquipmentLink
        {
            WorkcellEquipmentLinkId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            WorkcellId = workcellId,
            EquipmentId = equipmentId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Link changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "enterprise.workcell.equipment-linked",
            "workcell", workcellId.ToString(), "success", detail: equipmentId.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> UnlinkEquipmentAsync(
        MembershipContext ctx, Guid workcellId, Guid equipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("equipment.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await workcells.GetAsync(workcellId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("workcell", workcellId.ToString()));
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, row.BranchId);
        if (scopeDenied is not null) return Result.Fail(scopeDenied);
        var existing = (await links.ListForWorkcellAsync(ctx.OrgId, workcellId, ct))
            .FirstOrDefault(l => l.EquipmentId == equipmentId);
        if (existing is null)
            return Result.Fail(Errors.NotFound("workcell-equipment-link", equipmentId.ToString()));
        await links.RemoveAsync(existing, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Link changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "enterprise.workcell.equipment-unlinked",
            "workcell", workcellId.ToString(), "success", detail: equipmentId.ToString(), ct: ct);
        return Result.Ok();
    }

    private async Task<List<WorkcellDetails>> ToDetailsAsync(Guid orgId, IReadOnlyList<Workcell> rows, CancellationToken ct)
    {
        var out_ = new List<WorkcellDetails>();
        var branches = await orgs.ListBranchesAsync(orgId, ct);
        foreach (var r in rows)
        {
            var branchName = r.BranchId.HasValue
                ? branches.FirstOrDefault(b => b.BranchId == r.BranchId.Value)?.Name : null;
            var count = (await links.ListForWorkcellAsync(orgId, r.WorkcellId, ct)).Count;
            out_.Add(new WorkcellDetails(r.WorkcellId, r.BranchId, branchName, r.Name, r.Code,
                r.Category, r.IsActive, count, r.CreatedByMembershipId, r.CreatedAtUtc));
        }
        return out_;
    }
}
