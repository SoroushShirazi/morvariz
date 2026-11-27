// G40 service-level acceptance: feedback submit/list validation, shipment
// linkage guard, cross-org blindness, permissions, audit.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Feedback;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class FeedbackTests : IClassFixture<TestDatabase>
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

    private static FeedbackService Fb(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<FeedbackService>();
    }

    private static async Task<Guid> CompletedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Fb Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var item = await catalog.CreateItemAsync(ctx, $"FB-{suffix}", "Fb Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"FB-PAT-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.CompleteAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Submit_List_Validation_And_Shipment_Link()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "fbowner1", "fbowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fb Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CompletedCaseAsync(root, ctx, "f1");
        var svc = Fb(root);

        FailCode(await svc.SubmitAsync(ctx, caseId, null, 0, null), "validation");
        FailCode(await svc.SubmitAsync(ctx, caseId, null, 6, null), "validation");
        var longComment = new string('x', 1001);
        FailCode(await svc.SubmitAsync(ctx, caseId, null, 5, longComment), "validation");

        var five = Ok(await svc.SubmitAsync(ctx, caseId, null, 5, "Perfect fit"));
        Assert.Equal(5, five.Score);
        Assert.Equal("Perfect fit", five.Comment);

        // Shipment must belong to the case: a foreign shipment id is rejected.
        FailCode(await svc.SubmitAsync(ctx, caseId, Guid.NewGuid(), 2, "Late"), "validation");
        await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, caseId);

        using (var scope = root.CreateScope())
        {
            var ship = scope.ServiceProvider.GetRequiredService<ShipmentService>();
            var draft = Ok(await ship.CreateDraftAsync(ctx, caseId));
            Ok(await ship.MarkReadyAsync(ctx, draft.ShipmentId));
            Ok(await ship.HandOverAsync(ctx, draft.ShipmentId, "Pickup", null));
            Ok(await ship.DeliverAsync(ctx, draft.ShipmentId, "Front Desk", null));
            var linked = Ok(await svc.SubmitAsync(ctx, caseId, draft.ShipmentId, 2, "Box dented"));
            Assert.Equal(draft.ShipmentId, linked.ShipmentId);
        }

        var list = Ok(await svc.ListByCaseAsync(ctx, caseId));
        Assert.Equal(2, list.Count);

        // Cross-org blindness + permission gate.
        var other = await SignupAsync(root, mail, "fbowner1b", "fbowner1b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Fb Lab 1B");
        var ctxB = await CtxAsync(root, other, orgB);
        FailCode(await svc.SubmitAsync(ctxB, caseId, null, 1, null), "not-found");
        FailCode(await svc.ListByCaseAsync(ctxB, caseId), "not-found");
        var pleb = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await svc.SubmitAsync(pleb, caseId, null, 5, null), "forbidden");
        FailCode(await svc.ListByCaseAsync(pleb, caseId), "forbidden");

        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "case-feedback")
                .Select(a => a.Action).ToListAsync();
            Assert.Equal(2, actions.Count(a => a == "feedback.submitted"));
        }
    }
}
