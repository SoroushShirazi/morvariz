// M04: per-request membership resolution. Runs AFTER authentication, BEFORE authorization:
// claims → fresh membership row (+org status, permissions, token version). Anything stale, suspended,
// removed, or version-mismatched ends in generic 401 (no reason oracle). On success the ambient
// tenant scope opens for exactly this request (INV-001) and MembershipContext is stashed for handlers.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Api.Middleware;

public static class MembershipAccess
{
    public const string ItemKey = "DentalLab.Membership";

    public static MembershipContext? GetContext(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) ? value as MembershipContext : null;
}

public sealed class MembershipScopeMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        // Anonymous endpoints (login/register/health/info) pass through untouched.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var correlationId = CorrelationIdMiddleware.GetCorrelationId(context);
        var membershipId = context.User.FindFirst("membership_id")?.Value;
        var versionClaim = context.User.FindFirst("mv")?.Value;
        if (!Guid.TryParse(membershipId, out var membershipGuid) || !int.TryParse(versionClaim, out var version))
        {
            // Memberless tokens (fresh signups, no membership yet) pass ONLY on explicitly
            // marked endpoints (first-organization creation). Everywhere else: generic 401.
            var memberless = context.User.FindFirst("memberless")?.Value == "true"
                && context.GetEndpoint()?.Metadata.GetMetadata<AllowMemberlessAttribute>() is not null;
            if (!memberless)
            {
                await ProblemFactory.WriteResponseAsync(context, DomainErrors.AuthenticationFailed(), correlationId);
                return;
            }
            await next(context);
            return;
        }

        var memberships = context.RequestServices.GetRequiredService<IMembershipStore>();
        var orgs = context.RequestServices.GetRequiredService<IOrganizationStore>();
        var scope = context.RequestServices.GetRequiredService<ITenantScope>();

        var membership = await memberships.GetAsync(membershipGuid);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.TokenVersion != version)
        {
            await ProblemFactory.WriteResponseAsync(context, DomainErrors.AuthenticationFailed(), correlationId);
            return;
        }

        var org = await orgs.GetAsync(membership.OrgId);
        if (org is null || org.Status == Domain.Organization.OrgStatus.Archived)
        {
            await ProblemFactory.WriteResponseAsync(context, DomainErrors.AuthenticationFailed(), correlationId);
            return;
        }

        var permissions = await memberships.GetPermissionsAsync(membership.MembershipId);
        var isOwner = await memberships.IsOwnerAsync(membership.MembershipId);
        // G06-S1: portal scope is re-checked per request from the store —
        // never trusted from the token alone.
        var portalScope = await context.RequestServices
            .GetRequiredService<DentalLab.Application.Identity.Ports.IDentistPortalScopeStore>()
            .GetByMembershipAsync(membership.MembershipId);
        context.Items[MembershipAccess.ItemKey] = new MembershipContext(
            membership.UserId, membership.MembershipId, membership.OrgId,
            membership.BranchId, isOwner, permissions, membership.TokenVersion,
            portalScope?.ClinicId);

        using (scope.BeginScope(membership.OrgId))
        {
            await next(context);
        }
    }
}
