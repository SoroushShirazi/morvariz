// M03 foundation: last-resort exception mapping. Cancellations are NEVER outages: a browser
// navigation/reload aborts in-flight SQL, and reporting that as 503 `dependency-unavailable`
// (the 2026-10-20 incident) made a healthy system look dead.
// Transient SQL failures are mapped at this boundary because the global EF retry
// strategy is off (a225ee7): deadlock 1205 / lock timeout 1222 -> 409 conflict, and
// connectivity/resource faults -> 503 dependency-unavailable, each with an actionable
// correlation id. Rules:
//   * client abort / OperationCanceledException -> no response write, informational log;
//   * unique/FK/deadlock/lock-timeout         -> 409 conflict (retry-safe for 1205/1222);
//   * genuine connectivity/timeout            -> 503 dependency-unavailable;
//   * everything else                         -> 500 unexpected (never hidden as 503).
// The exception itself (possibly host-identifying) goes to logs only — never to the client.

using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.AI;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using System.Text.RegularExpressions;

namespace DentalLab.Api.Errors;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var correlationId = CorrelationIdMiddleware.GetCorrelationId(httpContext);
        var aborted = httpContext.RequestAborted.IsCancellationRequested;
        var kind = DatabaseFailureClassifier.Classify(exception, aborted);

        if (kind == DatabaseFailureKind.ClientCancelled)
        {
            // Expected churn, not a fault: log without a stack trace and never try to respond.
            logger.LogInformation(
                "Request canceled by the client. CorrelationId={CorrelationId} Path={Path}.",
                correlationId, httpContext.Request.Path.Value);
            return true;
        }

        if (exception is AiProviderException provider)
        {
            // Do NOT log the exception: its message/inner exception is outside
            // the API trust boundary and could contain request material. Only
            // an allowlisted machine code is safe for logs and problem+json.
            var code = SafeProviderCode(provider.Code);
            logger.LogWarning(
                "AI provider failure Code={Code}. CorrelationId={CorrelationId} Path={Path}.",
                code, correlationId, httpContext.Request.Path.Value);
            var providerError = new Error(code,
                "The language model request failed. Retry later or contact an operator if the problem persists.");
            await ProblemFactory.WriteResponseAsync(httpContext, providerError, correlationId, cancellationToken);
            return true;
        }

        // Transient SQL failures get their own mapping: a deadlock victim (1205) or
        // lock timeout (1222) is a retry-safe conflict, and connectivity/resource
        // faults are a temporary outage. Only the SQL Server number is logged and
        // mapped; message text (possible SQL/table/server names) never leaves the server.
        if (SqlFailureDetector.TryDetect(exception, out var sqlFailure))
        {
            var sqlError = sqlFailure.Category switch
            {
                SqlFailureCategory.RetryableConflict => new Error("conflict",
                    "Another operation collided with this change and nothing was saved. " +
                    "The action can be retried safely."),
                SqlFailureCategory.DataConflict => Domain.Common.Errors
                    .Conflict("The request conflicts with existing data."),
                _ => new Error("dependency-unavailable",
                    "The database is temporarily unavailable. Retry the action shortly.")
            };
            logger.LogWarning(
                "Transient database failure SqlNumber={SqlNumber} Category={Category}. " +
                "CorrelationId={CorrelationId} Path={Path}.",
                sqlFailure.Number, sqlFailure.Category, correlationId, httpContext.Request.Path.Value);
            await ProblemFactory.WriteResponseAsync(httpContext, sqlError, correlationId, cancellationToken);
            return true;
        }

        logger.LogError(exception, "Unhandled exception ({Kind}). CorrelationId={CorrelationId} Path={Path}.",
            kind, correlationId, httpContext.Request.Path.Value);
        // Malformed scalar input (bad bool/int/Guid/date query text, malformed JSON
        // body) surfaces as BadHttpRequestException from framework binding. That is
        // a client-shape error, never a server fault: answer 422 validation in the
        // single problem shape instead of 500 `unexpected`.
        if (exception is BadHttpRequestException badRequest)
        {
            var validation = Domain.Common.Errors.Validation(
                string.IsNullOrWhiteSpace(badRequest.Message) || badRequest.Message.Length > 200
                    ? "The request could not be parsed."
                    : badRequest.Message);
            await ProblemFactory.WriteResponseAsync(
                httpContext, validation, correlationId, cancellationToken, BindingFieldErrors(badRequest));
            return true;
        }

        var error = kind switch
        {
            DatabaseFailureKind.Conflict => exception is Domain.Common.ConcurrencyConflictException
                ? Domain.Common.Errors.Conflict("The record changed concurrently; refresh and retry.")
                : Domain.Common.Errors.Conflict("The request conflicts with existing data."),
            DatabaseFailureKind.DependencyUnavailable => Domain.Common.Errors.DependencyUnavailable("database"),
            _ => exception is Domain.Common.ConcurrencyConflictException
                ? Domain.Common.Errors.Conflict("The record changed concurrently; refresh and retry.")
                : Domain.Common.Errors.Unexpected()
        };

        await ProblemFactory.WriteResponseAsync(httpContext, error, correlationId, cancellationToken);
        return true;
    }

    private static string SafeProviderCode(string? code) => code switch
    {
        AiProviderErrorCodes.Timeout => AiProviderErrorCodes.Timeout,
        AiProviderErrorCodes.MalformedResponse => AiProviderErrorCodes.MalformedResponse,
        AiProviderErrorCodes.EmptyResponse => AiProviderErrorCodes.EmptyResponse,
        AiProviderErrorCodes.RateLimited => AiProviderErrorCodes.RateLimited,
        AiProviderErrorCodes.Unauthorized => AiProviderErrorCodes.Unauthorized,
        _ => AiProviderErrorCodes.Unavailable,
    };

    private static readonly Regex MissingParameter =
        new("Required parameter \"([^\"]+)\"", RegexOptions.CultureInvariant);
    private static readonly Regex UnbindableParameter =
        new("Failed to (?:bind|read) parameter \"([^\"]+)\"", RegexOptions.CultureInvariant);

    /// <summary>Best-effort field map from the framework's binding message. The
    /// message names the parameter as "&lt;type&gt; &lt;name&gt;"; only the name is
    /// exposed (never the type or raw value).</summary>
    private static IReadOnlyDictionary<string, string[]>? BindingFieldErrors(BadHttpRequestException exception)
    {
        var message = exception.Message ?? string.Empty;
        var missing = MissingParameter.Match(message);
        var unbindable = UnbindableParameter.Match(message);
        var match = missing.Success ? missing : unbindable;
        if (!match.Success) return null;

        var token = match.Groups[1].Value.Trim();
        var space = token.LastIndexOf(' ');
        var name = space >= 0 ? token[(space + 1)..] : token;
        if (name.Length == 0) return null;
        return new Dictionary<string, string[]>
        {
            [name] = [missing.Success ? "This parameter is required." : "The value could not be parsed."]
        };
    }
}
