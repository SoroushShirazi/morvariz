// Feature 37: tracking API. Read endpoints project existing source domains;
// mutations are limited to comment/attachment owner workflows and the
// authorized asset-visibility decision. No endpoint writes Case/production/
// quality/shipment state.

using System.Text.Json;
using System.Threading.Channels;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Realtime;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Portal;
using Microsoft.AspNetCore.Http.Features;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record PortalAssetVisibilityRequest(bool Visible);

public static class PortalTrackingEndpoints
{
    public static IEndpointRouteBuilder MapPortalTracking(this IEndpointRouteBuilder app)
    {
        var portal = app.MapGroup("/api/v1/portal").WithTags("PortalTracking").RequireAuthorization();

        portal.MapGet("/cases/{caseId:guid}/tracking", async (
                Guid caseId, CaseTrackingService service, HttpContext http,
                CancellationToken ct, int pageSize = 25, string? cursor = null,
                string? category = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyAsync(ctx, caseId, pageSize, cursor, category, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCaseTracking").RequireAuthorization("perm:portal.read");

        portal.MapGet("/updates", async (
                CaseTrackingService service, HttpContext http, CancellationToken ct, int take = 20) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListUpdatesAsync(ctx, take, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCaseTrackingUpdates").RequireAuthorization("perm:portal.read");

        portal.MapPost("/updates/{notificationId:guid}/read", async (
                Guid notificationId, CaseTrackingService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.MarkUpdateReadAsync(ctx, notificationId, ct);
                return outcome.IsSuccess ? Results.Ok(new { notificationId }) : Fail(outcome.Error, http);
            })
            .WithName("PortalMarkTrackingUpdateRead").RequireAuthorization("perm:portal.read");

        // Verified real-time transport. SSE signals are hints only; the client
        // refetches the authorized projection on every message.
        portal.MapGet("/cases/{caseId:guid}/tracking/stream", async (
                Guid caseId, CaseTrackingService service, CaseTrackingBroker broker,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null)
                {
                    await ProblemFactory.WriteResponseAsync(http,
                        DomainErrors.AuthenticationFailed(), CorrelationIdMiddleware.GetCorrelationId(http), ct);
                    return;
                }
                var access = await service.CanAccessAsync(ctx, caseId, ct);
                if (access.IsFailure)
                {
                    await ProblemFactory.WriteResponseAsync(http, access.Error,
                        CorrelationIdMiddleware.GetCorrelationId(http), ct);
                    return;
                }

                http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
                http.Response.StatusCode = StatusCodes.Status200OK;
                http.Response.ContentType = "text/event-stream";
                http.Response.Headers["Cache-Control"] = "no-cache, no-transform";
                http.Response.Headers["X-Accel-Buffering"] = "no";
                http.Response.Headers["Connection"] = "keep-alive";
                await http.Response.WriteAsync("retry: 4000\n\n", ct);
                await http.Response.Body.FlushAsync(ct);

                using var subscription = broker.Subscribe(ctx.OrgId, caseId, ctx.MembershipId);
                using var heartbeat = new PeriodicTimer(TimeSpan.FromSeconds(15));
                try
                {
                    var signalTask = subscription.Reader.WaitToReadAsync(ct).AsTask();
                    var beatTask = heartbeat.WaitForNextTickAsync(ct).AsTask();
                    while (!ct.IsCancellationRequested)
                    {
                        var completed = await Task.WhenAny(signalTask, beatTask);
                        if (completed == beatTask)
                        {
                            var recheck = await service.CanAccessAsync(ctx, caseId, ct);
                            if (recheck.IsFailure)
                            {
                                await WriteSseAsync(http, null, "access-revoked",
                                    new { code = recheck.Error.Code }, ct);
                                break;
                            }
                            await http.Response.WriteAsync(": keep-alive\n\n", ct);
                            await http.Response.Body.FlushAsync(ct);
                            beatTask = heartbeat.WaitForNextTickAsync(ct).AsTask();
                            continue;
                        }

                        if (!await signalTask) break;
                        while (subscription.Reader.TryRead(out var signal))
                        {
                            var recheck = await service.CanAccessAsync(ctx, caseId, ct);
                            if (recheck.IsFailure)
                            {
                                await WriteSseAsync(http, signal.Sequence, "access-revoked",
                                    new { code = recheck.Error.Code }, ct);
                                return;
                            }
                            await WriteSseAsync(http, signal.Sequence, "tracking",
                                new { kind = signal.Kind, atUtc = signal.AtUtc, sequence = signal.Sequence }, ct);
                        }
                        signalTask = subscription.Reader.WaitToReadAsync(ct).AsTask();
                    }
                }
                catch (OperationCanceledException)
                {
                    // Client disconnected or the host is shutting down.
                }
            })
            .WithName("PortalCaseTrackingStream").RequireAuthorization("perm:portal.read");

        // Internal diagnostics and exact customer-visible preview.
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("CaseTracking").RequireAuthorization();
        orgs.MapGet("/{orgId:guid}/cases/{caseId:guid}/tracking", async (
                Guid orgId, Guid caseId, CaseTrackingService service, HttpContext http,
                CancellationToken ct, int pageSize = 25, string? cursor = null,
                string? category = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetInternalAsync(ctx, caseId, pageSize, cursor, category, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("InternalCaseTracking").RequireAuthorization("perm:cases.read");

        orgs.MapPut("/{orgId:guid}/cases/{caseId:guid}/assets/{assetId:guid}/portal-visibility", async (
                Guid orgId, Guid caseId, Guid assetId, PortalAssetVisibilityRequest dto,
                DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetPortalVisibilityAsync(
                    ctx, caseId, assetId, dto.Visible, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { assetId, portalVisible = dto.Visible })
                    : Fail(outcome.Error, http);
            })
            .WithName("SetCaseAssetPortalVisibility").RequireAuthorization("perm:assets.share");

        return app;
    }

    private static async Task WriteSseAsync(HttpContext http, long? id, string @event,
        object payload, CancellationToken ct)
    {
        if (id.HasValue) await http.Response.WriteAsync($"id: {id.Value}\n", ct);
        await http.Response.WriteAsync($"event: {@event}\n", ct);
        await http.Response.WriteAsync(
            $"data: {JsonSerializer.Serialize(payload)}\n\n", ct);
        await http.Response.Body.FlushAsync(ct);
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(DentalLab.Domain.Common.Error? error, HttpContext http) =>
        ProblemFactory.ToResult(error ?? DomainErrors.Unexpected("Unknown tracking error."),
            CorrelationIdMiddleware.GetCorrelationId(http), http);
}
