// Asset Library acceptance: org-wide search over real persisted assets.
// Synthetic fixtures only, isolated Test DB (Respawn per test), real temp filestore.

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
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AssetLibraryTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AssetLibraryTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

    private static readonly byte[] PngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private static byte[] PdfBytes(string extra) =>
        Encoding.ASCII.GetBytes("%PDF-1.4\n" + extra + "\n");

    private static byte[] StlBytes(string name) =>
        Encoding.ASCII.GetBytes($"solid {name}\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid {name}\n");

    private static byte[] ObjBytes() =>
        Encoding.ASCII.GetBytes("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Library Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"LIB-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    private static async Task<Guid> UploadAsync(
        ServiceProvider root, MembershipContext ctx, string name, string contentType, byte[] bytes, Guid? caseId = null)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        using var content = new MemoryStream(bytes);
        var outcome = await svc.UploadAsync(ctx, name, contentType, bytes.Length, content, caseId);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value.AssetId;
    }

    [Fact]
    public async Task Search_Returns_Only_Own_Org_Assets()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "libownera", "libownera@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Library Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "libownerb", "libownerb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Library Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        var pageA = await svc.SearchAsync(ctxA, null, null, null, null, null, null, false, 1, 50);
        Assert.True(pageA.IsSuccess);
        Assert.Empty(pageA.Value.Items);

        await UploadAsync(root, ctxA, "scan-a.png", "image/png", PngBytes);
        await UploadAsync(root, ctxB, "scan-b.png", "image/png", PngBytes);

        using var scope2 = root.CreateScope();
        var svc2 = scope2.ServiceProvider.GetRequiredService<DigitalAssetService>();
        var afterA = await svc2.SearchAsync(ctxA, null, null, null, null, null, null, false, 1, 50);
        var afterB = await svc2.SearchAsync(ctxB, null, null, null, null, null, null, false, 1, 50);
        Assert.True(afterA.IsSuccess && afterB.IsSuccess);
        Assert.Equal(1, afterA.Value.Total);
        Assert.Single(afterB.Value.Items);
        Assert.DoesNotContain(afterA.Value.Items, i => i.Asset.FileName == "scan-b.png");
        Assert.DoesNotContain(afterB.Value.Items, i => i.Asset.FileName == "scan-a.png");
    }

    [Fact]
    public async Task Search_Filters_By_Name_Type_Case_And_Dates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "libownerf", "libownerf@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Library Filter Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "f1");

        var now = DateTimeOffset.UtcNow;
        var scanId = await UploadAsync(root, ctx, "molar-scan.png", "image/png", PngBytes, caseId);
        await UploadAsync(root, ctx, "treatment-report.pdf", "application/pdf", PdfBytes("report"));
        await UploadAsync(root, ctx, "crown-model.stl", "model/stl", StlBytes("crown"));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        var byName = await svc.SearchAsync(ctx, null, "SCAN", null, null, null, null, false, 1, 50);
        Assert.True(byName.IsSuccess);
        Assert.Single(byName.Value.Items);
        Assert.Equal("molar-scan.png", byName.Value.Items[0].Asset.FileName);

        var byType = await svc.SearchAsync(ctx, null, null, "application/pdf", null, null, null, false, 1, 50);
        Assert.True(byType.IsSuccess);
        Assert.Single(byType.Value.Items);

        var byCase = await svc.SearchAsync(ctx, caseId, null, null, null, null, null, false, 1, 50);
        Assert.True(byCase.IsSuccess);
        Assert.Single(byCase.Value.Items);
        Assert.Equal(scanId, byCase.Value.Items[0].Asset.AssetId);
        Assert.Contains(caseId, byCase.Value.Items[0].CaseIds);

        var unlinked = await svc.SearchAsync(ctx, Guid.NewGuid(), null, null, null, null, null, false, 1, 50);
        Assert.True(unlinked.IsSuccess);
        Assert.Empty(unlinked.Value.Items);

        var future = await svc.SearchAsync(ctx, null, null, null, now.AddHours(1), null, null, false, 1, 50);
        Assert.True(future.IsSuccess);
        Assert.Empty(future.Value.Items);
        var past = await svc.SearchAsync(ctx, null, null, null, now.AddHours(-1), now.AddHours(1), null, false, 1, 50);
        Assert.True(past.IsSuccess);
        Assert.Equal(3, past.Value.Total);
    }

    [Fact]
    public async Task Search_Sorts_Paginates_And_Validates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "libowners", "libowners@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Library Sort Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        await UploadAsync(root, ctx, "b-scan.png", "image/png", PngBytes);
        await UploadAsync(root, ctx, "a-report.pdf", "application/pdf", PdfBytes("a"));
        await UploadAsync(root, ctx, "c-model.obj", "model/obj", ObjBytes());

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        var byName = await svc.SearchAsync(ctx, null, null, null, null, null, "fileName", false, 1, 50);
        Assert.True(byName.IsSuccess);
        Assert.Equal(["a-report.pdf", "b-scan.png", "c-model.obj"],
            byName.Value.Items.Select(i => i.Asset.FileName).ToArray());

        var page2 = await svc.SearchAsync(ctx, null, null, null, null, null, "fileName", false, 2, 1);
        Assert.True(page2.IsSuccess);
        Assert.Equal(3, page2.Value.Total);
        Assert.Single(page2.Value.Items);
        Assert.Equal("b-scan.png", page2.Value.Items[0].Asset.FileName);

        var badSort = await svc.SearchAsync(ctx, null, null, null, null, null, "hacker", false, 1, 50);
        Assert.True(badSort.IsFailure);
        Assert.Equal("validation", badSort.Error!.Code);

        var badRange = await svc.SearchAsync(ctx, null, null, null,
            DateTimeOffset.UtcNow.AddHours(1), DateTimeOffset.UtcNow, null, false, 1, 50);
        Assert.True(badRange.IsFailure);
        Assert.Equal("validation", badRange.Error!.Code);

        var badQuery = await svc.SearchAsync(ctx, null, new string('x', 101), null, null, null, null, false, 1, 50);
        Assert.True(badQuery.IsFailure);
        Assert.Equal("validation", badQuery.Error!.Code);

        // Zero/negative paging degrades to defaults instead of failing.
        var defaults = await svc.SearchAsync(ctx, null, null, null, null, null, null, false, 0, 0);
        Assert.True(defaults.IsSuccess);
        Assert.Equal(3, defaults.Value.Total);
    }

    [Fact]
    public async Task Search_Endpoint_Enforces_Auth_And_Tenant()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "libownera2", "libownera2@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Library Http Lab");
        var ctxA = await CtxAsync(root, userA, orgA);
        await UploadAsync(root, ctxA, "http-scan.png", "image/png", PngBytes);

        using var anon = _factory.CreateClient();
        using var anonRes = await anon.GetAsync($"/api/v1/orgs/{orgA}/assets?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Unauthorized, anonRes.StatusCode);

        var authed = _factory.CreateClient();
        var login = await authed.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "libownera2@lab.test", password = Pw, organizationId = null as Guid? });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var ok = await authed.GetAsync($"/api/v1/orgs/{orgA}/assets?q=http-scan&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var page = await ok.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal("http-scan.png", page.GetProperty("items")[0].GetProperty("fileName").GetString());
        Assert.Equal("image/png", page.GetProperty("items")[0].GetProperty("contentType").GetString());

        // Foreign org id with own valid token: forbidden, never another tenant's rows.
        using var foreign = await authed.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}/assets?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task Search_Requires_Read_Permission()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "libnoperm", "libnoperm@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Library Perm Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<DigitalAssetService>();
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        var stripped = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            IsOwner: false, Permissions: [], TokenVersion: m.TokenVersion);

        var outcome = await svc.SearchAsync(stripped, null, null, null, null, null, null, false, 1, 50);
        Assert.True(outcome.IsFailure);
        Assert.Equal("forbidden", outcome.Error!.Code);
    }
}
