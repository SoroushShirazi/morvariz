// Licensing endpoints.
//   GET  /api/v1/license/status            — banner source for the signed-in org
//   POST /api/v1/platform/licenses         — operator issue
//   POST /api/v1/platform/licenses/{id}/renew
//   POST /api/v1/platform/licenses/{id}/revoke
//   GET  /api/v1/platform/licenses         — operator list
//   GET  /api/v1/platform/licenses/{id}/file — signed .lic envelope (409 without a key)
// The operator plane reuses the existing platform boundary: route policy
// perm:platform.admin PLUS the configured-operator check inside the service.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Licensing;
using DentalLab.Api.Middleware;
using DentalLab.Application.Licensing;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record IssueLicenseRequestDto(
    Guid OrgId, string PlanCode, string? DeviceId, int? Seats, string? Notes, DateTimeOffset? ExpiresAtUtc);

public sealed record RenewLicenseRequestDto(DateTimeOffset? ExpiresAtUtc, int? Seats, string? Notes);

public sealed record RevokeLicenseRequestDto(string? Reason);

public static class LicenseEndpoints
{
    public static IEndpointRouteBuilder MapLicense(this IEndpointRouteBuilder app)
    {
        var license = app.MapGroup("/api/v1/license").WithTags("License").RequireAuthorization();

        license.MapGet("/status", async (
                LicenseService service, LicenseGuard guard, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.StatusAsync(ctx.OrgId, guard.DeviceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetLicenseStatus");

        var platform = app.MapGroup("/api/v1/platform/licenses").WithTags("License Platform")
            .RequireAuthorization("perm:platform.admin");

        platform.MapPost("/", async (
                IssueLicenseRequestDto dto, LicenseService service, LicenseGuard guard,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var request = new LicenseIssueRequest(
                    dto.OrgId, dto.PlanCode, dto.DeviceId, dto.Seats, dto.Notes, dto.ExpiresAtUtc);
                var outcome = await service.IssueAsync(ctx, request, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                guard.Invalidate(dto.OrgId);
                return Results.Created($"/api/v1/platform/licenses/{outcome.Value.LicenseId}", outcome.Value);
            })
            .WithName("IssueLicense");

        platform.MapPost("/{id:guid}/renew", async (
                Guid id, RenewLicenseRequestDto dto, LicenseService service, LicenseGuard guard,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RenewAsync(
                    ctx, id, new LicenseRenewRequest(dto.ExpiresAtUtc, dto.Seats, dto.Notes), ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                guard.Invalidate(outcome.Value.OrgId);
                return Results.Ok(outcome.Value);
            })
            .WithName("RenewLicense");

        platform.MapPost("/{id:guid}/revoke", async (
                Guid id, RevokeLicenseRequestDto dto, LicenseService service, LicenseGuard guard,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RevokeAsync(ctx, id, dto.Reason, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                guard.Invalidate(outcome.Value.OrgId);
                return Results.Ok(outcome.Value);
            })
            .WithName("RevokeLicense");

        platform.MapGet("/", async (
                Guid? orgId, int? cap, LicenseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, orgId, cap is > 0 ? cap.Value : 200, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListLicenses");

        platform.MapGet("/{id:guid}/file", async (
                Guid id, LicenseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var found = await service.GetAsync(ctx, id, ct);
                if (found.IsFailure) return Fail(found.Error, http);
                var signed = service.ExportFile(found.Value);
                if (signed.IsFailure) return Fail(signed.Error, http);
                var bytes = System.Text.Encoding.UTF8.GetBytes(signed.Value);
                http.Response.Headers["Cache-Control"] = "no-store";
                return Results.File(bytes, "application/json", LicenseFile.FileName);
            })
            .WithName("ExportLicenseFile");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
