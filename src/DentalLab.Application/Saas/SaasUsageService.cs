// Batch96: transparent usage metering (live computed, never a stored
// ledger). Every meter cites its source, unit, window and counting rule.
// No limits are invented here: enforcement, if ever approved, must read an
// explicit override/limit — this service only reports. Units never mixed
// (members ≠ branches ≠ bytes ≠ requests), currencies never converted.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Ops.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Saas;

public sealed record UsageMeter(
    string MeterKey, string DisplayName, string Unit, long Value,
    string Window, string Source, string CountingRule);

public sealed class SaasUsageService(
    IMembershipStore memberships,
    IInvitationStore invitations,
    IOrganizationStore orgs,
    IClock clock)
{
    // Meter identifiers are stable API: meter key, unit and window are part of
    // the contract (see usage-metering doc). Additions only, never renames.
    public async Task<Result<IReadOnlyList<UsageMeter>>> GetAsync(
        MembershipContext ctx, IUsageProbe probe, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<UsageMeter>>.Fail(Errors.Forbidden());
        var members = await memberships.ListByOrgAsync(ctx.OrgId, ct);
        var activeMembers = members.Count(m => m.Status == Domain.Identity.MembershipStatus.Active);
        var pending = await invitations.ListPendingByOrgAsync(ctx.OrgId, ct);
        var now = clock.UtcNow;
        var invited = pending.Count(i => i.ExpiresAtUtc > now);

        var branches = await orgs.ListBranchesAsync(ctx.OrgId, ct);
        var storage = await probe.StorageAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<UsageMeter>>.Ok(new List<UsageMeter>
        {
            new("members.active", "Active members", "members", activeMembers,
                "current snapshot", "identity.Memberships (Status=Active)",
                "counts Active memberships once each; suspended/removed excluded"),
            new("members.invited", "Outstanding invitations", "invitations", invited,
                "current snapshot", "identity.Invitations (pending, unexpired)",
                "counts pending unexpired invites; expired invitations never block seats"),
            new("branches.total", "Branches", "branches", branches.Count,
                "current snapshot", "org.Branches",
                "counts all branch rows including inactive; branches are routing scopes, never tenants"),
            new("storage.used-bytes", "File storage used", "bytes", storage.UsedBytes,
                "current snapshot", "files.DigitalAssets (SizeBytes sum) vs FileStorage:MaxBytes cap",
                "sums stored-asset bytes; cap from configuration, never a quota"),
            new("storage.files", "Stored files", "files", storage.FileCount,
                "current snapshot", "files.DigitalAssets (count)",
                "counts asset rows with stored bytes"),
        });
    }
}

/// <summary>Minimal storage probe so usage metering never duplicates the
/// file-store logic: the Infrastructure adapter delegates to the ops store.</summary>
public interface IUsageProbe
{
    Task<(long UsedBytes, int FileCount)> StorageAsync(Guid orgId, CancellationToken ct = default);
}
