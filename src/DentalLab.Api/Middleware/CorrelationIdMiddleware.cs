// M03 foundation: correlation propagation (logs + traces + error responses).
// Client-supplied X-Correlation-ID is accepted only if it parses as a Guid; otherwise generated.

using Serilog.Context;

namespace DentalLab.Api.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "DentalLab.CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = GetOrCreate(context);
        context.Items[ItemKey] = correlationId;
        var value = correlationId.ToString("N");
        context.Response.Headers[HeaderName] = value;
        // ExceptionHandlerMiddleware clears response headers before writing a problem
        // document; re-assert the header when the response actually starts so every
        // response (success or failure) carries the same id as the body/logs.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = value;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", value))
        {
            await next(context);
        }
    }

    public static Guid GetCorrelationId(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is Guid id ? id : Guid.Empty;

    private static Guid GetOrCreate(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var values)
            && Guid.TryParse(values.ToString(), out var parsed))
            return parsed;
        return Guid.NewGuid();
    }
}
