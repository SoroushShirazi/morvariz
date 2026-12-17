// Feature 01 — Clinic Portal notification preferences (own membership only).
// Stores in-app notification category toggles; the delivery dispatcher enforces
// them for outbox-delivered portal notifications.

using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Portal;

public sealed record PortalNotificationPreferenceInput(
    bool CaseUpdates, bool Collaboration, bool Delivery, bool Billing);

public sealed class PortalNotificationPreferenceService(
    IPortalNotificationPreferenceStore preferences,
    IMembershipStore memberships,
    ICustomerAccountStore customerAccounts,
    IOrganizationStore orgs,
    IUnitOfWork uow,
    IClock clock)
{
    private async Task<Result<(Membership Membership, PortalNotificationPreferences Current)>> ResolveAsync(
        MembershipContext ctx, bool write, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<(Membership, PortalNotificationPreferences)>.Fail(
                Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.OrgId != ctx.OrgId || membership.Status != MembershipStatus.Active)
            return Result<(Membership, PortalNotificationPreferences)>.Fail(Errors.Forbidden("Portal access requires an active membership."));
        var accountStatus = (await customerAccounts.GetByClinicAsync(ctx.OrgId, ctx.PortalClinicId.Value, ct))?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(accountStatus))
            return Result<(Membership, PortalNotificationPreferences)>.Fail(
                Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        if (write)
        {
            var org = await orgs.GetAsync(ctx.OrgId, ct);
            if (org is null || org.Status != OrgStatus.Active)
                return Result<(Membership, PortalNotificationPreferences)>.Fail(
                    Errors.Forbidden("This organization is suspended; writes are blocked."));
        }
        var row = await preferences.GetAsync(ctx.MembershipId, ct);
        var current = row is null
            ? PortalNotificationPreferences.Default
            : new PortalNotificationPreferences(row.CaseUpdates, row.Collaboration, row.Delivery, row.Billing);
        return Result<(Membership, PortalNotificationPreferences)>.Ok((membership, current));
    }

    public async Task<Result<PortalNotificationPreferences>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var resolved = await ResolveAsync(ctx, write: false, ct);
        return resolved.IsSuccess
            ? Result<PortalNotificationPreferences>.Ok(resolved.Value.Current)
            : Result<PortalNotificationPreferences>.Fail(resolved.Error!);
    }

    public async Task<Result<PortalNotificationPreferences>> UpdateAsync(
        MembershipContext ctx, PortalNotificationPreferenceInput input, CancellationToken ct = default)
    {
        var resolved = await ResolveAsync(ctx, write: true, ct);
        if (resolved.IsFailure) return Result<PortalNotificationPreferences>.Fail(resolved.Error!);
        var row = await preferences.GetAsync(ctx.MembershipId, ct);
        if (row is null)
        {
            row = new PortalNotificationPreference
            {
                MembershipId = ctx.MembershipId,
                OrgId = ctx.OrgId,
                CaseUpdates = input.CaseUpdates,
                Collaboration = input.Collaboration,
                Delivery = input.Delivery,
                Billing = input.Billing,
                UpdatedAtUtc = clock.UtcNow
            };
            await preferences.AddAsync(row, ct);
        }
        else
        {
            row.CaseUpdates = input.CaseUpdates;
            row.Collaboration = input.Collaboration;
            row.Delivery = input.Delivery;
            row.Billing = input.Billing;
            row.UpdatedAtUtc = clock.UtcNow;
            await preferences.UpdateAsync(row, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalNotificationPreferences>.Fail(Errors.Conflict("Preferences changed concurrently; refresh and retry."));
        }
        return Result<PortalNotificationPreferences>.Ok(new PortalNotificationPreferences(
            row.CaseUpdates, row.Collaboration, row.Delivery, row.Billing));
    }
}
