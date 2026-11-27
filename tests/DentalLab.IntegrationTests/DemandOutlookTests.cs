// G19 acceptance: honest-statistics demand outlook over persisted rows.
// Trailing-window average consumption × stated lead time vs live on-hand +
// open PO inflow; shortfall is a rule flag, never a score. Permission-gated,
// tenant-isolated, bounded, assumptions echoed.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DemandOutlookTests : IClassFixture<TestDatabase>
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

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<(Guid ItemId, Guid LocationId, Guid TaskId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = Ok(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Demand Clinic {suffix}", null, null, null, null, null, true, null));
        var catalogItem = Ok(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"DM-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null));
        var cases = sp.GetRequiredService<CaseService>();
        var created = Ok(await cases.CreateAsync(ctx, clinic, null, $"DM-PAT-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(catalogItem, "11", "A2", null, 1, null)]));
        Ok(await cases.SubmitAsync(ctx, created.CaseId));
        Ok(await cases.AcceptAsync(ctx, created.CaseId));
        var task = Ok(await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.CaseId, new TaskInput("Mill coping", null, ctx.MembershipId, null)));
        var inv = sp.GetRequiredService<InventoryService>();
        var item = Ok(await inv.CreateItemAsync(ctx, $"DM-STOCK-{suffix}", $"Powder {suffix}", null,
            "Ceramic", "g", null, null));
        var loc = Ok(await inv.CreateLocationAsync(ctx, $"Demand Shelf {suffix}"));
        return (item.ItemId, loc.LocationId, task.TaskId);
    }

    [Fact]
    public async Task Outlook_Flags_Shortfall_Then_Clears_With_Inflow()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "demandowner", "demandowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Demand Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemId, locId, taskId) = await FixturesAsync(root, ctx, "o1");

        DemandOutlookService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<DemandOutlookService>();

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var inv = sp.GetRequiredService<InventoryService>();
            Ok(await inv.ReceiveAsync(ctx, itemId, locId, 100m, "g", null, null, null, null, null));
            Ok(await inv.ConsumeDirectAsync(ctx, itemId, locId, 90m, taskId, null, false, null));

            var outlook = Ok(await Svc(scope).OutlookAsync(ctx, 30, 7, null));
            Assert.Equal(30, outlook.WindowDays);
            Assert.Equal(7, outlook.LeadTimeDays);
            var line = Assert.Single(outlook.Lines, l => l.ItemId == itemId);
            Assert.Equal(90m, line.ConsumedInWindow);
            Assert.Equal(3m, line.DailyRate);
            Assert.Equal(21m, line.ProjectedNeed);
            Assert.Equal(10m, line.OnHand);
            Assert.Equal(0m, line.Incoming);
            Assert.Equal(-11m, line.Coverage);
            Assert.True(line.Shortfall);
            Assert.False(outlook.Truncated);
            Assert.False(outlook.IncomingCapped);
            var json = System.Text.Json.JsonSerializer.Serialize(outlook);
            Assert.DoesNotContain("score", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("predict", json, StringComparison.OrdinalIgnoreCase);

            // An open purchase order offsets the projection (no auto-purchase).
            var pro = sp.GetRequiredService<ProcurementService>();
            var sup = Ok(await pro.CreateSupplierAsync(ctx, "Demand Supplies", null, null, null, null, default));
            var order = Ok(await pro.CreateOrderAsync(ctx, sup.SupplierId, null, null, default));
            Ok(await pro.AddLineAsync(ctx, order.OrderId, itemId, 50m, 2m, "USD", default));
            Ok(await pro.SendOrderAsync(ctx, order.OrderId, default));

            var after = Ok(await Svc(scope).OutlookAsync(ctx, 30, 7, itemId));
            var relined = Assert.Single(after.Lines);
            Assert.Equal(50m, relined.Incoming);
            Assert.Equal(39m, relined.Coverage);
            Assert.False(relined.Shortfall);
        }
    }

    [Fact]
    public async Task Outlook_Is_Gated_Validated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "demandowner2", "demandowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Demand Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        DemandOutlookService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<DemandOutlookService>();

        using (var scope = root.CreateScope())
        {
            var bare = ctx with { IsOwner = false, Permissions = ["users.read"] };
            FailCode(await Svc(scope).OutlookAsync(bare, 30, 7, null), "forbidden");
            FailCode(await Svc(scope).OutlookAsync(ctx, 0, 7, null), "validation");
            FailCode(await Svc(scope).OutlookAsync(ctx, 30, 91, null), "validation");
            FailCode(await Svc(scope).OutlookAsync(ctx, 30, 7, Guid.NewGuid()), "not-found");
        }

        var userB = await SignupAsync(root, mail, "demandowner2b", "demandowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Demand Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var foreign = Ok(await Svc(scope).OutlookAsync(ctxB, 30, 7, null));
            Assert.Empty(foreign.Lines);
        }
    }
}
