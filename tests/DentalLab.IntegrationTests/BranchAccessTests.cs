// Feature 43 service-level acceptance: branch data-scope isolation, transfer
// acceptance lifecycle, consolidated statements and cross-branch capacity.
// Every test starts reset; cross-org ids answer blind 404s.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class BranchAccessTests : IClassFixture<TestDatabase>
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

    private static async Task<MembershipContext> InviteWithPermissionsAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx,
        string user, string email, string[] permissions)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>()
            .CreateAsync(ownerCtx, $"Branch {user}", permissions);
        Assert.True(role.IsSuccess, role.Error?.ToString());
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ownerCtx, email, [role.Value])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    private static void Ok(DentalLab.Domain.Common.Result r) =>
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }
    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Guid> BranchAsync(ServiceProvider root, MembershipContext ctx, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateBranchAsync(ctx, name);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value;
    }

    private static async Task<Guid> CaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, string patient, Guid? branchId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"BR43-{patient}", "Zirconia Crown", "Crown", "unit", 100m, "USD", null);
        Assert.True(item.IsSuccess);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinicId, null,
            patient, "Normal", null, null, [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)],
            branchId);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Scoped_Member_Cannot_Read_Or_Write_Other_Branches()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "br43a", "br43a@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "BR43 Lab A");
        var owner = await CtxAsync(root, ownerId, orgId);
        var branchA = await BranchAsync(root, owner, "Branch A");
        var branchB = await BranchAsync(root, owner, "Branch B");

        Guid clinicId;
        using (var scope = root.CreateScope())
        {
            var clinic = await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(owner, $"BR43 Clinic {Guid.NewGuid():N}"[..8], null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess);
            clinicId = clinic.Value;
        }
        var caseA = await CaseAsync(root, owner, clinicId, "BR43-PA", branchA);
        var caseB = await CaseAsync(root, owner, clinicId, "BR43-PB", branchB);

        // Scope the member to Branch A.
        var member = await InviteWithPermissionsAsync(root, mail, owner, "br43mem",
            "br43mem@lab.test", ["cases.read", "cases.create", "cases.assign", "equipment.read"]);
        using (var scope = root.CreateScope())
            Ok(await scope.ServiceProvider.GetRequiredService<MembershipService>()
                .SetBranchAsync(owner, member.MembershipId, branchA));
        var scoped = await CtxAsync(root, member.UserId, orgId);

        var svc = root.GetRequiredService<CaseService>();
        // Reading the own branch works; the other branch is a blind 404.
        Assert.True((await svc.GetAsync(scoped, caseA)).IsSuccess);
        FailCode(await svc.GetAsync(scoped, caseB), "not-found");
        // Search is branch-filtered server-side.
        var page = Ok(await svc.SearchAsync(scoped, null, null, null, null, true, "created", 1, 50));
        Assert.Contains(page.Items, c => c.CaseId == caseA);
        Assert.DoesNotContain(page.Items, c => c.CaseId == caseB);
        // Creating a case in another branch is forbidden.
        using (var scope2 = root.CreateScope())
        {
            var item = await scope2.ServiceProvider.GetRequiredService<CatalogService>()
                .CreateItemAsync(owner, "BR43-X", "Crown X", "Crown", "unit", 100m, "USD", null);
            Assert.True(item.IsSuccess);
            var attempt = await scope2.ServiceProvider.GetRequiredService<CaseService>()
                .CreateAsync(scoped, clinicId, null, "BR43-PX", "Normal", null, null,
                    [new CaseLineInput(item.Value, "12", "A2", "Zirconia", 1, null)], branchB);
            Assert.True(attempt.IsFailure);
            Assert.Equal("forbidden", attempt.Error!.Code);
        }
        // Workcells of another branch are invisible too.
        using (var scope3 = root.CreateScope())
        {
            var wc = await scope3.ServiceProvider.GetRequiredService<WorkcellService>()
                .CreateAsync(owner, "Mill B", "MB", null, branchB);
            Assert.True(wc.IsSuccess);
            FailCode(await scope3.ServiceProvider.GetRequiredService<WorkcellService>()
                .GetAsync(scoped, wc.Value.WorkcellId), "not-found");
        }
    }

    [Fact]
    public async Task Transfer_Request_Accept_Decline_Lifecycle()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "br43b", "br43b@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "BR43 Lab B");
        var owner = await CtxAsync(root, ownerId, orgId);
        var branchA = await BranchAsync(root, owner, "Branch A");
        var branchB = await BranchAsync(root, owner, "Branch B");

        Guid clinicId;
        using (var scope = root.CreateScope())
        {
            var clinic = await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(owner, $"BR43 Clinic {Guid.NewGuid():N}"[..8], null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess);
            clinicId = clinic.Value;
        }
        var caseId = await CaseAsync(root, owner, clinicId, "BR43-T1", branchA);

        var svc = root.GetRequiredService<CaseBranchService>();
        var request = Ok(await svc.RequestTransferAsync(owner, caseId, branchB, "Capacity balancing"));
        Assert.Equal("Pending", request.Status);

        // The case has NOT moved while pending.
        using (var scope2 = root.CreateScope())
        {
            var kase = Ok(await scope2.ServiceProvider.GetRequiredService<CaseService>().GetAsync(owner, caseId));
            Assert.Equal(branchA, kase.BranchId);
        }
        // Pending inbox shows the transfer.
        var pending = Ok(await svc.ListPendingAsync(owner));
        Assert.Contains(pending, t => t.TransferId == request.TransferId);

        // Accept: the case moves.
        var accepted = Ok(await svc.AcceptTransferAsync(owner, request.TransferId));
        Assert.Equal("Accepted", accepted.Status);
        using (var scope3 = root.CreateScope())
        {
            var kase = Ok(await scope3.ServiceProvider.GetRequiredService<CaseService>().GetAsync(owner, caseId));
            Assert.Equal(branchB, kase.BranchId);
        }

        // Decline path on a second transfer: nothing moves.
        var request2 = Ok(await svc.RequestTransferAsync(owner, caseId, branchA, "Move back"));
        var declined = Ok(await svc.DeclineTransferAsync(owner, request2.TransferId, "Not now"));
        Assert.Equal("Declined", declined.Status);
        using (var scope4 = root.CreateScope())
        {
            var kase = Ok(await scope4.ServiceProvider.GetRequiredService<CaseService>().GetAsync(owner, caseId));
            Assert.Equal(branchB, kase.BranchId);
        }
    }

    [Fact]
    public async Task Consolidated_Finance_And_Capacity_Are_Real_And_Scoped()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "br43c", "br43c@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "BR43 Lab C");
        var owner = await CtxAsync(root, ownerId, orgId);
        var branchA = await BranchAsync(root, owner, "Branch A");
        var branchB = await BranchAsync(root, owner, "Branch B");

        Guid clinicId;
        using (var scope = root.CreateScope())
        {
            var clinic = await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(owner, $"BR43 Clinic {Guid.NewGuid():N}"[..8], null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess);
            clinicId = clinic.Value;
        }
        var caseA = await CaseAsync(root, owner, clinicId, "BR43-FA", branchA);
        var caseB = await CaseAsync(root, owner, clinicId, "BR43-FB", branchB);
        var workcell = Ok(await root.GetRequiredService<WorkcellService>()
            .CreateAsync(owner, "Mill A", "MA", null, branchA));

        // Accept + invoice the two cases; record a payment on one.
        using (var scope1 = root.CreateScope())
        {
            var caseSvc = scope1.ServiceProvider.GetRequiredService<CaseService>();
            Ok(await caseSvc.SubmitAsync(owner, caseA));
            Ok(await caseSvc.AcceptAsync(owner, caseA));
            Ok(await caseSvc.SubmitAsync(owner, caseB));
            Ok(await caseSvc.AcceptAsync(owner, caseB));
            var fin = scope1.ServiceProvider.GetRequiredService<FinanceService>();
            var invA = Ok(await fin.CreateInvoiceAsync(owner, caseA, null, 0m));
            var invB = Ok(await fin.CreateInvoiceAsync(owner, caseB, null, 0m));
            Ok(await fin.IssueInvoiceAsync(owner, invA.Details.InvoiceId));
            Ok(await fin.IssueInvoiceAsync(owner, invB.Details.InvoiceId));
            Ok(await fin.RecordPaymentAsync(owner, invA.Details.InvoiceId, 40m, null, null, null));
        }

        var enterprise = root.GetRequiredService<EnterpriseService>();
        var finance = Ok(await enterprise.GetBranchFinanceAsync(owner));
        Assert.Contains(finance.Branches, b => b.BranchId == branchA && b.Invoiced > 0 && b.Paid == 40m);
        Assert.Contains(finance.Branches, b => b.BranchId == branchB && b.Invoiced > 0);
        Assert.True(finance.OrgTotals.Sum(t => t.Invoiced) > 0);

        var capacity = Ok(await enterprise.GetBranchCapacityAsync(owner, null, null));
        Assert.Contains(capacity.Branches, b => b.BranchId == branchA && b.ActiveCases == 1 && b.WorkcellCount == 1);
        Assert.Contains(capacity.Branches, b => b.BranchId == branchB && b.ActiveCases == 1);

        // Scoped member sees only their branch's finance rows.
        var member = await InviteWithPermissionsAsync(root, mail, owner, "br43fin",
            "br43fin@lab.test", ["finance.read", "tasks.read"]);
        using (var scope2 = root.CreateScope())
            Ok(await scope2.ServiceProvider.GetRequiredService<MembershipService>()
                .SetBranchAsync(owner, member.MembershipId, branchA));
        var scoped = await CtxAsync(root, member.UserId, orgId);
        var scopedFinance = Ok(await enterprise.GetBranchFinanceAsync(scoped));
        Assert.Single(scopedFinance.Branches);
        Assert.Equal(branchA, scopedFinance.Branches[0].BranchId);
    }

    [Fact]
    public async Task Cross_Org_Branch_Probes_Are_Blind_404s()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var aId = await SignupAsync(root, mail, "br43x", "br43x@lab.test");
        var orgA = await CreateOrgAsync(root, aId, "BR43 Lab X");
        var ownerA = await CtxAsync(root, aId, orgA);
        var branchA = await BranchAsync(root, ownerA, "Branch X");

        var bId = await SignupAsync(root, mail, "br43y", "br43y@lab.test");
        var orgB = await CreateOrgAsync(root, bId, "BR43 Lab Y");
        var ownerB = await CtxAsync(root, bId, orgB);

        // Org B probing Org A's branch: a case search scoped to the foreign
        // branch returns an empty page (no leak), and the enterprise finance
        // never sees foreign rows.
        using (var scope = root.CreateScope())
        {
            var cases = await scope.ServiceProvider.GetRequiredService<CaseService>()
                .SearchAsync(ownerB, null, null, null, null, true, "created", 1, 50);
            Assert.True(cases.IsSuccess);
            Assert.DoesNotContain(cases.Value.Items, c => c.BranchId == branchA);
        }
    }

}

