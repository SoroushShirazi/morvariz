// M03 foundation: last-resort exception mapping. Cancellations are NEVER outages: a browser
// navigation/reload aborts in-flight SQL, and reporting that as 503 `dependency-unavailable`
// (the 2026-10-20 incident) made a healthy system look dead. Rules:
//   * client abort / OperationCanceledException -> no response write, informational log;
//   * unique/FK/deadlock                      -> 409 conflict;
//   * genuine connectivity/timeout            -> 503 dependency-unavailable;
//   * everything else                         -> 500 unexpected (never hidden as 503).
// The exception itself (possibly host-identifying) goes to logs only — never to the client.

using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;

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
            await ProblemFactory.WriteResponseAsync(httpContext, validation, correlationId, cancellationToken);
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
}
