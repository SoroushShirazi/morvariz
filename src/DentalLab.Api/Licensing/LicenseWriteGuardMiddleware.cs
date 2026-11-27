// Licensing enforcement (master brief): safe methods always pass; every other
// method is refused with the mapped code when the organization's effective mode is
// not Active. Two standing exceptions, both deliberate:
//   1. Export routes (/export, /csv) are ALWAYS allowed — losing customer data is
//      worse than piracy; a blocked license must never trap the lab's records.
//   2. Requests without a resolvable organization (anonymous, platform operator)
//      pass through untouched: the operator plane carries its own policy.
// Order in Program.cs: after authentication (and after authorization), so auth
// failures keep their own 401/403 contract.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;
using DentalLab.Domain.Licensing;

namespace DentalLab.Api.Licensing;

public sealed class LicenseWriteGuardMiddleware(
    RequestDelegate next,
    LicenseGuard guard,
    ILogger<LicenseWriteGuardMiddleware> logger)
{
    private static readonly HashSet<string> SafeMethods =
        new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS" };

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsSafeMethod(context.Request.Method) || IsAlwaysAllowed(context.Request.Path))
        {
            await next(context);
            return;
        }

        var orgId = MembershipAccess.GetContext(context)?.OrgId;
        if (orgId is null || orgId == Guid.Empty)
        {
            await next(context);
            return;
        }

        var status = await guard.ResolveAsync(orgId.Value, context.RequestAborted);
        if (status is null || string.Equals(status.Mode, LicenseMode.Active, StringComparison.Ordinal))
        {
            await next(context);
            return;
        }

        logger.LogWarning(
            "License {Mode} blocks {Method} {Path} for org {OrgId} ({Code}).",
            status.Mode, context.Request.Method, context.Request.Path, orgId.Value, status.Code);
        await ProblemFactory.WriteResponseAsync(
            context, new Error(status.Code, Message(status.Code)),
            CorrelationIdMiddleware.GetCorrelationId(context));
    }

    public static bool IsSafeMethod(string method) => SafeMethods.Contains(method);

    /// <summary>Export paths are reachable regardless of license mode. The operator
    /// plane is never gated here (it can only ever open access, not consume it).</summary>
    public static bool IsAlwaysAllowed(PathString path)
    {
        var value = path.Value ?? string.Empty;
        if (value.StartsWith("/api/v1/platform", StringComparison.OrdinalIgnoreCase)) return true;
        return value.Contains("/export", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/csv", StringComparison.OrdinalIgnoreCase);
    }

    private static string Message(string code) => code switch
    {
        LicenseCodes.ReadOnly => "The license has expired; the workspace is read-only. Export and reads stay available.",
        LicenseCodes.Revoked => "The license has been revoked; the workspace is read-only. Export and reads stay available.",
        LicenseCodes.DeviceMismatch => "This license is bound to a different installation; an operator must reissue it.",
        LicenseCodes.ClockTampered => "The system clock moved backwards; writes are blocked until the clock is correct.",
        _ => "The license does not allow this change. Export and reads stay available."
    };
}
