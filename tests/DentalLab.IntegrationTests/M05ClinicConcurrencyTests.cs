// Clinic optimistic concurrency (HTTP + service + SQL proof), isolated Test DB.
// Contract under test:
//   * GET /clinics/{id} exposes `rowVersion` (base64 of the SQL rowversion);
//   * PUT with the current token succeeds (200);
//   * PUT with a stale token is rejected (409 conflict) and never overwrites;
//   * reload returns the newer state and a newer token that is accepted again;
//   * missing token is ACCEPTED for backward compatibility (documented last-write-wins);
//     malformed tokens are rejected, never treated as "missing".
// The SQL-level test deliberately exercises the tracked-entity path so the proof
// does not depend on the service pre-check alone.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M05ClinicConcurrencyTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public M05ClinicConcurrencyTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, string password, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task RegisterConfirmAsync(HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private static object ClinicBody(string name, string? expectedRowVersion = null) => new
    {
        name,
        contactName = (string?)null,
        email = (string?)null,
        phone = (string?)null,
        address = (string?)null,
        preferences = (string?)null,
        contactConsent = true,
        preferredChannel = (string?)null,
        expectedRowVersion
    };

    private static async Task<(string? Name, string? RowVersion)> ReadClinicAsync(HttpClient client, Guid clinicId)
    {
        var response = await client.GetAsync($"/api/v1/clinics/{clinicId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("name").GetString(), body.GetProperty("rowVersion").GetString());
    }

    // The required end-to-end flow: read -> update (200) -> stale token (409) -> reload newer.
    [Fact]
    public async Task Http_Read_Update_Stale_Reload_And_Missing_Token_Behaviour()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "clinicver", "clinicver@lab.test");
        var orgId = await CreateOrgAsync(await LoginClientAsync("clinicver", Pw), "Clinic Version Lab");
        var authed = await LoginClientAsync("clinicver", Pw, orgId);

        var create = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            ClinicBody("Versioned Clinic"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var clinicId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();

        // 1. Read: the detail model exposes a base64 rowversion (SQL rowversion is 8 bytes).
        var (name0, token1) = await ReadClinicAsync(authed, clinicId);
        Assert.Equal("Versioned Clinic", name0);
        Assert.False(string.IsNullOrWhiteSpace(token1));
        Assert.Equal(8, Convert.FromBase64String(token1!).Length);

        // 2. Update with the token just read -> 200.
        var update = await authed.PutAsJsonAsync($"/api/v1/clinics/{clinicId}",
            ClinicBody("Versioned Clinic v2", token1));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        // 3. The same (now stale) token is a conflict, and the rejected write did not apply.
        var stale = await authed.PutAsJsonAsync($"/api/v1/clinics/{clinicId}",
            ClinicBody("Stale overwrite", token1));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var staleBody = await stale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict", staleBody.GetProperty("code").GetString());

        // 4. Reload returns the newer state and a token for that newer version.
        var (name2, token2) = await ReadClinicAsync(authed, clinicId);
        Assert.Equal("Versioned Clinic v2", name2);
        Assert.NotEqual(token1, token2);

        // 5. The reloaded token is accepted -> 200 (the loop is usable, not one-shot).
        var update2 = await authed.PutAsJsonAsync($"/api/v1/clinics/{clinicId}",
            ClinicBody("Versioned Clinic v3", token2));
        Assert.Equal(HttpStatusCode.OK, update2.StatusCode);

        // 6. Missing token: ACCEPTED for backward compatibility (documented last-write-wins).
        //    Existing clients that predate this contract keep working; the write still moves
        //    the row so old tokens stay stale.
        var noToken = await authed.PutAsJsonAsync($"/api/v1/clinics/{clinicId}",
            ClinicBody("Versioned Clinic v4"));
        Assert.Equal(HttpStatusCode.OK, noToken.StatusCode);
        var (name4, token4) = await ReadClinicAsync(authed, clinicId);
        Assert.Equal("Versioned Clinic v4", name4);
        Assert.NotEqual(token2, token4);

        // 7. Malformed token is NOT treated as missing: it can never match a real
        //    rowversion, so it must fail closed as a conflict.
        var malformed = await authed.PutAsJsonAsync($"/api/v1/clinics/{clinicId}",
            ClinicBody("Malformed overwrite", "not-a-base64-rowversion!!"));
        Assert.Equal(HttpStatusCode.Conflict, malformed.StatusCode);
        var (nameAfterMalformed, tokenAfterMalformed) = await ReadClinicAsync(authed, clinicId);
        Assert.Equal("Versioned Clinic v4", nameAfterMalformed);
        Assert.Equal(token4, tokenAfterMalformed);
    }

    // True overlap: both requests read the same version and attempt the write together.
    // Exactly one UPDATE can win; the loser must fail as 409/conflict, never silently win.
    [Fact]
    public async Task Concurrent_Clinic_Updates_With_The_Same_Token_Have_Exactly_One_Winner()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var userId = await SignupAsync(root, mail, "clinicrace", "clinicrace@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Clinic Race Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        string token;
        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            var created = await crm.CreateClinicAsync(ctx, "Race Clinic", null, null, null, null, null, true, null);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            clinicId = created.Value;
            var details = await crm.GetClinicAsync(ctx, clinicId);
            Assert.True(details.IsSuccess, details.Error?.ToString());
            Assert.False(string.IsNullOrWhiteSpace(details.Value.RowVersion));
            token = details.Value.RowVersion!;
        }

        using var barrier = new Barrier(2);
        async Task<string> Attempt(string name)
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<CrmService>()
                .UpdateClinicAsync(ctx, clinicId, name, null, null, null, null, null, true, null,
                    expectedRowVersion: token);
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code;
        }

        var attempts = await Task.WhenAll(
            Task.Run(() => Attempt("Race winner A")),
            Task.Run(() => Attempt("Race winner B")));
        var winner = Assert.Single(attempts.Where(a => a == "ok"));
        Assert.Equal("ok", winner);
        Assert.Equal("conflict", Assert.Single(attempts.Where(a => a != "ok")));

        using var verify = root.CreateScope();
        var reloaded = await verify.ServiceProvider.GetRequiredService<CrmService>()
            .GetClinicAsync(ctx, clinicId);
        Assert.True(reloaded.IsSuccess);
        // The persisted name is one of the two racers, never a blend or the stale row.
        Assert.Contains(reloaded.Value.Name, new[] { "Race winner A", "Race winner B" });
    }

    // SQL-level proof: load the row, let a competing update commit, then save the stale
    // tracked entity. The failure comes from EF's rowversion predicate (the store pins
    // OriginalValue), so this passes only when the database write is actually guarded.
    [Fact]
    public async Task Clinic_RowVersion_Guards_The_Sql_Update_Not_Just_The_Service_Precheck()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var userId = await SignupAsync(root, mail, "clinicsql", "clinicsql@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Clinic SQL Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        string token;
        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            var created = await crm.CreateClinicAsync(ctx, "Tracked Clinic", null, null, null, null, null, true, null);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            clinicId = created.Value;
            token = (await crm.GetClinicAsync(ctx, clinicId)).Value.RowVersion!;
        }

        // A first context tracks the row at version N.
        using var staleScope = root.CreateScope();
        var staleDb = staleScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var tracked = await staleDb.Clinics.IgnoreQueryFilters()
            .SingleAsync(c => c.ClinicId == clinicId);
        Assert.Equal(8, tracked.RowVersion.Length);

        // A competing service update commits version N+1 using the real token.
        using (var winnerScope = root.CreateScope())
        {
            var updated = await winnerScope.ServiceProvider.GetRequiredService<CrmService>()
                .UpdateClinicAsync(ctx, clinicId, "Competing Edit", null, null, null, null, null, true, null,
                    expectedRowVersion: token);
            Assert.True(updated.IsSuccess, updated.Error?.ToString());
        }

        // The stale tracked write must be rejected by the UPDATE predicate.
        tracked.Name = "Stale tracked overwrite";
        var uow = staleScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => uow.SaveChangesAsync());

        using var verify = root.CreateScope();
        var persisted = await verify.ServiceProvider.GetRequiredService<OperationsDbContext>()
            .Clinics.IgnoreQueryFilters().SingleAsync(c => c.ClinicId == clinicId);
        Assert.Equal("Competing Edit", persisted.Name);
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }
}
