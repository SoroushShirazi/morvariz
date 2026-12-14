// MP17 HTTP contract: real routes, two authenticated clients, exact-version
// pinning, spatial anchor, thread, assignment, status, close and tenant isolation.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CollaborativeReviewEndpointsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public CollaborativeReviewEndpointsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static string Quad() => """
        solid quad
        facet normal 0 0 1
        outer loop
        vertex 0 0 0
        vertex 10 0 0
        vertex 10 10 0
        endloop
        endfacet
        facet normal 0 0 1
        outer loop
        vertex 0 0 0
        vertex 10 10 0
        vertex 0 10 0
        endloop
        endfacet
        endsolid quad
        """;

    private async Task<(Guid OrgId, Guid CaseId, Guid AssetId, string Sha, string Owner, string Member, Guid MemberId)>
        SeedAsync(string tag)
    {
        var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"rv{tag}owner", email = $"rv{tag}owner@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var ownerUserId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = ownerUserId.ToString(), token = _factory.MailBox.GetToken("confirm", $"rv{tag}owner@lab.test") });

        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(ownerUserId, $"RV HTTP {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var ownerMembership = (await ms.FindActiveAsync(ownerUserId, orgId))!;
        var owner = new MembershipContext(ownerUserId, ownerMembership.MembershipId, orgId, null, true,
            await ms.GetPermissionsAsync(ownerMembership.MembershipId), ownerMembership.TokenVersion);
        var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"Reviewer-{tag}",
            ["users.read", "notifications.read", "cases.read", "design.review", "assets.read", "assets.download"]);
        var memberEmail = $"rv{tag}member@lab.test";
        Assert.True((await sp.GetRequiredService<MembershipService>().InviteAsync(owner, memberEmail, [role.Value])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            _factory.MailBox.GetToken("invite", memberEmail), $"rv{tag}member", Pw)).IsSuccess);
        var memberUserId = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync($"rv{tag}member"))!.UserId;
        var memberMembership = (await ms.FindActiveAsync(memberUserId, orgId))!;
        var memberCtx = new MembershipContext(memberUserId, memberMembership.MembershipId, orgId, null, false,
            await ms.GetPermissionsAsync(memberMembership.MembershipId), memberMembership.TokenVersion);

        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(owner, $"RV Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(owner, $"RVH-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(owner, clinic.Value, null,
            $"RVH-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        var bytes = Encoding.UTF8.GetBytes(Quad());
        using var stream = new MemoryStream(bytes);
        var asset = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            owner, "review.stl", "model/stl", bytes.Length, stream, created.Value.CaseId);
        Assert.True(asset.IsSuccess, asset.Error?.ToString());
        return (orgId, created.Value.CaseId, asset.Value.AssetId, asset.Value.Sha256,
            $"rv{tag}owner", memberEmail, memberCtx.MembershipId);
    }

    private async Task<HttpClient> LoginAsync(string user, Guid orgId)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    [Fact]
    public async Task Two_authenticated_clients_collaborate_on_the_same_pinned_version()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("a");
        var owner = await LoginAsync(seed.Owner, seed.OrgId);
        var member = await LoginAsync(seed.Member, seed.OrgId);

        var created = await owner.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/review-sessions", new
        {
            assetId = seed.AssetId, title = "Occlusal contact review", scope = "Check contacts",
            designRevisionId = (Guid?)null, invitedMembershipIds = new[] { seed.MemberId }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var session = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = session.GetProperty("sessionId").GetGuid();
        Assert.Equal(1, session.GetProperty("assetVersion").GetInt32());
        var pinned = await (await member.GetAsync($"/api/v1/review-sessions/{sessionId}"))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(seed.Sha, pinned.GetProperty("assetSha256").GetString());

        var joined = await member.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/join", new { });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);

        var item = await member.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/items", new
        {
            category = "Concern", title = "Mesial contact", body = "Please inspect.",
            tooth = "11",
            anchor = new { assetId = seed.AssetId, assetVersion = 1, sha256 = seed.Sha, x = 2.0, y = 2.0, z = 0.0 },
            measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null,
            comparisonId = (Guid?)null, assigneeMembershipId = seed.MemberId
        });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemBody = await item.Content.ReadFromJsonAsync<JsonElement>();
        var itemId = itemBody.GetProperty("item").GetProperty("itemId").GetGuid();
        Assert.Equal(0d, itemBody.GetProperty("item").GetProperty("anchor").GetProperty("surfaceDistance").GetDouble(), 6);
        Assert.Equal(0, itemBody.GetProperty("comments").GetArrayLength());

        var comment = await owner.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/items/{itemId}/comments",
            new { body = "I will adjust the contact.", parentCommentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, comment.StatusCode);
        var commentId = (await comment.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("commentId").GetGuid();

        var reply = await member.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/items/{itemId}/comments",
            new { body = "Please re-check after the change.", parentCommentId = commentId });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);

        var unresolvedClose = await owner.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/close", new { });
        Assert.Equal(HttpStatusCode.Conflict, unresolvedClose.StatusCode);

        var resolved = await owner.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/items/{itemId}/status",
            new { status = "Resolved", note = "Contact corrected in the revised design." });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal("Resolved", (await resolved.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("item").GetProperty("status").GetString());

        var closed = await owner.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/close", new { });
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("Closed", (await closed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var loaded = await member.GetAsync($"/api/v1/review-sessions/{sessionId}");
        Assert.Equal(HttpStatusCode.OK, loaded.StatusCode);
        var details = await loaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, details.GetProperty("items")[0].GetProperty("commentCount").GetInt32());
        Assert.Equal(seed.AssetId, details.GetProperty("assetId").GetGuid());
    }

    [Fact]
    public async Task Anonymous_non_participant_and_cross_org_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("b");
        var other = await SeedAsync("c");
        var owner = await LoginAsync(seed.Owner, seed.OrgId);
        var created = await owner.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/review-sessions", new
        {
            assetId = seed.AssetId, title = "Private review", scope = (string?)null,
            designRevisionId = (Guid?)null, invitedMembershipIds = Array.Empty<Guid>()
        });
        var sessionId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetGuid();

        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/review-sessions/{sessionId}")).StatusCode);

        var otherClient = await LoginAsync(other.Owner, other.OrgId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherClient.GetAsync($"/api/v1/review-sessions/{sessionId}")).StatusCode);

        // A valid member who was not invited is a blind not-found.
        var member = await LoginAsync(seed.Member, seed.OrgId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await member.GetAsync($"/api/v1/review-sessions/{sessionId}")).StatusCode);

        var badAnchor = await owner.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/items", new
        {
            category = "Observation", title = "Off surface", body = (string?)null, tooth = (string?)null,
            anchor = new { assetId = seed.AssetId, assetVersion = 1, sha256 = seed.Sha, x = 100.0, y = 100.0, z = 100.0 },
            measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null,
            comparisonId = (Guid?)null, assigneeMembershipId = (Guid?)null
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badAnchor.StatusCode);
    }
}
