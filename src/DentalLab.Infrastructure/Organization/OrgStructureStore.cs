// 2026-11-12: EF implementation for organizational structure.

using DentalLab.Application.OrgStructure;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using DentalLab.Application.OrgStructure.Ports;

namespace DentalLab.Infrastructure.OrgStructure;

public sealed class OrgStructureStore(OperationsDbContext db) : IOrgStructureStore
{
    public Task<List<OrgUnit>> ListUnitsAsync(Guid orgId, bool includeInactive, CancellationToken ct = default) =>
        db.OrgUnits.AsNoTracking()
            .Where(u => u.OrgId == orgId && (includeInactive || u.IsActive))
            .OrderBy(u => u.SortOrder).ThenBy(u => u.Name).ToListAsync(ct);

    public Task<OrgUnit?> GetUnitAsync(Guid orgId, Guid unitId, CancellationToken ct = default) =>
        db.OrgUnits.FirstOrDefaultAsync(u => u.OrgId == orgId && u.OrgUnitId == unitId, ct);

    public Task AddUnitAsync(OrgUnit unit, CancellationToken ct = default)
    {
        db.OrgUnits.Add(unit);
        return Task.CompletedTask;
    }

    public Task UpdateUnitAsync(OrgUnit unit, CancellationToken ct = default)
    {
        db.OrgUnits.Update(unit);
        return Task.CompletedTask;
    }

    public Task<bool> UnitNameExistsAsync(
        Guid orgId, Guid? parentId, string name, Guid? exceptId, CancellationToken ct = default) =>
        db.OrgUnits.AsNoTracking().AnyAsync(u => u.OrgId == orgId && u.ParentId == parentId
            && u.Name == name && (exceptId == null || u.OrgUnitId != exceptId), ct);

    public Task<List<OrgUnitMember>> ListUnitMemberLinksAsync(
        Guid orgId, Guid unitId, CancellationToken ct = default) =>
        db.OrgUnitMembers.AsNoTracking()
            .Where(m => m.OrgId == orgId && m.OrgUnitId == unitId)
            .OrderByDescending(m => m.IsLead).ThenBy(m => m.JoinedAtUtc).ToListAsync(ct);

    public Task<OrgUnitMember?> GetUnitMemberAsync(
        Guid orgId, Guid unitId, Guid membershipId, CancellationToken ct = default) =>
        db.OrgUnitMembers.FirstOrDefaultAsync(m => m.OrgId == orgId
            && m.OrgUnitId == unitId && m.MembershipId == membershipId, ct);

    public Task AddUnitMemberAsync(OrgUnitMember member, CancellationToken ct = default)
    {
        db.OrgUnitMembers.Add(member);
        return Task.CompletedTask;
    }

    public Task RemoveUnitMemberAsync(OrgUnitMember member, CancellationToken ct = default)
    {
        db.OrgUnitMembers.Remove(member);
        return Task.CompletedTask;
    }

    public Task<List<JobPosition>> ListPositionsAsync(
        Guid orgId, bool includeInactive, CancellationToken ct = default) =>
        db.JobPositions.AsNoTracking()
            .Where(p => p.OrgId == orgId && (includeInactive || p.IsActive))
            .OrderBy(p => p.Title).ToListAsync(ct);

    public Task<JobPosition?> GetPositionAsync(
        Guid orgId, Guid positionId, CancellationToken ct = default) =>
        db.JobPositions.FirstOrDefaultAsync(p => p.OrgId == orgId && p.JobPositionId == positionId, ct);

    public Task AddPositionAsync(JobPosition position, CancellationToken ct = default)
    {
        db.JobPositions.Add(position);
        return Task.CompletedTask;
    }

    public Task UpdatePositionAsync(JobPosition position, CancellationToken ct = default)
    {
        db.JobPositions.Update(position);
        return Task.CompletedTask;
    }

    public Task<bool> PositionCodeExistsAsync(
        Guid orgId, string code, Guid? exceptId, CancellationToken ct = default) =>
        db.JobPositions.AsNoTracking().AnyAsync(p => p.OrgId == orgId && p.Code == code
            && (exceptId == null || p.JobPositionId != exceptId), ct);

    public Task<int> CountPositionAssignmentsAsync(
        Guid orgId, Guid positionId, CancellationToken ct = default) =>
        db.MembershipPositions.AsNoTracking().CountAsync(p => p.OrgId == orgId
            && p.JobPositionId == positionId && p.EffectiveToUtc == null, ct);

    public Task<List<MembershipPosition>> ListMembershipPositionsAsync(
        Guid orgId, Guid? membershipId, CancellationToken ct = default)
    {
        var q = db.MembershipPositions.AsNoTracking()
            .Where(p => p.OrgId == orgId);
        if (membershipId is { } id) q = q.Where(p => p.MembershipId == id);
        return q.OrderByDescending(p => p.EffectiveFromUtc).ToListAsync(ct);
    }

    public Task<MembershipPosition?> GetMembershipPositionAsync(
        Guid orgId, Guid id, CancellationToken ct = default) =>
        db.MembershipPositions.FirstOrDefaultAsync(p => p.OrgId == orgId
            && p.MembershipPositionId == id, ct);

    public Task AddMembershipPositionAsync(MembershipPosition position, CancellationToken ct = default)
    {
        db.MembershipPositions.Add(position);
        return Task.CompletedTask;
    }

    public Task UpdateMembershipPositionAsync(MembershipPosition position, CancellationToken ct = default)
    {
        db.MembershipPositions.Update(position);
        return Task.CompletedTask;
    }

    public async Task EndOpenMembershipPositionsAsync(
        Guid orgId, Guid membershipId, Guid positionId, DateTimeOffset atUtc,
        CancellationToken ct = default)
    {
        var rows = await db.MembershipPositions
            .Where(p => p.OrgId == orgId && p.MembershipId == membershipId
                && p.JobPositionId == positionId && p.EffectiveToUtc == null)
            .ToListAsync(ct);
        foreach (var row in rows) row.EffectiveToUtc = atUtc;
    }

    public async Task ClearPrimaryPositionsAsync(
        Guid orgId, Guid membershipId, DateTimeOffset atUtc, CancellationToken ct = default)
    {
        var rows = await db.MembershipPositions
            .Where(p => p.OrgId == orgId && p.MembershipId == membershipId
                && p.IsPrimary && p.EffectiveToUtc == null)
            .ToListAsync(ct);
        foreach (var row in rows) row.EffectiveToUtc = atUtc;
    }

    public async Task<List<OrgMemberInfo>> ListMemberInfoAsync(
        Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default)
    {
        if (membershipIds.Count == 0) return [];
        var ids = membershipIds.ToList();
        var rows = await (
            from m in db.Memberships.AsNoTracking()
            join u in db.Users.AsNoTracking() on m.UserId equals u.Id into users
            from u in users.DefaultIfEmpty()
            where m.OrgId == orgId && m.Status == MembershipStatus.Active && ids.Contains(m.MembershipId)
            select new
            {
                m.MembershipId,
                m.UserId,
                Name = u == null ? null : u.DisplayName,
                Email = u == null ? null : u.Email
            }).ToListAsync(ct);
        return rows.Select(r => new OrgMemberInfo(
            r.MembershipId,
            string.IsNullOrWhiteSpace(r.Name) ? (r.Email ?? r.UserId.ToString()) : r.Name!,
            r.Email)).ToList();
    }
}
