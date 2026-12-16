// FIN-PDF: printable invoice endpoint. Proves the server-rendered A4 PDF over
// real HTTP (Test DB, real auth): 200 + application/pdf + %PDF magic for the
// owner, blind 404 across orgs, 401 without a token. Content shaping itself
// is covered by InvoicePdfRenderTests (same assembly, no DB).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class InvoicePdfTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public InvoicePdfTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, string tag)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var mail = sp.GetRequiredService<TestMailBox>();
        var user = $"pdf-{tag}";
        var email = $"pdf-{tag}@lab.test";
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId)
    {
        using var scope = root.CreateScope();
        var orgId = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, $"PDF Lab {Guid.NewGuid():N}", "UTC");
        Assert.True(orgId.IsSuccess);
        return orgId.Value;
    }

    private static async Task<Guid> AcceptedCaseAsync(ServiceProvider root, Guid userId, Guid orgId, string clinicName, string itemCode)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        var ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var crm = sp.GetRequiredService<CrmService>();
        var clinic = await crm.CreateClinicAsync(ctx, clinicName, null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, "Dr Pdf", null, null, null);
        Assert.True(dentist.IsSuccess);
        var catalog = sp.GetRequiredService<CatalogService>();
        var item = await catalog.CreateItemAsync(ctx, itemCode, "Zirconia Crown", "Crown", "unit", 150m, "USD", null);
        Assert.True(item.IsSuccess);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, dentist.Value, "PDF-PAT-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 2, null)]);
        Assert.True(created.IsSuccess);
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var fin = sp.GetRequiredService<FinanceService>();
        var invoice = await fin.CreateInvoiceAsync(ctx, created.Value.CaseId, null, 0m);
        Assert.True(invoice.IsSuccess);
        Assert.True((await fin.IssueInvoiceAsync(ctx, invoice.Value.Details.InvoiceId)).IsSuccess);
        return invoice.Value.Details.InvoiceId;
    }

    private async Task<string> LoginAsync(HttpClient client, string user, Guid orgId)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task InvoicePdf_Returns_Real_Pdf_For_Owner()
    {
        await TestDatabaseSetup.ResetAsync();
        var tag = Guid.NewGuid().ToString("N");
        var root = TestServices.Build(new TestOptions());
        var userId = await SignupAsync(root, tag);
        var orgId = await CreateOrgAsync(root, userId);
        // Persian clinic name exercises the shaping path end to end.
        var invoiceId = await AcceptedCaseAsync(root, userId, orgId, $"کلینیک {tag}", $"PDFI-{tag[..6]}");

        using var client = _factory.CreateClient();
        var token = await LoginAsync(client, $"pdf-{tag}", orgId);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/invoices/{invoiceId}/pdf");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var res = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 2048, $"pdf too small: {bytes.Length}");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        var disposition = res.Content.Headers.ContentDisposition?.ToString() ?? "";
        Assert.Contains(".pdf", disposition);
    }

    [Fact]
    public async Task InvoicePdf_Is_Blind_Across_Orgs()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var tagA = Guid.NewGuid().ToString("N");
        var userA = await SignupAsync(root, "a" + tagA);
        var orgA = await CreateOrgAsync(root, userA);
        var invoiceA = await AcceptedCaseAsync(root, userA, orgA, "Clinic A", $"PDFA-{tagA[..6]}");

        var tagB = Guid.NewGuid().ToString("N");
        var userB = await SignupAsync(root, "b" + tagB);
        var orgB = await CreateOrgAsync(root, userB);

        using var client = _factory.CreateClient();
        var tokenB = await LoginAsync(client, $"pdf-b{tagB}", orgB);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/invoices/{invoiceA}/pdf");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);
        using var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task InvoicePdf_Requires_Authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        using var res = await client.GetAsync($"/api/v1/invoices/{Guid.NewGuid()}/pdf");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
