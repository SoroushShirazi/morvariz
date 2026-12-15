// B68: in-app notification inbox endpoints. The inbox is recipient-scoped by the
// server-side membership context — there is no org or user id in the path to tamper
// with, and foreign notification ids are blind 404s (ownership re-checked per row).

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotifications(this IEndpointRouteBuilder app)
    {
        var notifications = app.MapGroup("/api/v1/notifications").WithTags("Notifications").RequireAuthorization();

        notifications.MapGet("/", async (
                NotificationService service, HttpContext http,
                string? category = null, bool? unreadOnly = null,
                DateTimeOffset? from = null, DateTimeOffset? to = null,
                int page = 1, int pageSize = 50, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.ListAsync(ctx, category, unreadOnly, from, to,
                    page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new
                    {
                        items = outcome.Value.Items.Select(i => new
                        {
                            notificationId = i.NotificationId,
                            eventType = i.EventType,
                            category = i.Category,
                            resourceType = i.ResourceType,
                            resourceId = i.ResourceId,
                            caseId = i.CaseId,
                            actorMembershipId = i.ActorMembershipId,
                            createdAtUtc = i.CreatedAtUtc,
                            readAtUtc = i.ReadAtUtc,
                        }),
                        total = outcome.Value.Total,
                        page,
                        pageSize,
                        max = Paged.DefaultMax,
                    })
                    : Fail(outcome.Error, http);
            })
            .WithName("ListNotifications").RequireAuthorization("perm:notifications.read");

        notifications.MapGet("/unread-count", async (
                NotificationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CountUnreadAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(new { unread = outcome.Value }) : Fail(outcome.Error, http);
            })
            .WithName("CountUnreadNotifications").RequireAuthorization("perm:notifications.read");

        notifications.MapPatch("/{id:guid}/read", async (
                Guid id, SetReadRequest body, NotificationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetReadAsync(ctx, id, body.Read, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new
                    {
                        notificationId = outcome.Value.NotificationId,
                        readAtUtc = outcome.Value.ReadAtUtc,
                    })
                    : Fail(outcome.Error, http);
            })
            .WithName("SetNotificationRead").RequireAuthorization("perm:notifications.read");

        notifications.MapPost("/read-all", async (
                NotificationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.MarkAllReadAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(new { marked = outcome.Value }) : Fail(outcome.Error, http);
            })
            .WithName("MarkAllNotificationsRead").RequireAuthorization("perm:notifications.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record SetReadRequest(bool Read);
