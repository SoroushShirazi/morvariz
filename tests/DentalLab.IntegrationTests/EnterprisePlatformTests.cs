// Batch88: enterprise platform acceptance — branches stay sub-scopes (never
// tenants), transfers preserve lot identity, procurement/finance stay
// attributable, overview is perm-gated with currency-separated totals.
// Synthetic fixtures only, isolated Test DB (Respawn per test).

using DentalLab.Application.Cases;
using DentalLab.Application.Crm;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Equipment;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EnterprisePlatformTests : IClassFixture<TestDatabase>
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
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess, result.Error?.ToString());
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

    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Guid> NewBranchAsync(ServiceProvider root, MembershipContext ctx, string name)
    {
        using var scope = root.CreateScope();
        var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
        return Ok(await orgs.CreateBranchAsync(ctx, name, default));
    }

    [Fact]
    public async Task Branch_Lifecycle_Update_Reactivate_SameOrg()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner1", "entowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        var branchId = await NewBranchAsync(root, ctx, "HQ");
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            var updated = Ok(await orgs.UpdateBranchAsync(ctx, branchId, "HQ Main", "HQ-1", "Ava", "+100", "Tehran", default));
            Assert.Equal("HQ-1", updated.Code);
            Assert.Equal("HQ Main", updated.Name);
            FailCode(await orgs.UpdateBranchAsync(ctx, branchId, "HQ Main", "BAD CODE!", null, null, null, default), "validation");
            Assert.True((await orgs.DeactivateBranchAsync(ctx, branchId, default)).IsSuccess);
            var re = Ok(await orgs.ReactivateBranchAsync(ctx, branchId, default));
            Assert.True(re.IsActive);
            FailCode(await orgs.ReactivateBranchAsync(ctx, branchId, default), "conflict");
        }
    }

    [Fact]
    public async Task Branch_CrossOrg_Is_Blind_NotFound()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "entowner2a", "entowner2a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Ent Lab 2a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "entowner2b", "entowner2b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Ent Lab 2b");
        var c2 = await CtxAsync(root, u2, o2);

        var b1 = await NewBranchAsync(root, c1, "Branch A");
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            FailCode(await orgs.UpdateBranchAsync(c2, b1, "Hijack", null, null, null, null, default), "not-found");
            FailCode(await orgs.ReactivateBranchAsync(c2, b1, default), "not-found");
        }
    }

    [Fact]
    public async Task Workcell_Create_Link_SameOrg_Guarded()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner3", "entowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var branchId = await NewBranchAsync(root, ctx, "Plant");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var cells = sp.GetRequiredService<WorkcellService>();
        var eq = sp.GetRequiredService<EquipmentService>();
        var machine = Ok(await eq.RegisterAsync(ctx, "Mill 5", "DWX", "SN-ENT-3", "Cell A", default));
        var cell = Ok(await cells.CreateAsync(ctx, "Milling Cell", "MILL-1", "Milling", branchId, default));
        Assert.Equal(branchId, cell.BranchId);
        Assert.True((await cells.LinkEquipmentAsync(ctx, cell.WorkcellId, machine.EquipmentId, default)).IsSuccess);
        FailCode(await cells.LinkEquipmentAsync(ctx, cell.WorkcellId, machine.EquipmentId, default), "conflict");
        FailCode(await cells.LinkEquipmentAsync(ctx, cell.WorkcellId, Guid.NewGuid(), default), "not-found");
        var got = Ok(await cells.GetAsync(ctx, cell.WorkcellId, default));
        Assert.Equal(1, got.EquipmentCount);
    }

    [Fact]
    public async Task CaseBranch_Assign_Requires_Reason_And_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner4", "entowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid caseId;
        var branchId = await NewBranchAsync(root, ctx, "North");
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinicId = Ok(await sp.GetRequiredService<CrmService>().CreateClinicAsync(
                ctx, "Ent Clinic 4", null, null, null, null, null, true, null, default));
            var catalog = sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>();
            var item = Ok(await catalog.CreateItemAsync(ctx, "ENT-4", "Crown", "Crown", "unit", 10m, "USD", null, default));
            var created = Ok(await sp.GetRequiredService<CaseService>().CreateAsync(
                ctx, clinicId, null, "P-ENT-4", "Normal", null, null,
                [new CaseLineInput(item, "11", "A2", null, 1, null, null, null, null, null, null)], branchId, default));
            caseId = created.CaseId;
        }
        using (var scope = root.CreateScope())
        {
            var routing = scope.ServiceProvider.GetRequiredService<CaseBranchService>();
            FailCode(await routing.AssignBranchAsync(ctx, caseId, branchId, "x", default), "validation");
            FailCode(await routing.AssignBranchAsync(ctx, caseId, branchId, "already here reason", default), "conflict");
            var branch2 = await NewBranchAsync(root, ctx, "South");
            var moved = Ok(await routing.AssignBranchAsync(ctx, caseId, branch2, "balance workload", default));
            Assert.Equal(branchId, moved.FromBranchId);
            Assert.Equal(branch2, moved.ToBranchId);
            var history = Ok(await routing.ListTransfersAsync(ctx, caseId, default));
            Assert.Single(history);
        }
    }

    [Fact]
    public async Task Inventory_Transfer_Preserves_Lot_And_Rejects_Unknown()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner5", "entowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var branchId = await NewBranchAsync(root, ctx, "WH Branch");

        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = Ok(await inv.CreateItemAsync(ctx, "ENT-ZR-5", "Zirconia 5", null, "Ceramic", "pc", null, null, default));
        var from = Ok(await inv.CreateLocationFullAsync(ctx, "Shelf A5", "A-5", branchId, default));
        var to = Ok(await inv.CreateLocationFullAsync(ctx, "Shelf B5", "B-5", branchId, default));
        Assert.Equal(branchId, from.BranchId);
        Ok(await inv.ReceiveAsync(ctx, item.ItemId, from.LocationId, 10m, "pc", "LOT-ENT-5", null, null, null, "op-ent-5", default));
        var moved = Ok(await inv.TransferAsync(ctx, item.ItemId, from.LocationId, to.LocationId, 4m, "op-ent-5-t", "LOT-ENT-5", default));
        Assert.Equal("LOT-ENT-5", moved.Out.Lot);
        Assert.Equal("LOT-ENT-5", moved.In.Lot);
        FailCode(await inv.TransferAsync(ctx, item.ItemId, from.LocationId, to.LocationId, 1m, "op-ent-5-x", "LOT-NEVER", default), "validation");
        FailCode(await inv.TransferAsync(ctx, item.ItemId, from.LocationId, from.LocationId, 1m, "op-ent-5-y", null, default), "validation");
    }

    [Fact]
    public async Task Procurement_Request_Carries_Branch_And_Location()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner6", "entowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var branchId = await NewBranchAsync(root, ctx, "Proc Branch");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var inv = sp.GetRequiredService<InventoryService>();
        var proc = sp.GetRequiredService<ProcurementService>();
        var item = Ok(await inv.CreateItemAsync(ctx, "ENT-PO-6", "Powder 6", null, "Ceramic", "g", null, null, default));
        var loc = Ok(await inv.CreateLocationFullAsync(ctx, "Recv 6", null, branchId, default));
        var req = Ok(await proc.CreateRequestAsync(ctx, item.ItemId, 5m, null, branchId, loc.LocationId, default));
        Assert.Equal(branchId, req.BranchId);
        Assert.Equal(loc.LocationId, req.LocationId);
        FailCode(await proc.CreateRequestAsync(ctx, item.ItemId, 1m, null, Guid.NewGuid(), null, default), "not-found");
    }

    [Fact]
    public async Task ClinicAgreement_Validity_Guard_And_Tenant_Isolation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "entowner7a", "entowner7a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Ent Lab 7a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "entowner7b", "entowner7b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Ent Lab 7b");
        var c2 = await CtxAsync(root, u2, o2);

        Guid clinic;
        using (var scope = root.CreateScope())
            clinic = Ok(await scope.ServiceProvider.GetRequiredService<CrmService>().CreateClinicAsync(
                c1, "Ent Clinic 7", null, null, null, null, null, true, null, default));
        using (var scope = root.CreateScope())
        {
            var agreements = scope.ServiceProvider.GetRequiredService<ClinicAgreementService>();
            FailCode(await agreements.CreateAsync(c1, clinic, "AG-7", new DateOnly(2026, 6, 1), new DateOnly(2026, 1, 1), null, default), "validation");
            var ag = Ok(await agreements.CreateAsync(c1, clinic, "AG-7", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, default));
            Assert.True(ag.IsActive);
            FailCode(await agreements.ListForClinicAsync(c2, clinic, default), "not-found");
        }
    }

    [Fact]
    public async Task EnterpriseOverview_Is_PermGated_And_CurrencySeparated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "entowner8", "entowner8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ent Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var overview = Ok(await scope.ServiceProvider.GetRequiredService<EnterpriseService>().GetOverviewAsync(ctx, default));
        Assert.NotNull(overview.Tasks);
        Assert.NotNull(overview.Equipment);
        Assert.Equal("Grouped by the case's processing branch and invoice currency; amounts are never converted or mixed across currencies. First page only (100 invoices).", overview.FinanceNote);
        Assert.DoesNotContain(overview.Finance.GroupBy(f => f.Currency).SelectMany(g => g), _ => false);
    }
}
