// MP17: collaborative review routes. Case/asset authorization is enforced by the
// application service; these endpoints only translate HTTP to use cases.
// Route gates mirror the service: reads need cases.read, writes need design.review
// (the service re-checks both — defence in depth, not the only gate).

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Reviews;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviews(this IEndpointRouteBuilder app)
    {
        var caseScoped = app.MapGroup("/api/v1/cases/{caseId:guid}/review-sessions")
            .WithTags("Collaborative Review").RequireAuthorization();
        var sessions = app.MapGroup("/api/v1/review-sessions/{sessionId:guid}")
            .WithTags("Collaborative Review").RequireAuthorization();

        caseScoped.MapGet("", async (
                Guid caseId, Guid? assetId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListSessionsAsync(ctx, caseId, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListReviewSessions").RequireAuthorization("perm:cases.read");

        caseScoped.MapPost("", async (
                Guid caseId, CreateReviewSessionRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateSessionAsync(ctx, caseId,
                    new CreateReviewSessionInput(dto.AssetId, dto.Title, dto.Scope,
                        dto.DesignRevisionId, dto.InvitedMembershipIds), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/review-sessions/{outcome.Value.SessionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateReviewSession").RequireAuthorization("perm:cases.read");

        sessions.MapGet("", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetSessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetReviewSession").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/join", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.JoinSessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("JoinReviewSession").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/participants", async (
                Guid sessionId, InviteReviewParticipantRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.InviteParticipantAsync(ctx, sessionId, dto.MembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("InviteReviewParticipant").RequireAuthorization("perm:cases.read");

        sessions.MapDelete("/participants/{membershipId:guid}", async (
                Guid sessionId, Guid membershipId, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveParticipantAsync(ctx, sessionId, membershipId, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("RemoveReviewParticipant").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/items", async (
                Guid sessionId, CreateReviewItemRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateItemAsync(ctx, sessionId,
                    new CreateReviewItemInput(dto.Category, dto.Title, dto.Body, dto.Tooth,
                        dto.Anchor, dto.MeasurementId, dto.MeshAnalysisId, dto.MeshFindingId,
                        dto.ComparisonId, dto.AssigneeMembershipId), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/review-sessions/{sessionId}/items/{outcome.Value.Item.ItemId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateReviewItem").RequireAuthorization("perm:design.review");

        sessions.MapGet("/items/{itemId:guid}", async (
                Guid sessionId, Guid itemId, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetItemAsync(ctx, sessionId, itemId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetReviewItem").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/items/{itemId:guid}/comments", async (
                Guid sessionId, Guid itemId, CreateReviewCommentRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddCommentAsync(ctx, sessionId, itemId,
                    new CreateReviewCommentInput(dto.Body, dto.ParentCommentId), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/review-sessions/{sessionId}/items/{itemId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddReviewComment").RequireAuthorization("perm:design.review");

        sessions.MapPost("/items/{itemId:guid}/assign", async (
                Guid sessionId, Guid itemId, AssignReviewItemRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignAsync(ctx, sessionId, itemId,
                    new AssignReviewItemInput(dto.AssigneeMembershipId, dto.Note), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AssignReviewItem").RequireAuthorization("perm:design.review");

        sessions.MapPost("/items/{itemId:guid}/status", async (
                Guid sessionId, Guid itemId, ChangeReviewItemStatusRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ChangeStatusAsync(ctx, sessionId, itemId,
                    new ChangeReviewItemStatusInput(dto.Status, dto.Note), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ChangeReviewItemStatus").RequireAuthorization("perm:design.review");

        sessions.MapPost("/close", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CloseSessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CloseReviewSession").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/reopen", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReopenSessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReopenReviewSession").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/presence/heartbeat", async (
                Guid sessionId, ReviewPresenceRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.HeartbeatAsync(ctx, sessionId, dto.ConnectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewPresenceHeartbeat").RequireAuthorization("perm:cases.read");

        sessions.MapPost("/presence/leave", async (
                Guid sessionId, ReviewPresenceRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.LeavePresenceAsync(ctx, sessionId, dto.ConnectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewPresenceLeave").RequireAuthorization("perm:cases.read");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record CreateReviewSessionRequest(
    Guid AssetId, string Title, string? Scope, Guid? DesignRevisionId,
    IReadOnlyList<Guid>? InvitedMembershipIds);
public sealed record InviteReviewParticipantRequest(Guid MembershipId);
public sealed record CreateReviewItemRequest(
    string Category, string Title, string? Body, string? Tooth,
    ReviewAnchorInput? Anchor, Guid? MeasurementId, Guid? MeshAnalysisId,
    Guid? MeshFindingId, Guid? ComparisonId, Guid? AssigneeMembershipId);
public sealed record CreateReviewCommentRequest(string Body, Guid? ParentCommentId);
public sealed record AssignReviewItemRequest(Guid? AssigneeMembershipId, string? Note);
public sealed record ChangeReviewItemStatusRequest(string Status, string? Note);
public sealed record ReviewPresenceRequest(Guid ConnectionId);
