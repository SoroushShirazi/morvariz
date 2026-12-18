// M03 foundation: single mapping from domain Errors to the RFC-9457 problem+json contract (A8).
// Every error response carries machine-readable `code` + `correlationId` + `locale`;
// `title` is localized per ApiLocales precedence (explicit locale > Accept-Language > en).
// `detail` keeps the authored safe diagnostic (never secrets/PII/stack traces); clients
// resolve user-facing text from the STABLE `code`, never by translating `detail`.

using DentalLab.Api.Localization;
using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Errors;

public static class ProblemFactory
{
    public static (int Status, string Title) Map(Error error, string locale = ApiLocales.Fallback) =>
        (StatusOf(error.Code), ErrorTitles.For(error.Code, locale));

    public static int StatusOf(string code) => code switch
    {
        "validation" => StatusCodes.Status422UnprocessableEntity,
        "not-found" => StatusCodes.Status404NotFound,
        "conflict" => StatusCodes.Status409Conflict,
        "proposal.stale" => StatusCodes.Status409Conflict,
        "proposal.invalid" => StatusCodes.Status409Conflict,
        "proposal.manual-conflict" => StatusCodes.Status409Conflict,
        "production.publish-conflict" => StatusCodes.Status409Conflict,
        "routing.confirm-required" => StatusCodes.Status409Conflict,
        "invoice.exists" => StatusCodes.Status409Conflict,
        "authentication.failed" => StatusCodes.Status401Unauthorized,
        "authentication.locked" => StatusCodes.Status423Locked,
        "auth.reset-token-invalid" => StatusCodes.Status422UnprocessableEntity,
        "auth.confirm-token-invalid" => StatusCodes.Status422UnprocessableEntity,
        "email-not-confirmed" => StatusCodes.Status403Forbidden,
        "forbidden" => StatusCodes.Status403Forbidden,
        // Licensing: expired/revoked/device-mismatched/tampered modes refuse writes
        // with 403 and their own stable code (reads and export are never blocked).
        "license-read-only" => StatusCodes.Status403Forbidden,
        "license-revoked" => StatusCodes.Status403Forbidden,
        "license-device-mismatch" => StatusCodes.Status403Forbidden,
        "license-clock-tampered" => StatusCodes.Status403Forbidden,
        "ai-consent-required" => StatusCodes.Status403Forbidden,
        "dependency-unavailable" => StatusCodes.Status503ServiceUnavailable,
        // Typed AI provider failures (AiProviderException codes): the copilot
        // ask path normally falls back to the template, but direct provider
        // callers surface these with correct retry semantics.
        "provider-unavailable" => StatusCodes.Status503ServiceUnavailable,
        "provider-timeout" => StatusCodes.Status504GatewayTimeout,
        "provider-malformed-response" => StatusCodes.Status502BadGateway,
        "provider-empty-response" => StatusCodes.Status502BadGateway,
        "provider-rate-limited" => StatusCodes.Status429TooManyRequests,
        "provider-unauthorized" => StatusCodes.Status502BadGateway,
        "rate-limited" => StatusCodes.Status429TooManyRequests,
        "ai-budget-exceeded" => StatusCodes.Status429TooManyRequests,
        "ai-provider-unavailable" => StatusCodes.Status503ServiceUnavailable,
        "ai-provider-timeout" => StatusCodes.Status504GatewayTimeout,
        "ai-knowledge-empty" => StatusCodes.Status404NotFound,
        "ai-ungrounded-answer" => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError
    };

    public static IResult ToResult(
        Error error, Guid correlationId, string locale = ApiLocales.Fallback,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
    {
        var (status, title) = Map(error, locale);
        var extensions = new Dictionary<string, object?>
        {
            ["code"] = error.Code,
            ["correlationId"] = correlationId.ToString("N"),
            ["locale"] = locale,
        };
        if (fieldErrors is { Count: > 0 })
            extensions["errors"] = fieldErrors;
        return Results.Problem(
            title: title,
            statusCode: status,
            detail: error.Code == "unexpected" ? title : error.Message,
            extensions: extensions);
    }

    public static IResult ToResult(Error error, Guid correlationId, HttpContext http) =>
        ToResult(error, correlationId, ApiLocales.Resolve(http.Request));

    public static IResult ValidationResult(
        IReadOnlyDictionary<string, string[]> fieldErrors, Guid correlationId, HttpContext http)
    {
        var locale = ApiLocales.Resolve(http.Request);
        // Messages are localized and already carry the field label, so the technical
        // property name is not repeated in the human-readable summary.
        var summary = string.Join(" ", fieldErrors
            .SelectMany(kv => kv.Value)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct());
        return ToResult(Domain.Common.Errors.Validation(summary), correlationId, locale, fieldErrors);
    }

    public static async Task WriteResponseAsync(
        HttpContext context, Error error, Guid correlationId,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
    {
        var locale = ApiLocales.Resolve(context.Request);
        var (status, title) = Map(error, locale);
        // Never write onto a dead or already-committed response: doing so threw
        // OperationCanceledException inside the error handler (2026-10-20 incident).
        if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested) return;
        if (cancellationToken.IsCancellationRequested) return;

        // ExceptionHandlerMiddleware clears headers before invoking this handler, so
        // the header set by CorrelationIdMiddleware must be re-applied here.
        context.Response.Headers[CorrelationIdMiddleware.HeaderName] = correlationId.ToString("N");
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        try
        {
            var payload = new Dictionary<string, object?>
            {
                ["type"] = $"https://dentallab.local/problems/{error.Code}",
                ["title"] = title,
                ["status"] = status,
                ["code"] = error.Code,
                ["detail"] = error.Code == "unexpected" ? title : error.Message,
                ["locale"] = locale,
                ["correlationId"] = correlationId.ToString("N")
            };
            if (fieldErrors is { Count: > 0 }) payload["errors"] = fieldErrors;
            await context.Response.WriteAsJsonAsync(payload,
                options: null, contentType: "application/problem+json", cancellationToken: CancellationToken.None);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // The transport is gone; there is nobody left to inform.
        }
    }
}
