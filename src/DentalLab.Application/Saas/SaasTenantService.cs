// Batch96: tenant provisioning + lifecycle. The registry references OrgId;
// Organization stays the authoritative tenant boundary. Provisioning is
// idempotent: repeated calls converge without duplicating rows.
// Suspension/reactivation reuse OrgStatus (Active/Suspended/Archived) —
// suspended orgs keep scoped reads, block writes (existing EnsureWritable rule).

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record TenantRegistryDetails(
    Guid OrgId, string DisplayName, string ProvisioningState, string LifecycleState,
    int ConfigRevision, DateTimeOffset CreatedAtUtc, DateTimeOffset? ActivatedAtUtc,
    string ServiceStatus, string OffboardingState, string OrgStatus);

public sealed class SaasTenantService(
    ITenantRegistryStore registries,
    ISaasSubscriptionStore subscriptions,
    IOrganizationStore orgs,
    SaasPlatformAccess platform,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private async Task<Result> EnsureWritableAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("saas.manage")) return Result.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        return org.Status != OrgStatus.Active
            ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
            : Result.Ok();
    }

    public async Task<Result<TenantRegistryDetails>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<TenantRegistryDetails>.Fail(Errors.Forbidden());
        var reg = await registries.GetAsync(ctx.OrgId, ct);
        if (reg is null || reg.OrgId != ctx.OrgId)
            return Result<TenantRegistryDetails>.Fail(Errors.NotFound("tenant", ctx.OrgId.ToString()));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToDetails(reg, org?.Status.ToString() ?? "Unknown"));
    }

    /// <summary>Idempotent provisioning: creates the registry row and a Draft
    /// starter subscription when missing; otherwise returns the survivor.</summary>
    public async Task<Result<TenantRegistryDetails>> EnsureProvisionedAsync(
        MembershipContext ctx, string? displayName, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<TenantRegistryDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<TenantRegistryDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status == OrgStatus.Archived)
            return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Archived organizations cannot be re-provisioned."));

        var reg = await registries.GetAsync(ctx.OrgId, ct);
        if (reg is null)
        {
            reg = new TenantRegistry
            {
                OrgId = ctx.OrgId,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? org.LegalName : displayName.Trim(),
                ProvisioningState = TenantLifecycle.Provisioned,
                LifecycleState = TenantLifecycle.Active,
                ConfigRevision = 1,
                CreatedAtUtc = clock.UtcNow,
                ActivatedAtUtc = clock.UtcNow,
                ServiceStatus = "Active",
                OffboardingState = "None"
            };
            await registries.AddAsync(reg, ct);
        }
        else if (!string.IsNullOrWhiteSpace(displayName) && reg.DisplayName != displayName.Trim())
        {
            reg.DisplayName = displayName.Trim();
            reg.ConfigRevision++;
            await registries.UpdateAsync(reg, ct);
        }

        var existing = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        if (existing.Count == 0)
        {
            await subscriptions.AddAsync(new SaasSubscription
            {
                OrgId = ctx.OrgId,
                Revision = 1,
                PlanCode = "starter",
                Status = SaasSubscriptionStatus.Draft,
                StartedAtUtc = clock.UtcNow,
                CreatedAtUtc = clock.UtcNow,
                CreatedByMembershipId = ctx.MembershipId,
                Reason = "initial-provisioning"
            }, ct);
        }

        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "tenant.provisioned",
            "tenant", ctx.OrgId.ToString(), "success", detail: reg.DisplayName, ct: ct);
        var fresh = await registries.GetAsync(ctx.OrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToDetails(fresh!, org.Status.ToString()));
    }

    public async Task<Result<TenantRegistryDetails>> SuspendAsync(
        MembershipContext ctx, string? reason, CancellationToken ct = default)
    {
        var writable = await EnsureWritableAsync(ctx, ct);
        if (writable.IsFailure) return Result<TenantRegistryDetails>.Fail(writable.Error!);
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin)
            return Result<TenantRegistryDetails>.Fail(Errors.Forbidden(
                "Tenant suspension requires a configured platform operator."));
        if (string.IsNullOrWhiteSpace(reason))
            return Result<TenantRegistryDetails>.Fail(Errors.Validation("A suspension reason is required (never invented; record the actual decision)."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<TenantRegistryDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        org.Status = OrgStatus.Suspended;
        await orgs.UpdateAsync(org, ct);
        var reg = await registries.GetAsync(ctx.OrgId, ct);
        if (reg is not null)
        {
            reg.LifecycleState = TenantLifecycle.Suspended;
            reg.ServiceStatus = "Suspended";
            reg.ConfigRevision++;
            await registries.UpdateAsync(reg, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "tenant.suspended",
            "tenant", ctx.OrgId.ToString(), "success", detail: reason.Trim(), ct: ct);
        var fresh = await registries.GetAsync(ctx.OrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToDetails(fresh!, OrgStatus.Suspended.ToString()));
    }

    public async Task<Result<TenantRegistryDetails>> ReactivateAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<TenantRegistryDetails>.Fail(Errors.Forbidden());
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin)
            return Result<TenantRegistryDetails>.Fail(Errors.Forbidden(
                "Tenant reactivation requires a configured platform operator."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<TenantRegistryDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status == OrgStatus.Archived)
            return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Archived organizations cannot be reactivated."));
        if (org.Status == OrgStatus.Active)
            return Result<TenantRegistryDetails>.Fail(Errors.Conflict("The tenant is already active."));
        org.Status = OrgStatus.Active;
        await orgs.UpdateAsync(org, ct);
        var reg = await registries.GetAsync(ctx.OrgId, ct);
        if (reg is not null)
        {
            reg.LifecycleState = TenantLifecycle.Active;
            reg.ServiceStatus = "Active";
            reg.ConfigRevision++;
            await registries.UpdateAsync(reg, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "tenant.reactivated",
            "tenant", ctx.OrgId.ToString(), "success", ct: ct);
        var fresh = await registries.GetAsync(ctx.OrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToDetails(fresh!, OrgStatus.Active.ToString()));
    }

    private static TenantRegistryDetails ToDetails(TenantRegistry r, string orgStatus) => new(
        r.OrgId, r.DisplayName, r.ProvisioningState, r.LifecycleState, r.ConfigRevision,
        r.CreatedAtUtc, r.ActivatedAtUtc, r.ServiceStatus, r.OffboardingState, orgStatus);
}
