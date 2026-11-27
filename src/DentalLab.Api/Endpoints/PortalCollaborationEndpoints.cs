// Feature 39: portal collaboration endpoints. Every route resolves the clinic
// from the server-side portal scope; participation and asset visibility are
// enforced in the service; unknown/foreign/other-clinic ids are blind 404s.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Application.Portal;
using DentalLab.Application.Reviews;
using DentalLab.Domain.Reviews;
using DomainErrors = DentalLab.Domain.Common.Errors;
using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed record PortalCollabSessionRequest(
    Guid AssetId, string Title, string? Scope, List<Guid>? InvitedMembershipIds);

public sealed record PortalCollabItemRequest(
    string Category, string Title, string? Body, string? Tooth,
    ReviewAnchorInput? Anchor, Guid? MeasurementId, Guid? MeshAnalysisId,
    Guid? MeshFindingId, Guid? ComparisonId, Guid? AssigneeMembershipId);

public sealed record PortalCollabCommentRequest(string Body, Guid? ParentCommentId);

public sealed record PortalCollabStatusRequest(string Status, string? Note);

public sealed record PortalCollabAssignRequest(Guid? AssigneeMembershipId, string? Note);

public sealed record PortalCollabPresenceRequest(Guid ConnectionId);

public sealed class PortalCollabSessionValidator : AbstractValidator<PortalCollabSessionRequest>
{
    public PortalCollabSessionValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.Scope).MaximumLength(2000);
    }
}

public sealed class PortalCollabItemValidator : AbstractValidator<PortalCollabItemRequest>
{
    public PortalCollabItemValidator()
    {
        RuleFor(x => x.Category).NotEmpty().Must(c => ReviewItemCategories.All.Contains(c))
            .WithMessage("Unknown review item category.");
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(300);
        RuleFor(x => x.Body).MaximumLength(4000);
        RuleFor(x => x.Tooth).MaximumLength(10);
    }
}

public sealed class PortalCollabCommentValidator : AbstractValidator<PortalCollabCommentRequest>
{
    public PortalCollabCommentValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(4000);
    }
}

public sealed class PortalCollabStatusValidator : AbstractValidator<PortalCollabStatusRequest>
{
    public PortalCollabStatusValidator()
    {
        RuleFor(x => x.Status).NotEmpty().Must(s => ReviewItemStatuses.All.Contains(s))
            .WithMessage("Unknown review item status.");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed record PortalCollabTicketRequest(
    string Category, string Priority, string Title, string? Description,
    Guid? ShipmentId, DateOnly? DueDate);

public sealed record PortalCollabTicketRespondRequest(string Body);

public sealed class PortalCollabTicketValidator : AbstractValidator<PortalCollabTicketRequest>
{
    public PortalCollabTicketValidator()
    {
        RuleFor(x => x.Category).NotEmpty().Must(c =>
                c is "Request" or "Complaint" or "Correction" or "DeliveryFollowUp")
            .WithMessage("Unknown ticket category.");
        RuleFor(x => x.Priority).NotEmpty().Must(p => p is "Normal" or "Rush")
            .WithMessage("Priority must be Normal or Rush.");
        RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class PortalCollabTicketRespondValidator : AbstractValidator<PortalCollabTicketRespondRequest>
{
    public PortalCollabTicketRespondValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(2000);
    }
}

public sealed record PortalCollabApprovalRequest(Guid AssetId, string Decision, string Reason);

public sealed class PortalCollabApprovalValidator : AbstractValidator<PortalCollabApprovalRequest>
{
    public PortalCollabApprovalValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Decision).NotEmpty().Must(d => d is "Approved" or "Rejected")
            .WithMessage("Decision must be Approved or Rejected.");
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed record PortalCollabAnnotationRequest(Guid AssetId, double X, double Y, string Body);

public sealed class PortalCollabAnnotationValidator : AbstractValidator<PortalCollabAnnotationRequest>
{
    public PortalCollabAnnotationValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.X).InclusiveBetween(0, 1);
        RuleFor(x => x.Y).InclusiveBetween(0, 1);
        RuleFor(x => x.Body).NotEmpty().MinimumLength(1).MaximumLength(2000);
    }
}

public sealed record PortalCollabAnnotationResolveRequest(string? Note);

public sealed class PortalCollabAnnotationResolveValidator : AbstractValidator<PortalCollabAnnotationResolveRequest>
{
    public PortalCollabAnnotationResolveValidator()
    {
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public static class PortalCollaborationEndpoints
{
    public static IEndpointRouteBuilder MapPortalCollaboration(this IEndpointRouteBuilder app)
    {
        var portal = app.MapGroup("/api/v1/portal").WithTags("PortalCollaboration").RequireAuthorization();

        portal.MapGet("/cases/{caseId:guid}/collaboration/sessions", async (
                Guid caseId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMySessionsAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListCollabSessions").RequireAuthorization("perm:portal.read");

        portal.MapPost("/cases/{caseId:guid}/collaboration/sessions", async (
                Guid caseId, PortalCollabSessionRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateMySessionAsync(ctx, caseId,
                    new CreateReviewSessionInput(dto.AssetId, dto.Title, dto.Scope, null,
                        dto.InvitedMembershipIds), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/collaboration/sessions/{outcome.Value.SessionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalCreateCollabSession").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabSessionRequest>>();

        var sessions = app.MapGroup("/api/v1/portal/collaboration/sessions")
            .WithTags("PortalCollaboration").RequireAuthorization();

        sessions.MapGet("/{sessionId:guid}", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMySessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetCollabSession").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/join", async (
                Guid sessionId, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.JoinMySessionAsync(ctx, sessionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalJoinCollabSession").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/items", async (
                Guid sessionId, PortalCollabItemRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateMyItemAsync(ctx, sessionId,
                    new CreateReviewItemInput(dto.Category, dto.Title, dto.Body, dto.Tooth,
                        dto.Anchor, dto.MeasurementId, dto.MeshAnalysisId, dto.MeshFindingId,
                        dto.ComparisonId, dto.AssigneeMembershipId), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/collaboration/sessions/{sessionId}/items/{outcome.Value.Item.ItemId}",
                        outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalCreateCollabItem").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabItemRequest>>();

        sessions.MapGet("/{sessionId:guid}/items/{itemId:guid}", async (
                Guid sessionId, Guid itemId, ReviewService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyItemAsync(ctx, sessionId, itemId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetCollabItem").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/items/{itemId:guid}/comments", async (
                Guid sessionId, Guid itemId, PortalCollabCommentRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PostMyCommentAsync(ctx, sessionId, itemId,
                    new CreateReviewCommentInput(dto.Body, dto.ParentCommentId), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalPostCollabComment").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabCommentRequest>>();

        sessions.MapPost("/{sessionId:guid}/items/{itemId:guid}/status", async (
                Guid sessionId, Guid itemId, PortalCollabStatusRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ChangeMyItemStatusAsync(ctx, sessionId, itemId,
                    new ChangeReviewItemStatusInput(dto.Status, dto.Note), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalChangeCollabItemStatus").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabStatusRequest>>();

        sessions.MapPost("/{sessionId:guid}/items/{itemId:guid}/assign", async (
                Guid sessionId, Guid itemId, PortalCollabAssignRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignMyItemAsync(ctx, sessionId, itemId,
                    new AssignReviewItemInput(dto.AssigneeMembershipId, dto.Note), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalAssignCollabItem").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/presence/heartbeat", async (
                Guid sessionId, PortalCollabPresenceRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.HeartbeatMyPresenceAsync(ctx, sessionId, dto.ConnectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCollabPresenceHeartbeat").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/presence/leave", async (
                Guid sessionId, PortalCollabPresenceRequest dto, ReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.LeaveMyPresenceAsync(ctx, sessionId, dto.ConnectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCollabPresenceLeave").RequireAuthorization("perm:portal.read");

        // Revision requests (SupportTicket engine): clinic-visible subset of
        // the laboratory service desk. Responses never auto-resolve.
        portal.MapGet("/cases/{caseId:guid}/collaboration/tickets", async (
                Guid caseId, SupportDeskService service, HttpContext http, CancellationToken ct,
                string? status = null, int page = 1, int pageSize = 25) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyTicketsAsync(ctx, caseId, status, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListCollabTickets").RequireAuthorization("perm:portal.read");

        portal.MapPost("/cases/{caseId:guid}/collaboration/tickets", async (
                Guid caseId, PortalCollabTicketRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateMyTicketAsync(ctx, caseId,
                    new TicketInput(dto.Category, dto.Priority, dto.Title, dto.Description,
                        null, dto.ShipmentId, dto.DueDate), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/collaboration/tickets/{outcome.Value.TicketId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalCreateCollabTicket").RequireAuthorization("perm:portal.orders.create")
            .AddEndpointFilter<ValidationFilter<PortalCollabTicketRequest>>();

        var tickets = app.MapGroup("/api/v1/portal/collaboration/tickets")
            .WithTags("PortalCollaboration").RequireAuthorization();

        tickets.MapGet("/{ticketId:guid}", async (
                Guid ticketId, SupportDeskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyTicketAsync(ctx, ticketId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetCollabTicket").RequireAuthorization("perm:portal.read");

        tickets.MapPost("/{ticketId:guid}/respond", async (
                Guid ticketId, PortalCollabTicketRespondRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RespondMyTicketAsync(ctx, ticketId, dto.Body, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalRespondCollabTicket").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabTicketRespondRequest>>();

        sessions.MapGet("/{sessionId:guid}/annotations", async (
                Guid sessionId, CollaborationAnnotationService service, HttpContext http,
                CancellationToken ct, Guid? assetId = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, sessionId, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListCollabAnnotations").RequireAuthorization("perm:portal.read");

        sessions.MapPost("/{sessionId:guid}/annotations", async (
                Guid sessionId, PortalCollabAnnotationRequest dto, CollaborationAnnotationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, sessionId, dto.AssetId,
                    dto.X, dto.Y, dto.Body, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/collaboration/annotations/{outcome.Value.AnnotationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalCreateCollabAnnotation").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabAnnotationRequest>>();

        var annotations = app.MapGroup("/api/v1/portal/collaboration/annotations")
            .WithTags("PortalCollaboration").RequireAuthorization();

        annotations.MapPost("/{annotationId:guid}/resolve", async (
                Guid annotationId, PortalCollabAnnotationResolveRequest dto, CollaborationAnnotationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ResolveAsync(ctx, annotationId, dto.Note ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalResolveCollabAnnotation").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabAnnotationResolveValidator>>();

        annotations.MapPost("/{annotationId:guid}/reopen", async (
                Guid annotationId, PortalCollabAnnotationResolveRequest dto, CollaborationAnnotationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReopenAsync(ctx, annotationId, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalReopenCollabAnnotation").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalCollabAnnotationResolveValidator>>();

        // Design approvals (immutable, version-bound rows): clinic decisions on
        // shared assets; pin moves stay laboratory-only.
        portal.MapGet("/cases/{caseId:guid}/collaboration/approvals", async (
                Guid caseId, DesignApprovalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyApprovalsAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListCollabApprovals").RequireAuthorization("perm:portal.read");

        portal.MapPost("/cases/{caseId:guid}/collaboration/approvals", async (
                Guid caseId, PortalCollabApprovalRequest dto, DesignApprovalService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DecideMyApprovalAsync(ctx, caseId, dto.AssetId,
                    dto.Decision, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/cases/{caseId}/collaboration/approvals/{outcome.Value.ApprovalId}",
                        outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalDecideCollabApproval").RequireAuthorization("perm:portal.approve")
            .AddEndpointFilter<ValidationFilter<PortalCollabApprovalRequest>>();

        // Collaboration context, history and shared files (read-only projections
        // over the same authorized sources; no duplicated status or audit).
        portal.MapGet("/cases/{caseId:guid}/collaboration/participants", async (
                Guid caseId, PortalCollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyParticipantsAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCollabParticipants").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}/collaboration/history", async (
                Guid caseId, PortalCollaborationService service, HttpContext http, CancellationToken ct,
                int take = 25) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyHistoryAsync(ctx, caseId, take, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCollabHistory").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}/collaboration/files", async (
                Guid caseId, PortalCollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMySharedFilesAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalCollabFiles").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
