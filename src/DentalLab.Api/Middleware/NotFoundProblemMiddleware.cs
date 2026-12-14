// M03 foundation: unmatched routes return the SAME problem+json contract (A8),
// tenant-blind 404 with no existence signal beyond the path itself.

using DentalLab.Api.Errors;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Middleware;

public sealed class NotFoundProblemMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        if (context.Response.StatusCode == StatusCodes.Status404NotFound
            && !context.Response.HasStarted)
        {
            var correlationId = CorrelationIdMiddleware.GetCorrelationId(context);
            await ProblemFactory.WriteResponseAsync(
                context,
                DomainErrors.NotFound("endpoint", context.Request.Path.Value ?? "/"),
                correlationId);
        }
    }
}
