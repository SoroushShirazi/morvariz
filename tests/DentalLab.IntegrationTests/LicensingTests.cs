// Licensing integration acceptance (master brief): the write guard over the REAL
// pipeline + REAL SQL. Proves (a) an expired license still reads, (b) export stays
// reachable while read-only, (c) a device-bound license refuses another install,
// (d) a revoked license blocks writes — each with its stable code and 403.
// Also freezes the code → status mapping and the export/safe-method path rules.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Api.Errors;
using DentalLab.Api.Licensing;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Licensing;
using DentalLab.Domain.Licensing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using DentalLab.Application.Licensing.Ports;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class LicensingTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public LicensingTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient AnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<(Guid UserId, Guid OrgId, string Access)> SignedInAsync(string tag)
    {
        using var client = AnonymousClient();
        var user = $"lic-{tag}";
        var email = $"lic-{tag}@lab.test";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw });
        login.EnsureSuccessStatusCode();
        var memberless = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;

        using var orgClient = AnonymousClient();
        orgClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberless);
        var orgRes = await orgClient.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Licence Lab {tag}", timeZone = "UTC" });
        orgRes.EnsureSuccessStatusCode();
        var orgId = (await orgRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();

        var full = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        full.EnsureSuccessStatusCode();
        var access = (await full.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        return (userId, orgId, access);
    }

    private async Task<MembershipContext> ContextAsync(Guid userId, Guid orgId)
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var membership = await store.FindActiveAsync(userId, orgId);
        Assert.NotNull(membership);
        return new MembershipContext(membership!.UserId, membership.MembershipId, membership.OrgId,
            membership.BranchId, await store.IsOwnerAsync(membership.MembershipId),
            await store.GetPermissionsAsync(membership.MembershipId), membership.TokenVersion);
    }

    /// <summary>Issues through the real operator service (test e-mails are configured
    /// platform operators in the test host).</summary>
    private async Task<Guid> IssueAsync(Guid userId, Guid orgId, string? deviceId, string plan = LicensePlans.Lab1y)
    {
        var ctx = await ContextAsync(userId, orgId);
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<LicenseService>();
        var outcome = await service.IssueAsync(ctx,
            new LicenseIssueRequest(orgId, plan, deviceId, null, "integration test", null));
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        Invalidated(orgId);
        return outcome.Value.LicenseId;
    }

    private async Task RevokeAsync(Guid userId, Guid orgId, Guid licenseId)
    {
        var ctx = await ContextAsync(userId, orgId);
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<LicenseService>();
        var outcome = await service.RevokeAsync(ctx, licenseId, "integration test revocation");
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        Invalidated(orgId);
    }

    private async Task ExpireAsync(Guid orgId, Guid licenseId)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var store = sp.GetRequiredService<ILicenseStore>();
        var row = await store.GetAsync(licenseId);
        Assert.NotNull(row);
        row!.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        row.IssuedAtUtc = DateTimeOffset.UtcNow.AddDays(-2);
        row.LastSeenAtUtc = DateTimeOffset.UtcNow.AddHours(-3);
        await store.UpdateAsync(row);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Invalidated(orgId);
    }

    private void Invalidated(Guid orgId) =>
        _factory.Services.GetRequiredService<LicenseGuard>().Invalidate(orgId);

    private HttpRequestMessage Authed(HttpMethod method, string path, string access, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    private async Task<string> CodeOfAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("code").GetString()!;
    }

    [Fact]
    public async Task Expired_license_allows_reads_and_blocks_writes_with_license_read_only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, orgId, access) = await SignedInAsync($"exp{Guid.NewGuid():N}"[..12]);
        var licenseId = await IssueAsync(userId, orgId, deviceId: null);
        await ExpireAsync(orgId, licenseId);

        using var client = AnonymousClient();

        using var read = await client.SendAsync(
            Authed(HttpMethod.Get, $"/api/v1/orgs/{orgId}/members", access));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        using var write = await client.SendAsync(Authed(HttpMethod.Post, $"/api/v1/orgs/{orgId}/invitations", access,
            new { email = "blocked-invite@lab.test", roleIds = Array.Empty<Guid>() }));
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal("license-read-only", await CodeOfAsync(write));

        // The banner reports the same state the guard enforced.
        using var status = await client.SendAsync(Authed(HttpMethod.Get, "/api/v1/license/status", access));
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var statusBody = await status.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReadOnly", statusBody.GetProperty("mode").GetString());
        Assert.Equal("license-read-only", statusBody.GetProperty("code").GetString());
        Assert.True(statusBody.GetProperty("licensed").GetBoolean());
        Assert.Equal(0, statusBody.GetProperty("remainingSeconds").GetInt64());
    }

    [Fact]
    public async Task Export_stays_reachable_while_read_only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, orgId, access) = await SignedInAsync($"exp{Guid.NewGuid():N}"[..12]);
        var licenseId = await IssueAsync(userId, orgId, deviceId: null);
        await ExpireAsync(orgId, licenseId);

        using var client = AnonymousClient();
        using var export = await client.SendAsync(Authed(
            HttpMethod.Get, $"/api/v1/orgs/{orgId}/audit/export", access));
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Device_bound_license_refuses_another_installation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, orgId, access) = await SignedInAsync($"dev{Guid.NewGuid():N}"[..12]);
        var foreignDevice = "installation-" + Guid.NewGuid().ToString("N");
        Assert.NotEqual(foreignDevice, DentalLab.Application.Licensing.LicenseDevice.Current(null));
        await IssueAsync(userId, orgId, deviceId: foreignDevice);

        using var client = AnonymousClient();

        using var read = await client.SendAsync(Authed(HttpMethod.Get, $"/api/v1/orgs/{orgId}/members", access));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        using var write = await client.SendAsync(Authed(HttpMethod.Post, $"/api/v1/orgs/{orgId}/invitations", access,
            new { email = "mismatch@lab.test", roleIds = Array.Empty<Guid>() }));
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal("license-device-mismatch", await CodeOfAsync(write));

        using var status = await client.SendAsync(Authed(HttpMethod.Get, "/api/v1/license/status", access));
        var statusBody = await status.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("license-device-mismatch", statusBody.GetProperty("code").GetString());
        Assert.Equal(foreignDevice, statusBody.GetProperty("deviceId").GetString());
    }

    [Fact]
    public async Task Revoked_license_blocks_writes_with_license_revoked()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, orgId, access) = await SignedInAsync($"rev{Guid.NewGuid():N}"[..12]);
        var licenseId = await IssueAsync(userId, orgId, deviceId: null);
        await RevokeAsync(userId, orgId, licenseId);

        using var client = AnonymousClient();

        using var read = await client.SendAsync(Authed(HttpMethod.Get, $"/api/v1/orgs/{orgId}/members", access));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        using var write = await client.SendAsync(Authed(HttpMethod.Post, $"/api/v1/orgs/{orgId}/invitations", access,
            new { email = "revoked@lab.test", roleIds = Array.Empty<Guid>() }));
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal("license-revoked", await CodeOfAsync(write));

        using var export = await client.SendAsync(Authed(
            HttpMethod.Get, $"/api/v1/orgs/{orgId}/audit/export", access));
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
    }

    [Fact]
    public async Task An_organization_without_a_license_stays_fully_usable()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, orgId, access) = await SignedInAsync($"none{Guid.NewGuid():N}"[..12]);

        using var client = AnonymousClient();
        using var write = await client.SendAsync(Authed(HttpMethod.Post, $"/api/v1/orgs/{orgId}/invitations", access,
            new { email = "unmanaged@lab.test", roleIds = Array.Empty<Guid>() }));
        Assert.Equal(HttpStatusCode.Created, write.StatusCode);

        using var status = await client.SendAsync(Authed(HttpMethod.Get, "/api/v1/license/status", access));
        var body = await status.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("licensed").GetBoolean());
        Assert.Equal("license-not-required", body.GetProperty("code").GetString());
    }

    [Fact]
    public void License_codes_map_to_403_and_export_paths_are_always_allowed()
    {
        Assert.Equal(403, ProblemFactory.StatusOf("license-read-only"));
        Assert.Equal(403, ProblemFactory.StatusOf("license-revoked"));
        Assert.Equal(403, ProblemFactory.StatusOf("license-device-mismatch"));
        Assert.Equal(403, ProblemFactory.StatusOf("license-clock-tampered"));

        Assert.True(LicenseWriteGuardMiddleware.IsSafeMethod("GET"));
        Assert.True(LicenseWriteGuardMiddleware.IsSafeMethod("HEAD"));
        Assert.True(LicenseWriteGuardMiddleware.IsSafeMethod("OPTIONS"));
        Assert.False(LicenseWriteGuardMiddleware.IsSafeMethod("POST"));
        Assert.False(LicenseWriteGuardMiddleware.IsSafeMethod("DELETE"));

        Assert.True(LicenseWriteGuardMiddleware.IsAlwaysAllowed(
            new PathString($"/api/v1/orgs/{Guid.NewGuid()}/audit/export")));
        Assert.True(LicenseWriteGuardMiddleware.IsAlwaysAllowed("/api/v1/reports/csv"));
        Assert.True(LicenseWriteGuardMiddleware.IsAlwaysAllowed("/api/v1/orgs/x/saas/exports"));
        Assert.False(LicenseWriteGuardMiddleware.IsAlwaysAllowed("/api/v1/orgs/x/invitations"));
    }
}
