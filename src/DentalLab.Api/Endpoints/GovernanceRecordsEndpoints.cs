// Batch92: governance endpoints. Evidence management only — nothing here
// certifies compliance; human decisions stay explicit.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Governance;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record DeclareScopeRequest(string OperatingJurisdictions, string? DestinationJurisdictions, string? ManufacturingLocation, string LegalManufacturerStatus, string? LegalManufacturerNote);
public sealed record RecordSourceRequest(string Title, string Url, string Publisher, DateOnly? RevisionDate, string Jurisdiction, string Subject, string Scope, string Applicability, string? Section, string? Interpretation);
public sealed record CreateRiskRequest(string Identifier, string Title, string Description, string Category);
public sealed record SetRiskStatusRequest(string Status, string? Mitigation, string? Residual);
public sealed record CreateChangeRequest(string Identifier, string Category, string Description, string Reason);
public sealed record TransitionChangeRequest(string Status, string? Decision, string? Verification);
public sealed record RecordControlRequest(string Area, string Objective, string Implementation, string? Evidence);
public sealed record ReportIncidentRequest(string Reference, string Category, string? Scope);
public sealed record SetIncidentStatusRequest(string Status, string? Resolution);
public sealed record RecordPrivacyItemRequest(string Category, string Source, string Purpose, string Scope, string Recipients, string Location, bool Sensitive);
public sealed record SetRetentionPolicyRequest(string RecordKind, string? BusinessRetention, bool LegalHold);
public sealed record IntakeDataRequestRequest(string Category, string Scope);
public sealed record OpenReviewRequest(string Scope, string Objective, Guid ReviewerMembershipId);

public static class GovernanceRecordsEndpoints
{
    public static IEndpointRouteBuilder MapGovernanceRecords(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Governance").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/governance/scope", async (
                Guid orgId, ScopeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetGovernanceScope").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/scope", async (
                Guid orgId, DeclareScopeRequest dto, ScopeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeclareAsync(ctx, dto.OperatingJurisdictions, dto.DestinationJurisdictions,
                    dto.ManufacturingLocation, dto.LegalManufacturerStatus, dto.LegalManufacturerNote, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DeclareGovernanceScope").RequireAuthorization("perm:organization.manage")
            .AddEndpointFilter<ValidationFilter<DeclareScopeRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/sources", async (
                Guid orgId, RegulatorySourceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRegulatorySources").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/sources", async (
                Guid orgId, RecordSourceRequest dto, RegulatorySourceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RecordAsync(ctx, dto.Title, dto.Url, dto.Publisher, dto.RevisionDate,
                    dto.Jurisdiction, dto.Subject, dto.Scope, dto.Applicability, dto.Section, dto.Interpretation, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/sources/{outcome.Value.SourceId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RecordRegulatorySource").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<RecordSourceRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/risks", async (
                Guid orgId, RiskService service, HttpContext http,
                string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRisks").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/risks", async (
                Guid orgId, CreateRiskRequest dto, RiskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Identifier, dto.Title, dto.Description, dto.Category, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/risks/{outcome.Value.RiskId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateRisk").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateRiskRequest>>();

        orgs.MapPost("/{orgId:guid}/governance/risks/{riskId:guid}/status", async (
                Guid orgId, Guid riskId, SetRiskStatusRequest dto, RiskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetStatusAsync(ctx, riskId, dto.Status, dto.Mitigation, dto.Residual, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetRiskStatus").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SetRiskStatusRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/changes", async (
                Guid orgId, ChangeService service, HttpContext http,
                string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListChanges").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/changes", async (
                Guid orgId, CreateChangeRequest dto, ChangeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Identifier, dto.Category, dto.Description, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/changes/{outcome.Value.ChangeId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateChange").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateChangeRequest>>();

        orgs.MapPost("/{orgId:guid}/governance/changes/{changeId:guid}/transition", async (
                Guid orgId, Guid changeId, TransitionChangeRequest dto, ChangeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.TransitionAsync(ctx, changeId, dto.Status, dto.Decision, dto.Verification, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TransitionChange").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<TransitionChangeRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/controls", async (
                Guid orgId, SecurityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListControlsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListControls").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/controls", async (
                Guid orgId, RecordControlRequest dto, SecurityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RecordControlAsync(ctx, dto.Area, dto.Objective, dto.Implementation, dto.Evidence, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/controls/{outcome.Value.ControlId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RecordControl").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<RecordControlRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/incidents", async (
                Guid orgId, SecurityService service, HttpContext http,
                string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListIncidentsAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListIncidents").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/incidents", async (
                Guid orgId, ReportIncidentRequest dto, SecurityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReportIncidentAsync(ctx, dto.Reference, dto.Category, dto.Scope, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/incidents/{outcome.Value.IncidentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("ReportIncident").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<ReportIncidentRequest>>();

        orgs.MapPost("/{orgId:guid}/governance/incidents/{incidentId:guid}/status", async (
                Guid orgId, Guid incidentId, SetIncidentStatusRequest dto, SecurityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetIncidentStatusAsync(ctx, incidentId, dto.Status, dto.Resolution, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetIncidentStatus").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SetIncidentStatusRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/privacy", async (
                Guid orgId, PrivacyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListInventoryAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPrivacyInventory").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/privacy", async (
                Guid orgId, RecordPrivacyItemRequest dto, PrivacyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RecordItemAsync(ctx, dto.Category, dto.Source, dto.Purpose, dto.Scope, dto.Recipients, dto.Location, dto.Sensitive, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/privacy/{outcome.Value.ItemId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RecordPrivacyItem").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<RecordPrivacyItemRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/retention", async (
                Guid orgId, PrivacyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListPoliciesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRetentionPolicies").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/retention", async (
                Guid orgId, SetRetentionPolicyRequest dto, PrivacyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetPolicyAsync(ctx, dto.RecordKind, dto.BusinessRetention, dto.LegalHold, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetRetentionPolicy").RequireAuthorization("perm:retention.manage")
            .AddEndpointFilter<ValidationFilter<SetRetentionPolicyRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/data-requests", async (
                Guid orgId, PrivacyService service, HttpContext http,
                string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRequestsAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDataRequests").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/data-requests", async (
                Guid orgId, IntakeDataRequestRequest dto, PrivacyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.IntakeRequestAsync(ctx, dto.Category, dto.Scope, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/data-requests/{outcome.Value.RequestId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("IntakeDataRequest").RequireAuthorization("perm:retention.manage")
            .AddEndpointFilter<ValidationFilter<IntakeDataRequestRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/reviews", async (
                Guid orgId, ReviewService service, HttpContext http,
                string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListReviews").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/governance/reviews", async (
                Guid orgId, OpenReviewRequest dto, ReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OpenAsync(ctx, dto.Scope, dto.Objective, dto.ReviewerMembershipId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/governance/reviews/{outcome.Value.ReviewId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("OpenReview").RequireAuthorization("perm:retention.manage")
            .AddEndpointFilter<ValidationFilter<OpenReviewRequest>>();

        orgs.MapGet("/{orgId:guid}/governance/evidence", async (
                Guid orgId, EvidenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GovernanceEvidence").RequireAuthorization("perm:users.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
