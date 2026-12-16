// Feature 43: branch data-scope policy. A membership with BranchId set is
// BRANCH-SCOPED: branch-aware modules restrict its reads/writes to records of
// its own branch. Org-wide memberships (BranchId == null) keep the existing
// full visibility. Permission evaluation stays org-wide — branch scope is a
// data boundary, never a second role system (Batch48/88 invariant).

using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Enterprise;

public static class BranchScope
{
    /// <summary>True when the membership is scoped to a single branch.</summary>
    public static bool IsScoped(MembershipContext ctx) => ctx.BranchId.HasValue;

    /// <summary>True when a scoped member may access a record with the given
    /// branch. Org-wide members always can. Null recordBranchId = unassigned —
    /// scoped members cannot see unassigned records (they are org-level).</summary>
    public static bool CanAccess(MembershipContext ctx, Guid? recordBranchId) =>
        !ctx.BranchId.HasValue || recordBranchId == ctx.BranchId;

    /// <summary>Fail-closed branch guard for mutations. Returns a Forbidden
    /// error when a branch-scoped member touches another branch's record;
    /// null when access is granted. Call immediately after the OrgId check.</summary>
    public static Error? RequireBranchAccess(MembershipContext ctx, Guid? recordBranchId) =>
        CanAccess(ctx, recordBranchId)
            ? null
            : Errors.Forbidden("Branch-scoped members may only mutate their own branch.");

    /// <summary>Feature 44b: reject-or-default for branch-aware analytics.
    /// A scoped member asking for another branch is forbidden; a null filter
    /// defaults to their own branch. Org-wide members keep the filter as-is.
    /// Returns the denial, or null with the effective filter.</summary>
    public static Error? ResolveBranchFilter(
        MembershipContext ctx, Guid? requested, out Guid? effective)
    {
        if (!ctx.BranchId.HasValue) { effective = requested; return null; }
        if (requested.HasValue && requested.Value != ctx.BranchId.Value)
        {
            effective = null;
            return Errors.Forbidden("Branch-scoped members may only read their own branch.");
        }
        effective = ctx.BranchId;
        return null;
    }
}
