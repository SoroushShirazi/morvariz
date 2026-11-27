// M04: permission-based authorization (ADR-0017). Policies are `perm:{catalog-string}`;
// the handler checks the request's MembershipContext (built from validated claims + fresh DB state).
// Owner bypass lives in MembershipContext.Has (explicit + audited at the service layer).

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace DentalLab.Api.Authorization;

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        // NOTE: platform.admin is intentionally owner-bypassable at this layer
        // so configured operators (who are usually org owners) can reach the
        // service. The real platform gate is SaasPlatformAccess/RequireOperator
        // in the service (DeliveryAdminService/SaasPlatformService), which
        // never consults IsOwner. Do not "harden" this handler to require an
        // explicit grant without also granting operators a permission path.
        if (context.Resource is HttpContext http
            && MembershipAccess.GetContext(http) is { } membership
            && membership.Has(requirement.Permission))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> fallback) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback = new(fallback);

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith("perm:", StringComparison.Ordinal))
        {
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName["perm:".Length..]))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }
        return _fallback.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();
}

/// <summary>Writes problem+json for 401/403 instead of empty results (A8 contract uniformity).</summary>
public sealed class ProblemAuthResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _inner = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded)
        {
            var correlationId = CorrelationIdMiddleware.GetCorrelationId(context);
            var error = authorizeResult.Challenged
                ? Domain.Common.Errors.AuthenticationFailed()
                : Domain.Common.Errors.Forbidden();
            await ProblemFactory.WriteResponseAsync(context, error, correlationId);
            return;
        }
        await _inner.HandleAsync(next, context, policy, authorizeResult);
    }
}
