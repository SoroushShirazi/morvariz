// Batch78: undatedOnly task filter — additive read-only predicate.
// Synthetic fixtures; isolated Test DB.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class Batch78ProductionTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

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
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Prod78 Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"PD78-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-78", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    [Fact]
    public async Task UndatedOnly_Returns_Only_Tasks_Without_Due_Date()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "und78", "und78@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Undated Lab 78");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "U1");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var dated = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Dated task", null, ctx.MembershipId, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3))));
            var dateless = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Dateless task", null, ctx.MembershipId, null));
            Assert.True(dated.IsSuccess && dateless.IsSuccess);

            var all = await svc.SearchTasksAsync(ctx, caseId, null, null, null, false, null, null, 1, 50);
            Assert.Equal(2, all.Value.Total);

            var undated = await svc.SearchTasksAsync(ctx, caseId, null, null, null, false, null, null, 1, 50, default, true);
            Assert.Equal(1, undated.Value.Total);
            Assert.Equal("Dateless task", undated.Value.Items.Single().Title);

            // Combines with status; completed dateless tasks still match (no state invented).
            var openUndated = await svc.SearchTasksAsync(ctx, caseId, null, "Open", null, false, null, null, 1, 50, default, true);
            Assert.Equal(1, openUndated.Value.Total);
        }
    }

    [Fact]
    public async Task Undated_Filter_Is_Blind_Cross_Org()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "und78a", "und78a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Undated A 78");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "UA");
        var ownerB = await SignupAsync(root, mail, "und78b", "und78b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Undated B 78");
        var ctxB = await CtxAsync(root, ownerB, orgB);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.True((await svc.CreateTaskAsync(ctxA, caseA,
                new TaskInput("Secret dateless", null, ctxA.MembershipId, null))).IsSuccess);

            var foreign = await svc.SearchTasksAsync(ctxB, caseA, null, null, null, false, null, null, 1, 50, default, true);
            Assert.Equal("not-found", foreign.Error!.Code);
        }
    }
}
