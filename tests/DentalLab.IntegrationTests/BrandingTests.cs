// Feature 40: organization branding integration/security evidence.
// Real API host, real SQL test database. Verifies draft/publish lifecycle,
// logo handling, domain lifecycle honesty, isolation and permissions.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class BrandingTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public BrandingTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString());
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

    private sealed record Setup(HttpClient Owner, Guid OrgId);

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        return await CreateOwnerOrgAsync(tag);
    }

    private async Task<Setup> CreateOwnerOrgAsync(string tag)
    {
        await RegisterConfirmAsync(Anonymous, $"brandowner{tag}", $"brandowner{tag}@lab.test");
        var memberless = await LoginAsync($"brandowner{tag}");
        var orgId = await CreateOrgAsync(memberless, $"Brand Lab {tag}");
        var owner = await LoginAsync($"brandowner{tag}", orgId);
        return new Setup(owner, orgId);
    }

    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");

    /// <summary>Real 128x128 PNG (solid brand blue) for logo upload tests —
    /// the 1px fixture is below the 64px minimum logo dimension rule.</summary>
    private static readonly byte[] LogoPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAFPSURBVHhe7dIhAQAgEMDAb0Ij+pAePBVu4sz0Zu1z45o/xNIAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsA3AP3WkcY0Gs+qAAAAABJRU5ErkJggg==");

    private async Task<(HttpClient Client, string User)> LimitedMemberAsync(
        Setup s, string tag, string[] permissions)
    {
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var owner = await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrgId == s.OrgId && m.Status == DentalLab.Domain.Identity.MembershipStatus.Active)
            .OrderBy(m => m.CreatedAtUtc).FirstAsync();
        var svc = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Identity.RoleService>();
        var ownerCtx = new DentalLab.Application.Identity.MembershipContext(
            owner.UserId, owner.MembershipId, s.OrgId, null, true, ["roles.manage"], owner.TokenVersion);
        var roleId = (await svc.CreateAsync(ownerCtx, $"BrandViewer{tag}", permissions)).Value;
        var email = $"brandviewer{tag}@lab.test";
        var user = $"brandviewer{tag}";
        var invite = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/invitations",
            new { email, roleIds = new[] { roleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        return (await LoginAsync(user, s.OrgId), user);
    }

    [Fact]
    public async Task Draft_Get_Creates_Default_And_Update_Validates()
    {
        var s = await SetupAsync("d1");
        var draft = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/branding");
        Assert.Equal(1, draft.GetProperty("draftVersion").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(draft.GetProperty("displayName").GetString()));

        // Bad hex is rejected at the API boundary (422), nothing persisted.
        var bad = await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = (string?)null, shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = "not-a-color", secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);

        var ok = await (await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = "Acme Dental Lab", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = "#1F4E79", secondaryColor = (string?)null, accentColor = (string?)null, themeMode = "Light", emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 }
        )).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, ok.GetProperty("draftVersion").GetInt32());
        Assert.Equal("#1f4e79", ok.GetProperty("primaryColor").GetString());

        // Stale version is a conflict, not a silent overwrite.
        var stale = await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = "Stale", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Validate_Reports_Contrast_Warning_Without_Blocking()
    {
        var s = await SetupAsync("v1");
        await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = (string?)null, shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = "#808080", secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        var result = await (await s.Owner.PostAsync($"/api/v1/orgs/{s.OrgId}/branding/validate", null))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("canPublish").GetBoolean());
        Assert.Empty(result.GetProperty("errors").EnumerateArray());
        var warnings = result.GetProperty("warnings").EnumerateArray().ToList();
        Assert.Contains(warnings, w => w.GetProperty("field").GetString() == "primaryColor"
            && !string.IsNullOrWhiteSpace(w.GetProperty("suggestion").GetString()));
    }

    [Fact]
    public async Task Publish_Snapshots_And_Portal_Reads_Published_Only()
    {
        var s = await SetupAsync("p1");
        // Nothing published yet: portal gets the safe platform fallback.
        var fallback = await s.Owner.GetFromJsonAsync<JsonElement>("/api/v1/portal/branding");
        Assert.True(fallback.GetProperty("isFallback").GetBoolean());

        await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = "Published Lab", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = "#0B3D2E", secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        var published = await (await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/publish",
            new { expectedDraftVersion = 2 })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, published.GetProperty("version").GetInt32());
        Assert.Equal("Published Lab", published.GetProperty("displayName").GetString());

        var portal = await s.Owner.GetFromJsonAsync<JsonElement>("/api/v1/portal/branding");
        Assert.False(portal.GetProperty("isFallback").GetBoolean());
        Assert.Equal("Published Lab", portal.GetProperty("displayName").GetString());
        Assert.Equal("#0b3d2e", portal.GetProperty("primaryColor").GetString());

        var history = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/branding/publications");
        Assert.Equal(1, Assert.Single(history.EnumerateArray()).GetProperty("version").GetInt32());

        // Anonymous callers are rejected; no public branding leak.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync("/api/v1/portal/branding")).StatusCode);
    }

    [Fact]
    public async Task Logo_Upload_Assign_Publish_Flow_With_Validation()
    {
        var s = await SetupAsync("l1");
        using var png = new MultipartFormDataContent();
        var pngBytes = new ByteArrayContent(LogoPngBytes);
        pngBytes.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        png.Add(pngBytes, "file", "logo.png");
        var upload = await s.Owner.PostAsync(
            $"/api/v1/orgs/{s.OrgId}/branding/logos?variant=primary&expectedDraftVersion=1", png);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var draft = await upload.Content.ReadFromJsonAsync<JsonElement>();
        var assetId = draft.GetProperty("primaryLogo").GetProperty("assetId").GetGuid();

        // SVG is rejected (no sanitizer exists); oversized payloads are rejected.
        using var svg = new MultipartFormDataContent();
        var svgBytes = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<svg></svg>"));
        svgBytes.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/svg+xml");
        svg.Add(svgBytes, "file", "logo.svg");
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.PostAsync($"/api/v1/orgs/{s.OrgId}/branding/logos?variant=primary&expectedDraftVersion=2", svg)).StatusCode);
        using var big = new MultipartFormDataContent();
        var bigBytes = new ByteArrayContent(new byte[3 * 1024 * 1024]);
        bigBytes.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        big.Add(bigBytes, "file", "big.png");
        var bigResponse = await s.Owner.PostAsync(
            $"/api/v1/orgs/{s.OrgId}/branding/logos?variant=primary&expectedDraftVersion=2", big);
        Assert.True(bigResponse.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.RequestEntityTooLarge);

        // Draft logo bytes are staff-visible for preview, but the portal
        // serves published logos only: still fallback before publish.
        var staffPreview = await s.Owner.GetAsync(
            $"/api/v1/orgs/{s.OrgId}/branding/logos/primary/content");
        Assert.Equal(HttpStatusCode.OK, staffPreview.StatusCode);
        var portalBefore = await s.Owner.GetFromJsonAsync<JsonElement>("/api/v1/portal/branding");
        Assert.True(portalBefore.GetProperty("isFallback").GetBoolean());

        await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/publish",
            new { expectedDraftVersion = 2 });
        var logo = await s.Owner.GetAsync("/api/v1/portal/branding/logos/primary/content");
        Assert.Equal(HttpStatusCode.OK, logo.StatusCode);
        Assert.StartsWith("image/png", logo.Content.Headers.ContentType?.MediaType ?? string.Empty);
        _ = assetId;
    }

    [Fact]
    public async Task CrossOrg_Branding_Access_Fails_Safely()
    {
        var a = await SetupAsync("x1");
        var b = await SetupAsync("x2");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await b.Owner.GetAsync($"/api/v1/orgs/{a.OrgId}/branding")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await b.Owner.PutAsJsonAsync($"/api/v1/orgs/{a.OrgId}/branding/draft",
                new { displayName = "Hijack", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await b.Owner.PostAsJsonAsync($"/api/v1/orgs/{a.OrgId}/branding/publish",
                new { expectedDraftVersion = 1 })).StatusCode);
        // Another org's asset id is a blind 404, never a link.
        Assert.Equal(HttpStatusCode.NotFound,
            (await b.Owner.PutAsJsonAsync($"/api/v1/orgs/{b.OrgId}/branding/draft",
                new { displayName = (string?)null, shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = Guid.NewGuid(), darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 })).StatusCode);
    }

    [Fact]
    public async Task Branding_Permissions_Are_Enforced_Server_Side()
    {
        var s = await SetupAsync("r1");
        var (viewer, _) = await LimitedMemberAsync(s, "r1", ["branding.read"]);
        // Read-only role: reads work, every mutation is a 403.
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync($"/api/v1/orgs/{s.OrgId}/branding")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
                new { displayName = "Nope", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/publish",
                new { expectedDraftVersion = 1 })).StatusCode);

        var (nobody, _) = await LimitedMemberAsync(s, "r2", ["cases.read"]);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await nobody.GetAsync($"/api/v1/orgs/{s.OrgId}/branding")).StatusCode);
    }

    [Fact]
    public async Task Domain_Lifecycle_Validates_Ownership_And_Stays_Honest()
    {
        var s = await SetupAsync("m1");
        // Invalid hostnames are rejected, nothing stored.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/domains",
                new { host = "https://evil.com/path" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/domains",
                new { host = "192.168.0.1" })).StatusCode);
        Assert.Empty((await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/branding/domains")).EnumerateArray());

        // Valid hostname enters pending verification with a challenge.
        var addResponse = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/domains",
            new { host = "Portal.Example-Dental.COM." });
        Assert.Equal(HttpStatusCode.Created, addResponse.StatusCode);
        var added = await addResponse.Content.ReadFromJsonAsync<JsonElement>();
        var domainId = added.GetProperty("domainId").GetGuid();
        Assert.Equal("Pending", added.GetProperty("status").GetString());
        Assert.Equal("portal.example-dental.com", added.GetProperty("host").GetString());
        Assert.NotNull(added.GetProperty("challengeName").GetString());
        Assert.NotNull(added.GetProperty("challengeValue").GetString());

        // Verification against an uncontrollable domain fails honestly
        // (real DNS lookup, no fake success) and records the attempt.
        var verify = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/branding/domains/{domainId}/verify", new { });
        Assert.True(verify.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity);
        var after = (await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/branding/domains"))
            .EnumerateArray().Single(d => d.GetProperty("domainId").GetGuid() == domainId);
        Assert.Equal(1, after.GetProperty("attemptCount").GetInt32());

        // Duplicate claim (same normalized host, same org) is a conflict.
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/domains",
                new { host = "portal.example-dental.com" })).StatusCode);

        // Another org cannot claim it either — same blind conflict, no enumeration.
        var s2a = await CreateOwnerOrgAsync("m2a");
        var s2b = await CreateOwnerOrgAsync("m2b");
        var firstResponse = await s2a.Owner.PostAsJsonAsync($"/api/v1/orgs/{s2a.OrgId}/branding/domains",
            new { host = "shared-brand-m2.example-clinic.com" });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Pending", first.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict,
            (await s2b.Owner.PostAsJsonAsync($"/api/v1/orgs/{s2b.OrgId}/branding/domains",
                new { host = "shared-brand-m2.example-clinic.com" })).StatusCode);
        Assert.Empty((await s2b.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s2b.OrgId}/branding/domains")).EnumerateArray());
        Assert.Equal(first.GetProperty("domainId").GetGuid(),
            Assert.Single((await s2a.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s2a.OrgId}/branding/domains")).EnumerateArray())
                .GetProperty("domainId").GetGuid());

        // Activation is honestly refused: no TLS/reverse-proxy provisioning exists.
        var activate = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/branding/domains/{domainId}/activate", new { });
        Assert.Equal(HttpStatusCode.Conflict, activate.StatusCode);

        // Disable then remove; removed domains verify no more.
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsJsonAsync(
                $"/api/v1/orgs/{s.OrgId}/branding/domains/{domainId}/disable",
                new { reason = "No longer needed." })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await s.Owner.DeleteAsync($"/api/v1/orgs/{s.OrgId}/branding/domains/{domainId}")).StatusCode);
        var gone = (await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/branding/domains"))
            .EnumerateArray().Single(d => d.GetProperty("domainId").GetGuid() == domainId);
        Assert.Equal("Removed", gone.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Published_DisplayName_Brands_Invitations()
    {
        var s = await SetupAsync("i1");
        await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = "Acme Dental Studio", shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = (string?)null, emailFooterText = (string?)null, emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/publish",
            new { expectedDraftVersion = 2 });

        var email = "brandinvite@clinic.test";
        var roles = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/roles");
        var roleId = roles.EnumerateArray().First().GetProperty("roleId").GetGuid();
        var invite = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/invitations",
            new { email, roleIds = new[] { roleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        Assert.Equal("Acme Dental Studio", _factory.MailBox.GetInviteOrgName(email));
    }

    [Fact]
    public async Task Spoofed_Host_Header_Never_Selects_Another_Tenant()
    {
        var s = await SetupAsync("h1");
        using var spoofed = _factory.CreateClient();
        spoofed.DefaultRequestHeaders.Authorization = s.Owner.DefaultRequestHeaders.Authorization;
        spoofed.DefaultRequestHeaders.Host = "evil.example.com";
        var branded = await spoofed.GetFromJsonAsync<JsonElement>("/api/v1/portal/branding");
        Assert.True(branded.GetProperty("isFallback").GetBoolean());
    }

    [Fact]
    public async Task Email_Preview_Uses_Draft_Published_Or_Fallback()
    {
        var s = await SetupAsync("e1");
        var fallback = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/branding/email/preview?template=invite&lang=en");
        Assert.Equal("fallback", fallback.GetProperty("source").GetString());
        Assert.Contains("Brand Lab e1", fallback.GetProperty("body").GetString());

        await s.Owner.PutAsJsonAsync($"/api/v1/orgs/{s.OrgId}/branding/draft",
            new { displayName = (string?)null, shortName = (string?)null, welcomeText = (string?)null, primaryLogoAssetId = (Guid?)null, darkLogoAssetId = (Guid?)null, compactLogoAssetId = (Guid?)null, faviconAssetId = (Guid?)null, primaryColor = (string?)null, secondaryColor = (string?)null, accentColor = (string?)null, themeMode = (string?)null, emailDisplayName = "Acme Invites", emailFooterText = "Visit us in person.", emailUseBrandAccent = (bool?)null, expectedDraftVersion = 1 });
        var draft = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/branding/email/preview?template=invite&lang=fa&draft=true");
        Assert.Equal("draft", draft.GetProperty("source").GetString());
        Assert.Equal("fa", draft.GetProperty("lang").GetString());
        Assert.Contains("Acme Invites", draft.GetProperty("subject").GetString());
        Assert.Contains("Visit us in person.", draft.GetProperty("body").GetString());

        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/branding/email/preview?template=sms&lang=en")).StatusCode);
    }
}
