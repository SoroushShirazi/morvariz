// 2026-11-12: cross-entity global search, organization-scoped and permission-aware.
// Results only include entities the caller is authorized to read; the backend is
// authoritative — no record is returned unless the matching store query (itself
// tenant-filtered) finds it.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Search;

public sealed record GlobalSearchResult(
    IReadOnlyList<GlobalSearchCase> Cases,
    IReadOnlyList<GlobalSearchCustomer> Customers,
    IReadOnlyList<GlobalSearchMember> Members,
    int Total);

public sealed record GlobalSearchCase(Guid CaseId, string CaseNumber, string Status);
public sealed record GlobalSearchCustomer(Guid AccountId, string ClinicName, string? CustomerCode, CustomerAccountStatus Status);
public sealed record GlobalSearchMember(Guid MembershipId, string DisplayName, string? Email, string RoleNames);

public sealed class GlobalSearchService(
    ICaseStore cases,
    ICustomerAccountStore customers,
    IMembershipStore memberships,
    IRoleStore roles,
    IUserAccounts users)
{
    public async Task<GlobalSearchResult> SearchAsync(
        MembershipContext ctx, string query, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workflow.read") && !ctx.Has("cases.read") && !ctx.Has("crm.read") && !ctx.Has("users.read"))
            return new GlobalSearchResult([], [], [], 0);

        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;
        var q = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        if (q is { Length: > 100 }) q = q[..100];

        // Per-entity permission gates: a caller with only cases.read must not
        // receive customers or the membership roster (and vice versa).
        var canCases = ctx.Has("workflow.read") || ctx.Has("cases.read");
        var canCustomers = ctx.Has("crm.read");
        var canMembers = ctx.Has("users.read");

        // Bounded per-entity searches so total work stays predictable.
        var scopedBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var casePage = canCases
            ? await cases.SearchAsync(ctx.OrgId, q, null, null, null, false, "updatedDesc", page, pageSize, ct: ct, branchId: scopedBranch)
            : new DentalLab.Application.Cases.Ports.CasePage([], 0);
        var customerPage = canCustomers
            ? await customers.SearchAsync(ctx.OrgId, q, null, page, pageSize, ct)
            : new DentalLab.Application.Crm.Ports.CustomerAccountPage([], 0);
        var members = canMembers
            ? (await memberships.SearchAsync(ctx.OrgId, q, null, ct))
                .Where(m => BranchScope.CanAccess(ctx, m.BranchId)).ToList()
            : new List<Membership>();

        var roleById = new Dictionary<Guid, string>();
        foreach (var role in await roles.ListByOrgAsync(ctx.OrgId, ct))
            roleById[role.RoleId] = role.Name;

        var memberViews = new List<GlobalSearchMember>();
        if (canMembers)
        {
            foreach (var m in members.Take(20))
            {
                var roleIds = await roles.GetMemberRoleIdsAsync(m.MembershipId, ct);
                var roleNames = string.Join(", ", roleById
                    .Where(kv => roleIds.Contains(kv.Key))
                    .Select(kv => kv.Value));
                var account = await users.FindByIdAsync(m.UserId, ct);
                memberViews.Add(new GlobalSearchMember(m.MembershipId,
                    account?.UserName ?? m.MembershipId.ToString(),
                    account?.Email, roleNames));
            }
        }

        var total = casePage.Total + customerPage.Total + members.Count;

        return new GlobalSearchResult(
            casePage.Items.Select(c => new GlobalSearchCase(c.CaseId, c.CaseNumber, c.Status.ToString())).ToList(),
            customerPage.Items.Select(r => new GlobalSearchCustomer(
                r.Account.AccountId, r.Clinic.Name, r.Account.CustomerCode, r.Account.Status)).ToList(),
            memberViews,
            total);
    }
}
