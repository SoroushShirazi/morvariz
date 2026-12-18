// Organizational structure service (units/departments/teams/positions).
// Structure is descriptive, never an authorization source: roles remain the only
// permission source. All operations are tenant-pinned and audited.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Application.OrgStructure.Ports;

namespace DentalLab.Application.OrgStructure;

public sealed class OrgStructureService(
    IOrgStructureStore store,
    IOrganizationStore orgs,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    private static bool CanRead(MembershipContext ctx) =>
        ctx.Has("org.structure.read") || ctx.Has("users.read") || ctx.Has("workflow.manage");

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<List<OrgUnitView>>> ListUnitsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!CanRead(ctx)) return Result<List<OrgUnitView>>.Fail(Errors.Forbidden());
        var units = await store.ListUnitsAsync(ctx.OrgId, true, ct);
        var links = new List<OrgUnitMember>();
        foreach (var unit in units)
            links.AddRange(await store.ListUnitMemberLinksAsync(ctx.OrgId, unit.OrgUnitId, ct));
        var memberIds = links.Select(l => l.MembershipId)
            .Concat(units.Where(u => u.ManagerMembershipId.HasValue)
                .Select(u => u.ManagerMembershipId!.Value))
            .Distinct().ToList();
        var members = await store.ListMemberInfoAsync(ctx.OrgId, memberIds, ct);
        var memberById = members.ToDictionary(m => m.MembershipId);

        var views = units.Select(unit =>
        {
            var unitLinks = links.Where(l => l.OrgUnitId == unit.OrgUnitId).ToList();
            var managerName = unit.ManagerMembershipId is { } managerId
                && memberById.TryGetValue(managerId, out var manager)
                ? manager.DisplayName : null;
            var memberViews = unitLinks.Select(link => new OrgUnitMemberRef(
                link.MembershipId,
                memberById.TryGetValue(link.MembershipId, out var m) ? m.DisplayName : link.MembershipId.ToString(),
                memberById.TryGetValue(link.MembershipId, out var me) ? me.Email : null,
                link.IsLead, link.JoinedAtUtc)).ToList();
            return new OrgUnitView(
                unit.OrgUnitId, unit.ParentId, unit.Name, unit.Kind.ToString(), unit.Description,
                unit.ManagerMembershipId, managerName, unit.SortOrder, unit.IsActive,
                unitLinks.Count, memberViews);
        }).OrderBy(u => u.SortOrder).ThenBy(u => u.Name).ToList();
        return Result<List<OrgUnitView>>.Ok(views);
    }

    public async Task<Result<OrgUnitView>> CreateUnitAsync(
        MembershipContext ctx, OrgUnitInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result<OrgUnitView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OrgUnitView>.Fail(writable.Error);
        var check = await ValidateUnitAsync(ctx, null, input, ct);
        if (check.Error is not null) return Result<OrgUnitView>.Fail(check.Error);

        var unit = new OrgUnit
        {
            OrgUnitId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ParentId = input.ParentId,
            Name = input.Name.Trim(),
            Kind = check.Kind,
            ManagerMembershipId = input.ManagerMembershipId,
            Description = string.IsNullOrWhiteSpace(input.Description)
                ? null : input.Description.Trim()[..Math.Min(1000, input.Description.Trim().Length)],
            SortOrder = input.SortOrder,
            IsActive = input.IsActive,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await store.AddUnitAsync(unit, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "org-unit.created", "org-unit", unit.OrgUnitId.ToString(), "success", detail: unit.Name, ct: ct);
        await uow.SaveChangesAsync(ct);
        return await GetUnitViewAsync(ctx, unit.OrgUnitId, ct);
    }

    public async Task<Result<OrgUnitView>> UpdateUnitAsync(
        MembershipContext ctx, Guid unitId, OrgUnitInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result<OrgUnitView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<OrgUnitView>.Fail(writable.Error);
        var unit = await store.GetUnitAsync(ctx.OrgId, unitId, ct);
        if (unit is null) return Result<OrgUnitView>.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        if (input.ParentId == unitId)
            return Result<OrgUnitView>.Fail(Errors.Validation("A unit cannot be its own parent."));
        if (input.ParentId is { } parentId)
        {
            var units = await store.ListUnitsAsync(ctx.OrgId, true, ct);
            if (units.All(u => u.OrgUnitId != parentId))
                return Result<OrgUnitView>.Fail(Errors.NotFound("org-unit", parentId.ToString()));
            if (IsDescendant(units, parentId, unitId))
                return Result<OrgUnitView>.Fail(Errors.Validation("A unit cannot be moved under its own child."));
        }
        var check = await ValidateUnitAsync(ctx, unitId, input, ct);
        if (check.Error is not null) return Result<OrgUnitView>.Fail(check.Error);

        unit.ParentId = input.ParentId;
        unit.Name = input.Name.Trim();
        unit.Kind = check.Kind;
        unit.ManagerMembershipId = input.ManagerMembershipId;
        unit.Description = string.IsNullOrWhiteSpace(input.Description)
            ? null : input.Description.Trim()[..Math.Min(1000, input.Description.Trim().Length)];
        unit.SortOrder = input.SortOrder;
        unit.IsActive = input.IsActive;
        unit.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateUnitAsync(unit, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "org-unit.updated", "org-unit", unitId.ToString(), "success", detail: unit.Name, ct: ct);
        await uow.SaveChangesAsync(ct);
        return await GetUnitViewAsync(ctx, unitId, ct);
    }

    public async Task<Result> AddMemberAsync(
        MembershipContext ctx, Guid unitId, OrgUnitMemberInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var unit = await store.GetUnitAsync(ctx.OrgId, unitId, ct);
        if (unit is null) return Result.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        var member = await store.ListMemberInfoAsync(ctx.OrgId, [input.MembershipId], ct);
        if (member.Count == 0) return Result.Fail(Errors.NotFound("membership", input.MembershipId.ToString()));
        if (await store.GetUnitMemberAsync(ctx.OrgId, unitId, input.MembershipId, ct) is not null)
            return Result.Fail(Errors.Conflict("This member already belongs to the unit."));

        await store.AddUnitMemberAsync(new OrgUnitMember
        {
            OrgUnitMemberId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            OrgUnitId = unitId,
            MembershipId = input.MembershipId,
            IsLead = input.IsLead,
            JoinedAtUtc = clock.UtcNow
        }, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "org-unit.member-added", "org-unit", unitId.ToString(), "success",
            detail: input.MembershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> RemoveMemberAsync(
        MembershipContext ctx, Guid unitId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var unit = await store.GetUnitAsync(ctx.OrgId, unitId, ct);
        if (unit is null) return Result.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        var link = await store.GetUnitMemberAsync(ctx.OrgId, unitId, membershipId, ct);
        if (link is null) return Result.Fail(Errors.NotFound("org-unit-member", membershipId.ToString()));
        if (unit.ManagerMembershipId == membershipId)
            return Result.Fail(Errors.Conflict("Assign another manager before removing this member."));
        await store.RemoveUnitMemberAsync(link, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "org-unit.member-removed", "org-unit", unitId.ToString(), "success",
            detail: membershipId.ToString(), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<List<JobPositionView>>> ListPositionsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!CanRead(ctx)) return Result<List<JobPositionView>>.Fail(Errors.Forbidden());
        var positions = await store.ListPositionsAsync(ctx.OrgId, true, ct);
        var views = new List<JobPositionView>(positions.Count);
        foreach (var position in positions)
            views.Add(new JobPositionView(position.JobPositionId, position.Title, position.Code,
                position.Description, position.IsActive,
                await store.CountPositionAssignmentsAsync(ctx.OrgId, position.JobPositionId, ct)));
        return Result<List<JobPositionView>>.Ok(views);
    }

    public async Task<Result<JobPositionView>> CreatePositionAsync(
        MembershipContext ctx, JobPositionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result<JobPositionView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<JobPositionView>.Fail(writable.Error);
        var check = await ValidatePositionAsync(ctx, null, input, ct);
        if (check is not null) return Result<JobPositionView>.Fail(check);

        var position = new JobPosition
        {
            JobPositionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Title = input.Title.Trim(),
            Code = string.IsNullOrWhiteSpace(input.Code) ? null : input.Code.Trim().ToUpperInvariant(),
            Description = string.IsNullOrWhiteSpace(input.Description)
                ? null : input.Description.Trim()[..Math.Min(1000, input.Description.Trim().Length)],
            IsActive = input.IsActive,
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddPositionAsync(position, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "job-position.created", "job-position", position.JobPositionId.ToString(), "success",
            detail: position.Title, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<JobPositionView>.Ok(new JobPositionView(position.JobPositionId, position.Title,
            position.Code, position.Description, position.IsActive, 0));
    }

    public async Task<Result<JobPositionView>> UpdatePositionAsync(
        MembershipContext ctx, Guid positionId, JobPositionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result<JobPositionView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<JobPositionView>.Fail(writable.Error);
        var position = await store.GetPositionAsync(ctx.OrgId, positionId, ct);
        if (position is null) return Result<JobPositionView>.Fail(Errors.NotFound("job-position", positionId.ToString()));
        var check = await ValidatePositionAsync(ctx, positionId, input, ct);
        if (check is not null) return Result<JobPositionView>.Fail(check);
        position.Title = input.Title.Trim();
        position.Code = string.IsNullOrWhiteSpace(input.Code) ? null : input.Code.Trim().ToUpperInvariant();
        position.Description = string.IsNullOrWhiteSpace(input.Description)
            ? null : input.Description.Trim()[..Math.Min(1000, input.Description.Trim().Length)];
        position.IsActive = input.IsActive;
        await store.UpdatePositionAsync(position, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "job-position.updated", "job-position", positionId.ToString(), "success",
            detail: position.Title, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<JobPositionView>.Ok(new JobPositionView(position.JobPositionId, position.Title,
            position.Code, position.Description, position.IsActive,
            await store.CountPositionAssignmentsAsync(ctx.OrgId, positionId, ct)));
    }

    public async Task<Result<List<MembershipPositionView>>> ListMembershipPositionsAsync(
        MembershipContext ctx, Guid? membershipId, CancellationToken ct = default)
    {
        if (!CanRead(ctx)) return Result<List<MembershipPositionView>>.Fail(Errors.Forbidden());
        if (membershipId is { } requested && requested != ctx.MembershipId && !ctx.Has("users.read"))
            return Result<List<MembershipPositionView>>.Fail(Errors.Forbidden());
        var rows = await store.ListMembershipPositionsAsync(ctx.OrgId, membershipId, ct);
        var positions = await store.ListPositionsAsync(ctx.OrgId, true, ct);
        var positionById = positions.ToDictionary(p => p.JobPositionId, p => p.Title);
        var units = await store.ListUnitsAsync(ctx.OrgId, true, ct);
        var unitById = units.ToDictionary(u => u.OrgUnitId, u => u.Name);
        var memberInfo = await store.ListMemberInfoAsync(ctx.OrgId,
            rows.Select(r => r.MembershipId).Distinct().ToList(), ct);
        var memberById = memberInfo.ToDictionary(m => m.MembershipId);
        return Result<List<MembershipPositionView>>.Ok(rows.Select(row => new MembershipPositionView(
            row.MembershipPositionId, row.MembershipId,
            memberById.TryGetValue(row.MembershipId, out var m) ? m.DisplayName : row.MembershipId.ToString(),
            row.JobPositionId,
            positionById.TryGetValue(row.JobPositionId, out var title) ? title : "?",
            row.OrgUnitId,
            row.OrgUnitId is { } unit && unitById.TryGetValue(unit, out var unitName) ? unitName : null,
            row.IsPrimary, row.EffectiveFromUtc, row.EffectiveToUtc)).ToList());
    }

    public async Task<Result<MembershipPositionView>> AssignPositionAsync(
        MembershipContext ctx, Guid membershipId, MembershipPositionInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result<MembershipPositionView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MembershipPositionView>.Fail(writable.Error);
        var memberCheck = await store.ListMemberInfoAsync(ctx.OrgId, [membershipId], ct);
        if (memberCheck.Count == 0)
            return Result<MembershipPositionView>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        var position = await store.GetPositionAsync(ctx.OrgId, input.JobPositionId, ct);
        if (position is null || !position.IsActive)
            return Result<MembershipPositionView>.Fail(Errors.NotFound("job-position", input.JobPositionId.ToString()));
        if (input.OrgUnitId is { } unitId)
        {
            var unit = await store.GetUnitAsync(ctx.OrgId, unitId, ct);
            if (unit is null || !unit.IsActive)
                return Result<MembershipPositionView>.Fail(Errors.NotFound("org-unit", unitId.ToString()));
        }

        var now = clock.UtcNow;
        if (input.IsPrimary)
            await store.ClearPrimaryPositionsAsync(ctx.OrgId, membershipId, now, ct);
        await store.EndOpenMembershipPositionsAsync(ctx.OrgId, membershipId, input.JobPositionId, now, ct);
        var row = new MembershipPosition
        {
            MembershipPositionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = membershipId,
            JobPositionId = input.JobPositionId,
            OrgUnitId = input.OrgUnitId,
            IsPrimary = input.IsPrimary,
            EffectiveFromUtc = now
        };
        await store.AddMembershipPositionAsync(row, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "membership-position.assigned", "membership", membershipId.ToString(), "success",
            detail: position.Title, ct: ct);
        await uow.SaveChangesAsync(ct);
        var unitName = input.OrgUnitId is { } u
            ? (await store.GetUnitAsync(ctx.OrgId, u, ct))?.Name : null;
        return Result<MembershipPositionView>.Ok(new MembershipPositionView(
            row.MembershipPositionId, membershipId, membershipId.ToString(), position.JobPositionId,
            position.Title, input.OrgUnitId, unitName, row.IsPrimary, row.EffectiveFromUtc, null));
    }

    public async Task<Result> EndPositionAsync(
        MembershipContext ctx, Guid membershipPositionId, CancellationToken ct = default)
    {
        if (!ctx.Has("org.structure.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await store.GetMembershipPositionAsync(ctx.OrgId, membershipPositionId, ct);
        if (row is null) return Result.Fail(Errors.NotFound("membership-position", membershipPositionId.ToString()));
        if (row.EffectiveToUtc is not null) return Result.Fail(Errors.Conflict("This position assignment is already closed."));
        row.EffectiveToUtc = clock.UtcNow;
        await store.UpdateMembershipPositionAsync(row, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "membership-position.ended", "membership", row.MembershipId.ToString(), "success",
            ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    // ------------------------------------------------------------------ helpers

    private async Task<Result<OrgUnitView>> GetUnitViewAsync(
        MembershipContext ctx, Guid unitId, CancellationToken ct)
    {
        var list = await ListUnitsAsync(ctx, ct);
        if (list.IsFailure) return Result<OrgUnitView>.Fail(list.Error);
        var unit = list.Value.FirstOrDefault(u => u.OrgUnitId == unitId);
        return unit is null
            ? Result<OrgUnitView>.Fail(Errors.NotFound("org-unit", unitId.ToString()))
            : Result<OrgUnitView>.Ok(unit);
    }

    private sealed record UnitValidation(Error? Error, OrgUnitKind Kind);

    private async Task<UnitValidation> ValidateUnitAsync(
        MembershipContext ctx, Guid? exceptId, OrgUnitInput input, CancellationToken ct)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 160)
            return new UnitValidation(Errors.Validation("Unit name must be 2-160 characters."), OrgUnitKind.Department);
        if (!Enum.TryParse<OrgUnitKind>(input.Kind, true, out var kind))
            return new UnitValidation(Errors.Validation("Unknown unit kind."), OrgUnitKind.Department);
        if (input.SortOrder is < 0 or > 10000)
            return new UnitValidation(Errors.Validation("Sort order must be 0-10000."), kind);
        if (input.ParentId is { } parentId)
        {
            var parent = await store.GetUnitAsync(ctx.OrgId, parentId, ct);
            if (parent is null)
                return new UnitValidation(Errors.NotFound("org-unit", parentId.ToString()), kind);
        }
        if (input.ManagerMembershipId is { } managerId)
        {
            var manager = await store.ListMemberInfoAsync(ctx.OrgId, [managerId], ct);
            if (manager.Count == 0)
                return new UnitValidation(Errors.NotFound("membership", managerId.ToString()), kind);
        }
        if (await store.UnitNameExistsAsync(ctx.OrgId, input.ParentId, name, exceptId, ct))
            return new UnitValidation(Errors.Conflict("A unit with this name already exists at this level."), kind);
        return new UnitValidation(null, kind);
    }

    private async Task<Error?> ValidatePositionAsync(
        MembershipContext ctx, Guid? exceptId, JobPositionInput input, CancellationToken ct)
    {
        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 160)
            return Errors.Validation("Position title must be 2-160 characters.");
        var code = string.IsNullOrWhiteSpace(input.Code) ? null : input.Code.Trim().ToUpperInvariant();
        if (code is { Length: > 40 })
            return Errors.Validation("Position code must be at most 40 characters.");
        if (code is not null && await store.PositionCodeExistsAsync(ctx.OrgId, code, exceptId, ct))
            return Errors.Conflict("A position with this code already exists.");
        return null;
    }

    private static bool IsDescendant(
        IReadOnlyList<OrgUnit> units, Guid candidateParentId, Guid unitId)
    {
        var current = candidateParentId;
        for (var depth = 0; depth < 50; depth++)
        {
            if (current == unitId) return true;
            var parent = units.FirstOrDefault(u => u.OrgUnitId == current)?.ParentId;
            if (parent is null) return false;
            current = parent.Value;
        }
        return true;
    }
}
