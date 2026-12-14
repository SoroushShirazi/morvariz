// Batch 49: security-assurance regression tests (isolated Test DB + ApiFactory; Dev untouched).
// Covers: no-store hardening on API incl. errors, auth anti-enumeration, MIME-spoof
// rejection on staff upload, cross-org file download blindness, traversal-safe filenames.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SecurityAssuranceTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public SecurityAssuranceTests(ApiFactory factory, TestDatabase database)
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

    private static void AssertNoStore(HttpResponseMessage res)
    {
        Assert.True(res.Headers.Contains("Cache-Control"), "Cache-Control missing");
        Assert.Contains("no-store", string.Join(",", res.Headers.GetValues("Cache-Control")));
    }

    [Theory]
    [InlineData("/api/v1/info")]
    [InlineData("/api/v1/does-not-exist")]
    public async Task Api_Responses_Carry_NoStore_Cache_Control(string path)
    {
        await TestDatabaseSetup.ResetAsync();
        using var res = await Anonymous.GetAsync(path);
        AssertNoStore(res);
        Assert.True(res.Headers.Contains("X-Content-Type-Options"));
    }

    [Fact]
    public async Task Error_Responses_Carry_NoStore_Cache_Control()
    {
        await TestDatabaseSetup.ResetAsync();
        using var res = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = "not-a-number", nationalCode = "x", purpose = "login" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        AssertNoStore(res);
    }

    [Fact]
    public async Task Login_Does_Not_Reveal_Whether_Identity_Exists()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "enumowner", "enumowner@lab.test");

        // Wrong password for an existing identity.
        var badPw = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "enumowner", password = "Wr0ngPassw0rd!" });
        // Unknown identity.
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "nobody-here", password = "Wr0ngPassw0rd!" });

        Assert.Equal(HttpStatusCode.Unauthorized, badPw.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var badBody = await badPw.Content.ReadFromJsonAsync<JsonElement>();
        var unknownBody = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            badBody.GetProperty("code").GetString(),
            unknownBody.GetProperty("code").GetString());
        Assert.Equal("authentication.failed",
            unknownBody.GetProperty("code").GetString());
    }

    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [Fact]
    public async Task Staff_Upload_Rejects_Mime_Spoof_And_Sanitizes_Traversal_Name()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "secupload", "secupload@lab.test");
        var memberless = await LoginClientAsync("secupload", Pw);
        var orgId = (await (await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Sec Lab", timeZone = "UTC" })).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("orgId").GetGuid();
        var authed = await LoginClientAsync("secupload", Pw, orgId);

        // Spoof: text bytes declared as image/png -> sniff mismatch -> 422.
        var spoof = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("NOT A PNG AT ALL...."));
        spoof.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var spoofForm = new MultipartFormDataContent { { spoof, "file", "evil.png" } };
        var spoofRes = await authed.PostAsync($"/api/v1/orgs/{orgId}/files", spoofForm);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, spoofRes.StatusCode);

        // Traversal filename is sanitized, never used as a path: upload succeeds, stored name is safe.
        var png = new ByteArrayContent(TinyPng);
        png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var traversalForm = new MultipartFormDataContent { { png, "file", "../../evil.png" } };
        var okRes = await authed.PostAsync($"/api/v1/orgs/{orgId}/files", traversalForm);
        Assert.Equal(HttpStatusCode.Created, okRes.StatusCode);
        var fileName = (await okRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fileName").GetString()!;
        Assert.DoesNotContain("..", fileName);
        Assert.DoesNotContain("/", fileName);
        Assert.DoesNotContain("\\", fileName);
    }

    [Fact]
    public async Task CrossOrg_File_Download_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "secownera", "secownera@lab.test");
        var memberlessA = await LoginClientAsync("secownera", Pw);
        var orgA = (await (await memberlessA.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Sec Lab A", timeZone = "UTC" })).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("orgId").GetGuid();
        var authedA = await LoginClientAsync("secownera", Pw, orgA);

        var png = new ByteArrayContent(TinyPng);
        png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { png, "file", "scan.png" } };
        var upload = await authedA.PostAsync($"/api/v1/orgs/{orgA}/files", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var assetId = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();

        // Second org must not reach org A's file (blind 404, not 403).
        await RegisterConfirmAsync(Anonymous, "secownerb", "secownerb@lab.test");
        var memberlessB = await LoginClientAsync("secownerb", Pw);
        var orgB = (await (await memberlessB.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Sec Lab B", timeZone = "UTC" })).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("orgId").GetGuid();
        var authedB = await LoginClientAsync("secownerb", Pw, orgB);

        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/files/{assetId}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/files/{assetId}")).StatusCode);
    }
}
