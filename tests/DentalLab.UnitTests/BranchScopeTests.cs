// Feature 43: branch data-scope policy (pure, no I/O).

using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

public sealed class BranchScopeTests
{
    private static MembershipContext Ctx(Guid? branchId, bool owner = false) => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), branchId, owner, [], 1);

    [Fact]
    public void Org_wide_members_are_not_scoped_and_can_access_everything()
    {
        var ctx = Ctx(null);
        Assert.False(BranchScope.IsScoped(ctx));
        Assert.True(BranchScope.CanAccess(ctx, null));
        Assert.True(BranchScope.CanAccess(ctx, Guid.NewGuid()));
    }

    [Fact]
    public void Scoped_members_access_only_their_branch()
    {
        var branch = Guid.NewGuid();
        var ctx = Ctx(branch);
        Assert.True(BranchScope.IsScoped(ctx));
        Assert.True(BranchScope.CanAccess(ctx, branch));
        Assert.False(BranchScope.CanAccess(ctx, Guid.NewGuid()));
        Assert.False(BranchScope.CanAccess(ctx, null)); // unassigned is org-level
    }
}
