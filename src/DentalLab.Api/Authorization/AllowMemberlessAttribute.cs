// Marks an endpoint callable with a memberless token (authenticated user, no membership yet).
// Only for first-organization creation. The middleware skips membership resolution here;
// no tenant scope opens and no MembershipContext exists. Everything else still 401s.

namespace DentalLab.Api.Authorization;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class AllowMemberlessAttribute : Attribute;

public static class AllowMemberlessExtensions
{
    public static RouteHandlerBuilder AllowMemberless(this RouteHandlerBuilder builder)
    {
        builder.WithMetadata(new AllowMemberlessAttribute());
        return builder;
    }
}
