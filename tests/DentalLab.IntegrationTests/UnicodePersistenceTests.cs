// Unicode-persistence probe (FIN-1 open finding, 2026-10-21): non-ASCII user data must
// round-trip byte-faithfully through EF/SQL Server. An earlier LIKE-without-wildcards probe
// and console-codepage reads wrongly suggested corruption; this test asserts codepoint-level
// equality at the service layer, which is the product-relevant contract. If it ever goes red,
// suspect ADO.NET parameter encoding or column types — never "fix" by stripping user text.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class UnicodePersistenceTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string PersianClinic = "کلینیک دندانپزشکی شمال";
    private const string PersianContact = "دکتر رضایی";
    private const string PersianNotes = "یادداشت فارسی با اعداد ۱۲۳ و نقطه‌ویرگول؛";
    private const string ArabicDentist = "د. أحمد الحسن";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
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

    [Fact]
    public async Task NonAscii_User_Data_RoundTrips_CodepointFaithful()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "uniowner", "uniowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Unicode Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId, dentistId, itemId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var clinic = await crm.CreateClinicAsync(ctx, PersianClinic, PersianContact, null, null,
                null, PersianNotes, true, null);
            Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
            clinicId = clinic.Value;
            var dentist = await crm.CreateDentistAsync(ctx, clinicId, ArabicDentist, null, null, null);
            Assert.True(dentist.IsSuccess, dentist.Error?.ToString());
            dentistId = dentist.Value;
            var catalog = sp.GetRequiredService<CatalogService>();
            var item = await catalog.CreateItemAsync(ctx, "UNI-1", "Zirconia Crown", "Crown",
                "unit", 120m, "USD", null);
            Assert.True(item.IsSuccess, item.Error?.ToString());
            itemId = item.Value;
        }

        // Read back through fresh scopes (no first-level-cache illusions).
        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            var detail = await crm.GetClinicAsync(ctx, clinicId);
            Assert.True(detail.IsSuccess, detail.Error?.ToString());
            Assert.Equal(PersianClinic, detail.Value.Name);
            Assert.Equal(PersianContact, detail.Value.ContactName);
            Assert.Equal(PersianNotes, detail.Value.Preferences);
            var dentists = await crm.ListDentistsAsync(ctx, clinicId, true);
            Assert.True(dentists.IsSuccess);
            Assert.Contains(dentists.Value, d => d.FullName == ArabicDentist);
        }

        // Full billing path with non-ASCII case notes: snapshots + invoice lines persist.
        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await cases.CreateAsync(ctx, clinicId, dentistId, "UNI-PAT-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), PersianNotes,
                [new CaseLineInput(itemId, "11", "A2", null, 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            caseId = created.Value.CaseId;
            Assert.True((await cases.SubmitAsync(ctx, caseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ctx, caseId)).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
            var invoice = await fin.CreateInvoiceAsync(ctx, caseId, null, 0m);
            Assert.True(invoice.IsSuccess, invoice.Error?.ToString());
            var line = Assert.Single(invoice.Value.Details.Lines);
            Assert.Contains("Zirconia Crown", line.Description, StringComparison.Ordinal);
            // The separator is plain ASCII by convention (server-authored persisted strings
            // stay in the portable subset); the assertion that matters is exact round-trip.
            var reread = await fin.GetAsync(ctx, invoice.Value.Details.InvoiceId);
            Assert.True(reread.IsSuccess);
            Assert.Equal(line.Description, Assert.Single(reread.Value.Lines).Description);
        }
    }
}
