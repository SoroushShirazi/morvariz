// MP13: Restoration Design Workspace routes. The case is the authorization anchor;
// reads require cases.read, brief/revision writes require design.upload. Cross-org
// and unknown case ids are blind 404s (service-enforced).
using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Cases;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class DesignEndpoints
{
    public static IEndpointRouteBuilder MapDesign(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/v1/cases").WithTags("Design").RequireAuthorization();

        cases.MapGet("/{caseId:guid}/design-workspace", async (
                Guid caseId, RestorationDesignService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetWorkspaceAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetDesignWorkspace").RequireAuthorization("perm:cases.read");

        cases.MapPut("/{caseId:guid}/design", async (
                Guid caseId, SaveDesignBriefRequest dto, RestorationDesignService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SaveBriefAsync(ctx, caseId,
                    new DesignBriefInput(dto.Objective, dto.Constraints, dto.HandoffNotes,
                        dto.SourceAssetId, dto.ExpectedRowVersion), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SaveDesignBrief").RequireAuthorization("perm:design.upload");

        cases.MapPost("/{caseId:guid}/design/revisions", async (
                Guid caseId, CreateDesignRevisionRequest dto, RestorationDesignService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateRevisionAsync(ctx, caseId,
                    new DesignRevisionInput(dto.ChangeSummary, dto.SourceAssetId), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{caseId}/design/revisions/{outcome.Value.RevisionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateDesignRevision").RequireAuthorization("perm:design.upload");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record SaveDesignBriefRequest(
    string? Objective, string? Constraints, string? HandoffNotes,
    Guid? SourceAssetId, string? ExpectedRowVersion);

public sealed record CreateDesignRevisionRequest(string ChangeSummary, Guid? SourceAssetId);
