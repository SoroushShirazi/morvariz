// M03 foundation: single mapping from domain Errors to the RFC-9457 problem+json contract (A8).
// Every error response carries machine-readable `code` + `correlationId` + `locale`;
// `title` is localized per ApiLocales precedence (explicit locale > Accept-Language > en).
// `detail` keeps the authored safe diagnostic (never secrets/PII/stack traces); clients
// resolve user-facing text from the STABLE `code`, never by translating `detail`.

using DentalLab.Api.Localization;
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
        "authentication.failed" => StatusCodes.Status401Unauthorized,
        "forbidden" => StatusCodes.Status403Forbidden,
        "ai-consent-required" => StatusCodes.Status403Forbidden,
        "dependency-unavailable" => StatusCodes.Status503ServiceUnavailable,
        "rate-limited" => StatusCodes.Status429TooManyRequests,
        "ai-budget-exceeded" => StatusCodes.Status429TooManyRequests,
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
        var summary = string.Join("; ", fieldErrors
            .SelectMany(kv => kv.Value.Select(m => $"{kv.Key}: {m}")));
        return ToResult(Domain.Common.Errors.Validation(summary), correlationId, locale, fieldErrors);
    }

    public static async Task WriteResponseAsync(
        HttpContext context, Error error, Guid correlationId, CancellationToken cancellationToken = default)
    {
        var locale = ApiLocales.Resolve(context.Request);
        var (status, title) = Map(error, locale);
        // Never write onto a dead or already-committed response: doing so threw
        // OperationCanceledException inside the error handler (2026-10-20 incident).
        if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested) return;
        if (cancellationToken.IsCancellationRequested) return;

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        try
        {
            await context.Response.WriteAsJsonAsync(new
            {
                type = $"https://dentallab.local/problems/{error.Code}",
                title,
                status,
                code = error.Code,
                detail = error.Code == "unexpected" ? title : error.Message,
                locale,
                correlationId = correlationId.ToString("N")
            }, options: null, contentType: "application/problem+json", cancellationToken: CancellationToken.None);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // The transport is gone; there is nobody left to inform.
        }
    }
}
