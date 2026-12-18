// Application port (module-local contract lives under a Ports namespace).

using DentalLab.Domain.Organization;

namespace DentalLab.Application.OrgStructure.Ports;

public interface IOrgStructureStore
{
    Task<List<OrgUnit>> ListUnitsAsync(Guid orgId, bool includeInactive, CancellationToken ct = default);
    Task<OrgUnit?> GetUnitAsync(Guid orgId, Guid unitId, CancellationToken ct = default);
    Task AddUnitAsync(OrgUnit unit, CancellationToken ct = default);
    Task UpdateUnitAsync(OrgUnit unit, CancellationToken ct = default);
    Task<bool> UnitNameExistsAsync(Guid orgId, Guid? parentId, string name, Guid? exceptId, CancellationToken ct = default);

    Task<List<OrgUnitMember>> ListUnitMemberLinksAsync(Guid orgId, Guid unitId, CancellationToken ct = default);
    Task<OrgUnitMember?> GetUnitMemberAsync(Guid orgId, Guid unitId, Guid membershipId, CancellationToken ct = default);
    Task AddUnitMemberAsync(OrgUnitMember member, CancellationToken ct = default);
    Task RemoveUnitMemberAsync(OrgUnitMember member, CancellationToken ct = default);

    Task<List<JobPosition>> ListPositionsAsync(Guid orgId, bool includeInactive, CancellationToken ct = default);
    Task<JobPosition?> GetPositionAsync(Guid orgId, Guid positionId, CancellationToken ct = default);
    Task AddPositionAsync(JobPosition position, CancellationToken ct = default);
    Task UpdatePositionAsync(JobPosition position, CancellationToken ct = default);
    Task<bool> PositionCodeExistsAsync(Guid orgId, string code, Guid? exceptId, CancellationToken ct = default);
    Task<int> CountPositionAssignmentsAsync(Guid orgId, Guid positionId, CancellationToken ct = default);

    Task<List<MembershipPosition>> ListMembershipPositionsAsync(Guid orgId, Guid? membershipId, CancellationToken ct = default);
    Task<MembershipPosition?> GetMembershipPositionAsync(Guid orgId, Guid id, CancellationToken ct = default);
    Task AddMembershipPositionAsync(MembershipPosition position, CancellationToken ct = default);
    Task UpdateMembershipPositionAsync(MembershipPosition position, CancellationToken ct = default);
    Task EndOpenMembershipPositionsAsync(Guid orgId, Guid membershipId, Guid positionId, DateTimeOffset atUtc, CancellationToken ct = default);
    Task ClearPrimaryPositionsAsync(Guid orgId, Guid membershipId, DateTimeOffset atUtc, CancellationToken ct = default);

    Task<List<OrgMemberInfo>> ListMemberInfoAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default);
}
