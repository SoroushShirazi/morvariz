// Batch86: integration registry, exchange packages, and job orchestration.
// Reads need integrations.read (imports.execute for import validation);
// writes need integrations.manage; enable/disable needs integrations.revoke.
// No webhook or callback routes exist by design (no unauthenticated ingress).

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Integration;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class IntegrationEndpoints
{
    public static IEndpointRouteBuilder MapIntegration(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Integration").RequireAuthorization();
        var ix = app.MapGroup("/api/v1/integration").WithTags("Integration").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/integration/connectors", async (
                Guid orgId, IntegrationService service, HttpContext http,
                string? q = null, string? category = null, string? status = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, category, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchConnectors").RequireAuthorization("perm:integrations.read");

        orgs.MapPost("/{orgId:guid}/integration/connectors", async (
                Guid orgId, Integration.RegisterConnectorRequest dto, IntegrationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RegisterAsync(ctx, dto.Name, dto.Vendor, dto.Category, dto.Kind,
                    dto.ConfigJson, dto.AuthMethod, dto.CredentialRef, dto.EquipmentId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/integration/connectors/{outcome.Value.ConnectorId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RegisterConnector").RequireAuthorization("perm:integrations.manage")
            .AddEndpointFilter<ValidationFilter<Integration.RegisterConnectorRequest>>();

        ix.MapGet("/connectors/{id:guid}", async (
                Guid id, IntegrationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetConnector").RequireAuthorization("perm:integrations.read");

        ix.MapPut("/connectors/{id:guid}", async (
                Guid id, Integration.UpdateConnectorRequest dto, IntegrationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.Name, dto.Vendor, dto.Category,
                    dto.ConfigJson, dto.AuthMethod, dto.CredentialRef, dto.EquipmentId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateConnector").RequireAuthorization("perm:integrations.manage")
            .AddEndpointFilter<ValidationFilter<Integration.UpdateConnectorRequest>>();

        ix.MapPost("/connectors/{id:guid}/status", async (
                Guid id, Integration.SetConnectorStatusRequest dto, IntegrationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, dto.Enable, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetConnectorStatus").RequireAuthorization("perm:integrations.revoke")
            .AddEndpointFilter<ValidationFilter<Integration.SetConnectorStatusRequest>>();

        ix.MapPost("/connectors/{id:guid}/test", async (
                Guid id, IntegrationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.TestConnectionAsync(ctx, id, null, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TestConnector").RequireAuthorization("perm:integrations.manage");

        ix.MapGet("/connectors/{id:guid}/status", async (
                Guid id, IntegrationJobService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.StatusAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ConnectorLiveStatus").RequireAuthorization("perm:integrations.read");

        orgs.MapGet("/{orgId:guid}/integration/packages", async (
                Guid orgId, ExchangeService service, HttpContext http,
                Guid? caseId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!caseId.HasValue)
                    return Fail(DomainErrors.Validation("A case reference is required to list packages."), http);
                var outcome = await service.ListForCaseAsync(ctx, caseId.Value, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListExchangePackages").RequireAuthorization("perm:integrations.read");

        orgs.MapPost("/{orgId:guid}/integration/packages/export", async (
                Guid orgId, Integration.CreateExportPackageRequest dto, ExchangeService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateExportAsync(ctx, dto.CaseId, dto.HandoffId, dto.ConnectorId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/integration/packages/{outcome.Value.Package.PackageId}",
                        new { package = outcome.Value.Package, job = outcome.Value.Job })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateExportPackage").RequireAuthorization("perm:integrations.manage")
            .RequireRateLimiting(RateLimitPolicies.Expensive)
            .AddEndpointFilter<ValidationFilter<Integration.CreateExportPackageRequest>>();

        orgs.MapPost("/{orgId:guid}/integration/packages/validate-import", async (
                Guid orgId, Integration.ValidateImportRequest dto, ExchangeService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ValidateImportAsync(ctx, dto.CaseId, dto.AssetId, dto.ConnectorId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/integration/packages/{outcome.Value.Package.PackageId}",
                        new { package = outcome.Value.Package, job = outcome.Value.Job })
                    : Fail(outcome.Error, http);
            })
            .WithName("ValidateImportPackage").RequireAuthorization("perm:imports.execute")
            .RequireRateLimiting(RateLimitPolicies.Expensive)
            .AddEndpointFilter<ValidationFilter<Integration.ValidateImportRequest>>();

        ix.MapGet("/packages/{id:guid}", async (
                Guid id, ExchangeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetExchangePackage").RequireAuthorization("perm:integrations.read");

        orgs.MapPost("/{orgId:guid}/integration/jobs", async (
                Guid orgId, Integration.SubmitJobRequest dto, IntegrationJobService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SubmitAsync(ctx, dto.ConnectorId, dto.Operation, dto.IdempotencyKey,
                    dto.CaseId, dto.AssetId, dto.HandoffId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/integration/jobs/{outcome.Value.JobId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("SubmitIntegrationJob").RequireAuthorization("perm:integrations.manage")
            .AddEndpointFilter<ValidationFilter<Integration.SubmitJobRequest>>();

        orgs.MapGet("/{orgId:guid}/integration/jobs", async (
                Guid orgId, IntegrationJobService service, HttpContext http,
                Guid? connectorId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRecentAsync(ctx, connectorId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListIntegrationJobs").RequireAuthorization("perm:integrations.read");

        ix.MapGet("/jobs/{id:guid}", async (
                Guid id, IntegrationJobService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetIntegrationJob").RequireAuthorization("perm:integrations.read");

        ix.MapPost("/jobs/{id:guid}/retry", async (
                Guid id, IntegrationJobService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RetryAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RetryIntegrationJob").RequireAuthorization("perm:integrations.manage");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
