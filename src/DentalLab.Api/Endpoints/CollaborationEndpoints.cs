// Module 02: Case Collaboration Center HTTP endpoints.
// The same application service backs the staff (org-scoped) and clinic-portal
// route surfaces; every route is authenticated, policy-gated and additionally
// enforced inside CollaborationService (case/clinic/tenant/participant gates).

using System.Text.Json;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Realtime;
using DentalLab.Application.Collaboration;
using DentalLab.Application.Identity;
using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Http.Features;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record CollabConversationRequest(
    string? Title, string? Category, string? Visibility, List<Guid>? ParticipantMembershipIds);

public sealed record CollabMessageRequest(
    string? Body, Guid? ParentMessageId, string? ClientMessageId,
    List<Guid>? AttachmentAssetIds, List<Guid>? MentionMembershipIds);

public sealed record CollabEditMessageRequest(string? Body);
public sealed record CollabParticipantRequest(Guid MembershipId);
public sealed record CollabReadRequest(long LastReadSequence);
public sealed record CollabMuteRequest(bool Muted);

public sealed class CollabConversationValidator : AbstractValidator<CollabConversationRequest>
{
    public CollabConversationValidator()
    {
        RuleFor(x => x.Title).NotEmpty().Length(CollaborationLimits.MinTitleLength, CollaborationLimits.MaxTitleLength);
        RuleFor(x => x.Category).NotEmpty().Must(ConversationCategories.IsKnown)
            .WithMessage("Unknown conversation category.");
        RuleFor(x => x.Visibility).NotEmpty().Must(ConversationVisibilities.IsKnown)
            .WithMessage("Unknown conversation visibility.");
        RuleFor(x => x.ParticipantMembershipIds)
            .Must(ids => ids is null || ids.Count <= CollaborationLimits.MaxParticipantsPerConversation)
            .WithMessage("Too many participants were requested.");
    }
}

public sealed class CollabMessageValidator : AbstractValidator<CollabMessageRequest>
{
    public CollabMessageValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(CollaborationLimits.MaxMessageLength);
        RuleFor(x => x.ClientMessageId).MaximumLength(CollaborationLimits.MaxClientMessageIdLength);
        RuleFor(x => x.AttachmentAssetIds)
            .Must(ids => ids is null || ids.Count <= CollaborationLimits.MaxAttachmentsPerMessage)
            .WithMessage("A message may include at most 5 attachments.");
        RuleFor(x => x.MentionMembershipIds)
            .Must(ids => ids is null || ids.Count <= CollaborationLimits.MaxMentionsPerMessage)
            .WithMessage("A message may mention at most 10 users.");
    }
}

public sealed class CollabEditMessageValidator : AbstractValidator<CollabEditMessageRequest>
{
    public CollabEditMessageValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(CollaborationLimits.MaxMessageLength);
    }
}

public static class CollaborationEndpoints
{
    public static IEndpointRouteBuilder MapCollaboration(this IEndpointRouteBuilder app)
    {
        MapSurface(app, portal: false);
        MapSurface(app, portal: true);
        return app;
    }

    private static void MapSurface(IEndpointRouteBuilder app, bool portal)
    {
        var prefix = portal
            ? "/api/v1/portal/cases/{caseId:guid}/collaboration"
            : "/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/collaboration";
        var group = app.MapGroup(prefix)
            .WithTags(portal ? "PortalCaseCollaboration" : "CaseCollaboration")
            .RequireAuthorization();
        var policy = portal ? "perm:portal.read" : "perm:cases.read";
        var suffix = portal ? "Portal" : "Lab";

        group.MapGet("/conversations", async (
                Guid caseId, CollaborationService service, HttpContext http, CancellationToken ct,
                string? search = null, string? category = null, string? visibility = null,
                bool includeArchived = false, bool onlyArchived = false,
                int page = 1, int pageSize = 25) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListConversationsAsync(ctx, caseId,
                    new CollabConversationFilter(search, category, visibility, includeArchived, onlyArchived, page, pageSize), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabListConversations{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations", async (
                Guid caseId, CollabConversationRequest dto, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.CreateConversationAsync(ctx, caseId,
                    new CollabCreateConversationInput(
                        dto.Title ?? string.Empty, dto.Category ?? string.Empty, dto.Visibility ?? string.Empty,
                        dto.ParticipantMembershipIds), ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created(BasePath(http, portal, caseId)
                    + $"/collaboration/conversations/{outcome.Value.ConversationId}", outcome.Value);
            })
            .WithName($"CollabCreateConversation{suffix}").RequireAuthorization(policy)
            .AddEndpointFilter<ValidationFilter<CollabConversationRequest>>();

        group.MapGet("/conversations/{conversationId:guid}", async (
                Guid caseId, Guid conversationId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetConversationAsync(ctx, caseId, conversationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabGetConversation{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/archive", async (
                Guid caseId, Guid conversationId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.ArchiveConversationAsync(ctx, caseId, conversationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabArchiveConversation{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/restore", async (
                Guid caseId, Guid conversationId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.RestoreConversationAsync(ctx, caseId, conversationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabRestoreConversation{suffix}").RequireAuthorization(policy);

        group.MapGet("/conversations/{conversationId:guid}/messages", async (
                Guid caseId, Guid conversationId, CollaborationService service, HttpContext http, CancellationToken ct,
                long? afterSequence = null, long? beforeSequence = null, int take = 50) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListMessagesAsync(ctx, caseId, conversationId, afterSequence, beforeSequence, take, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabListMessages{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/messages", async (
                Guid caseId, Guid conversationId, CollabMessageRequest dto,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.SendMessageAsync(ctx, caseId, conversationId,
                    new CollabSendMessageInput(
                        dto.Body ?? string.Empty, dto.ParentMessageId, dto.ClientMessageId,
                        dto.AttachmentAssetIds, dto.MentionMembershipIds), ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created(BasePath(http, portal, caseId)
                    + $"/collaboration/conversations/{conversationId}/messages/{outcome.Value.MessageId}", outcome.Value);
            })
            .WithName($"CollabSendMessage{suffix}").RequireAuthorization(policy)
            .AddEndpointFilter<ValidationFilter<CollabMessageRequest>>();

        group.MapGet("/conversations/{conversationId:guid}/messages/{messageId:guid}", async (
                Guid caseId, Guid conversationId, Guid messageId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetMessageAsync(ctx, caseId, conversationId, messageId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabGetMessage{suffix}").RequireAuthorization(policy);

        group.MapPatch("/conversations/{conversationId:guid}/messages/{messageId:guid}", async (
                Guid caseId, Guid conversationId, Guid messageId, CollabEditMessageRequest dto,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.EditMessageAsync(ctx, caseId, conversationId, messageId, dto.Body ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabEditMessage{suffix}").RequireAuthorization(policy)
            .AddEndpointFilter<ValidationFilter<CollabEditMessageRequest>>();

        group.MapDelete("/conversations/{conversationId:guid}/messages/{messageId:guid}", async (
                Guid caseId, Guid conversationId, Guid messageId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.WithdrawMessageAsync(ctx, caseId, conversationId, messageId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabWithdrawMessage{suffix}").RequireAuthorization(policy);

        group.MapGet("/conversations/{conversationId:guid}/messages/{messageId:guid}/revisions", async (
                Guid caseId, Guid conversationId, Guid messageId, CollaborationService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListRevisionsAsync(ctx, caseId, conversationId, messageId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabListRevisions{suffix}").RequireAuthorization(policy);

        group.MapDelete("/conversations/{conversationId:guid}/messages/{messageId:guid}/attachments/{attachmentId:guid}", async (
                Guid caseId, Guid conversationId, Guid messageId, Guid attachmentId,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.RemoveAttachmentAsync(ctx, caseId, conversationId, messageId, attachmentId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabRemoveAttachment{suffix}").RequireAuthorization(policy);

        group.MapGet("/conversations/{conversationId:guid}/messages/{messageId:guid}/attachments/{attachmentId:guid}/download", async (
                Guid caseId, Guid conversationId, Guid messageId, Guid attachmentId,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.DownloadAttachmentAsync(ctx, caseId, conversationId, messageId, attachmentId, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var file = outcome.Value;
                return Results.Stream(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
            })
            .WithName($"CollabDownloadAttachment{suffix}").RequireAuthorization(policy);

        group.MapGet("/conversations/{conversationId:guid}/mention-candidates", async (
                Guid caseId, Guid conversationId, CollaborationService service, HttpContext http,
                CancellationToken ct, string? q = null) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListMentionCandidatesAsync(ctx, caseId, conversationId, q, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabMentionCandidates{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/participants", async (
                Guid caseId, Guid conversationId, CollabParticipantRequest dto,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.AddParticipantAsync(ctx, caseId, conversationId, dto.MembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabAddParticipant{suffix}").RequireAuthorization(policy);

        group.MapDelete("/conversations/{conversationId:guid}/participants/{membershipId:guid}", async (
                Guid caseId, Guid conversationId, Guid membershipId,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.RemoveParticipantAsync(ctx, caseId, conversationId, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabRemoveParticipant{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/read", async (
                Guid caseId, Guid conversationId, CollabReadRequest dto,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.MarkReadAsync(ctx, caseId, conversationId, dto.LastReadSequence, ct);
                return outcome.IsSuccess ? Results.Ok(new { lastReadSequence = outcome.Value }) : Fail(outcome.Error, http);
            })
            .WithName($"CollabMarkRead{suffix}").RequireAuthorization(policy);

        group.MapPost("/conversations/{conversationId:guid}/mute", async (
                Guid caseId, Guid conversationId, CollabMuteRequest dto,
                CollaborationService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.SetMutedAsync(ctx, caseId, conversationId, dto.Muted, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabSetMuted{suffix}").RequireAuthorization(policy);

        group.MapGet("/search", async (
                Guid caseId, CollaborationService service, HttpContext http, CancellationToken ct,
                string? q = null, string? category = null, DateTimeOffset? fromUtc = null,
                DateTimeOffset? toUtc = null, bool? hasAttachment = null,
                int page = 1, int pageSize = 25) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail)) return fail!;
                var outcome = await service.SearchMessagesAsync(ctx, caseId, q, category,
                    fromUtc, toUtc, hasAttachment, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName($"CollabSearchMessages{suffix}").RequireAuthorization(policy);

        if (!portal)
        {
            group.MapGet("/eligible-participants", async (
                    Guid caseId, CollaborationService service, HttpContext http, CancellationToken ct,
                    string? visibility = null, string? q = null) =>
                {
                    if (!TryCtx(http, portal: false, out var ctx, out var fail)) return fail!;
                    var outcome = await service.ListEligibleParticipantsAsync(
                        ctx, caseId, string.IsNullOrWhiteSpace(visibility) ? ConversationVisibilities.Internal : visibility, q, ct);
                    return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
                })
                .WithName("CollabEligibleParticipantsLab").RequireAuthorization(policy);
        }

        group.MapGet("/stream", async (
                Guid caseId, CollaborationService service, CaseTrackingBroker broker,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, portal, out var ctx, out var fail))
                {
                    await WriteJsonProblemAsync(http, DomainErrors.AuthenticationFailed(), ct);
                    return;
                }
                if (!await service.CanStreamCaseAsync(ctx, caseId, ct))
                {
                    await WriteJsonProblemAsync(http, DomainErrors.Forbidden(), ct);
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
                            if (!await service.CanStreamCaseAsync(ctx, caseId, ct))
                            {
                                await WriteSseAsync(http, null, "access-revoked",
                                    new { code = "forbidden" }, ct);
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
                            if (!await service.CanStreamCaseAsync(ctx, caseId, ct))
                            {
                                await WriteSseAsync(http, signal.Sequence, "access-revoked",
                                    new { code = "forbidden" }, ct);
                                return;
                            }
                            await WriteSseAsync(http, signal.Sequence, "collaboration",
                                new { kind = signal.Kind, atUtc = signal.AtUtc, sequence = signal.Sequence }, ct);
                        }
                        signalTask = subscription.Reader.WaitToReadAsync(ct).AsTask();
                    }
                }
                catch (OperationCanceledException)
                {
                    // Client disconnected or host shutting down.
                }
            })
            .WithName($"CollabStream{suffix}").RequireAuthorization(policy);
    }

    private static string BasePath(HttpContext http, bool portal, Guid caseId) =>
        portal
            ? $"/api/v1/portal/cases/{caseId}"
            : $"/api/v1/orgs/{http.Request.RouteValues["orgId"]}/cases/{caseId}";

    private static bool TryCtx(
        HttpContext http, bool portal, out MembershipContext ctx, out IResult? fail)
    {
        ctx = Ctx(http)!;
        fail = null;
        if (ctx is null)
        {
            fail = Fail(DomainErrors.AuthenticationFailed(), http);
            return false;
        }
        if (!portal)
        {
            if (!Guid.TryParse(http.Request.RouteValues["orgId"]?.ToString(), out var orgId)
                || orgId != ctx.OrgId)
            {
                fail = Fail(DomainErrors.Forbidden(), http);
                return false;
            }
        }
        return true;
    }

    private static async Task WriteJsonProblemAsync(HttpContext http, Error error, CancellationToken ct)
    {
        await ProblemFactory.WriteResponseAsync(http, error,
            CorrelationIdMiddleware.GetCorrelationId(http), ct);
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

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
