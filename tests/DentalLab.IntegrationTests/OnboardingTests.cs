// G39 service-level acceptance: onboarding progress derives from persisted
// clinic/case/file records — fresh clinics start incomplete, completing the
// underlying records flips steps, completion reflects live state, permission
// gates and tenant isolation hold, and the files step is gated (never assumed).

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OnboardingTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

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

    private static T Need<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Need(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, Guid clinicId, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var catalog = sp.GetRequiredService<CatalogService>();
        var item = Need(await catalog.CreateItemAsync(ctx, $"ONB-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null));
        var cases = sp.GetRequiredService<CaseService>();
        var created = Need(await cases.CreateAsync(ctx, clinicId, null, $"ONB-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item, "11", "A2", null, 1, null)]));
        return created.CaseId;
    }

    [Fact]
    public async Task Progress_Starts_Incomplete_And_Completes_From_Persisted_State()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "onbowner", "onbowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Onb Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        using (var scope = root.CreateScope())
            clinicId = Need(await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "Onb Clinic", null, null, null, null, null, true, null));

        async Task<ClinicOnboarding> Progress()
        {
            using var scope = root.CreateScope();
            return Need(await scope.ServiceProvider.GetRequiredService<ClinicOnboardingService>()
                .ProgressAsync(ctx, clinicId));
        }

        // Name-only clinic: every step incomplete, nothing invented.
        var fresh = await Progress();
        Assert.False(fresh.Complete);
        Assert.Equal(0, fresh.CompletedCount);
        Assert.Equal(5, fresh.RequiredCount);
        Assert.All(fresh.Steps, s => Assert.False(s.Complete));
        Assert.Contains(fresh.Steps, s => s.Key == "info" && s.Missing.Contains("contact-name"));

        // Completing the underlying records flips steps one by one.
        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            Assert.True((await crm.UpdateClinicAsync(ctx, clinicId, "Onb Clinic",
                "Sara Manager", "sara@clinic.test", null, "Tehran", "Shade A2 default; call before delivery",
                true, "Phone")).IsSuccess);
            Assert.True((await crm.CreateDentistAsync(ctx, clinicId, "Dr. Karimi", null, null, null)).IsSuccess);
        }
        var partial = await Progress();
        var byKey = partial.Steps.ToDictionary(s => s.Key);
        Assert.True(byKey["info"].Complete);
        Assert.True(byKey["users"].Complete);
        Assert.True(byKey["order-method"].Complete);
        Assert.True(byKey["settings"].Complete);
        Assert.False(byKey["files"].Complete);
        Assert.False(partial.Complete);
        Assert.Equal(4, partial.CompletedCount);

        // A file attached to the clinic's case completes the journey.
        var caseId = await CreateCaseAsync(root, ctx, clinicId, "f1");
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            Assert.True((await files.UploadAsync(ctx, "scan.png", "image/png",
                PngBytes.Length, content, caseId)).IsSuccess);
        }
        var done = await Progress();
        Assert.True(done.Complete);
        Assert.Equal(5, done.CompletedCount);
        Assert.All(done.Steps, s => Assert.True(s.Complete));

        // Overview shows the completed clinic with no gaps.
        using (var scope = root.CreateScope())
        {
            var overview = Need(await scope.ServiceProvider.GetRequiredService<ClinicOnboardingService>()
                .OverviewAsync(ctx, 1, 25));
            Assert.Equal(1, overview.Total);
            var item = Assert.Single(overview.Items);
            Assert.True(item.Complete);
            Assert.Empty(item.IncompleteSteps);
        }
    }

    [Fact]
    public async Task Files_Step_Is_Gated_And_Overview_Shows_Gaps()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "onbowner2", "onbowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Onb Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        using (var scope = root.CreateScope())
            clinicId = Need(await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "Onb Clinic 2", null, null, null, null, null, true, null));

        // Without assets.read the files step is gated — never silently complete.
        var limited = ctx with { IsOwner = false, Permissions = ["crm.read", "cases.read", "users.read"] };
        async Task<ClinicOnboarding> Gated()
        {
            using var scope = root.CreateScope();
            return Need(await scope.ServiceProvider.GetRequiredService<ClinicOnboardingService>()
                .ProgressAsync(limited, clinicId));
        }
        var gated = await Gated();
        var files = Assert.Single(gated.Steps, s => s.Key == "files");
        Assert.False(files.Complete);
        Assert.True(files.Gated);
        Assert.Contains("permission:assets.read", files.Missing);
        Assert.False(gated.Complete);

        // Overview surfaces the gap for manager follow-up.
        using (var scope = root.CreateScope())
        {
            var overview = Need(await scope.ServiceProvider.GetRequiredService<ClinicOnboardingService>()
                .OverviewAsync(ctx, 1, 25));
            var item = Assert.Single(overview.Items);
            Assert.False(item.Complete);
            Assert.Equal(5, item.IncompleteSteps.Count);
            Assert.Contains("info", item.IncompleteSteps);
        }
    }

    [Fact]
    public async Task Onboarding_Is_Permission_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "onbowner3", "onbowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Onb Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        using (var scope = root.CreateScope())
            clinicId = Need(await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "Onb Clinic 3", null, null, null, null, null, true, null));

        ClinicOnboardingService Svc()
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ClinicOnboardingService>();
        }

        var stranger = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await Svc().ProgressAsync(stranger, clinicId), "forbidden");
        FailCode(await Svc().OverviewAsync(stranger, 1, 25), "forbidden");
        var noCases = ctx with { IsOwner = false, Permissions = ["crm.read", "users.read"] };
        FailCode(await Svc().ProgressAsync(noCases, clinicId), "forbidden");

        var userB = await SignupAsync(root, mail, "onbowner3b", "onbowner3b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Onb Lab 3B");
        var ctxB = await CtxAsync(root, userB, orgB);
        FailCode(await Svc().ProgressAsync(ctxB, clinicId), "not-found");
        var overviewB = Need(await Svc().OverviewAsync(ctxB, 1, 25));
        Assert.Equal(0, overviewB.Total);
    }
}
