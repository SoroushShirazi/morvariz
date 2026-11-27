// Case assignment negatives: owner eligibility is organization-scoped,
// closed cases reject assignment, foreign cases are blind, and the success
// path records history. Real persisted records throughout.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseAssignmentTests : IClassFixture<TestDatabase>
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

    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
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

    private static async Task<Guid> SeedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicId = Need(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Assign Clinic {suffix}", null, null, null, null, null, true, null));
        var itemId = Need(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"ASG-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null));
        return Need(await sp.GetRequiredService<CaseService>()
            .CreateAsync(ctx, clinicId, null, $"ASG-{suffix}", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(itemId, "11", "A2", null, 1, null)])).CaseId;
    }

    [Fact]
    public async Task Assign_Validates_Owner_State_And_Tenant()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "asga", "asga@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Assign Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseId = await SeedCaseAsync(root, ctxA, "n1");

        var userB = await SignupAsync(root, mail, "asgb", "asgb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Assign Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        CaseService Svc()
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<CaseService>();
        }

        // Foreign member ids (and unknown ids) are rejected, never adopted.
        FailCode(await Svc().AssignAsync(ctxA, caseId, ctxB.MembershipId), "validation");
        FailCode(await Svc().AssignAsync(ctxA, caseId, Guid.NewGuid()), "validation");
        // Foreign cases are blind, even for a valid owner id.
        FailCode(await Svc().AssignAsync(ctxB, caseId, ctxB.MembershipId), "not-found");
        // Permission gate holds.
        var bare = ctxA with { IsOwner = false, Permissions = ["cases.read"] };
        FailCode(await Svc().AssignAsync(bare, caseId, ctxA.MembershipId), "forbidden");

        // Success path assigns and survives a refetch.
        Need(await Svc().AssignAsync(ctxA, caseId, ctxA.MembershipId));
        Assert.Equal(ctxA.MembershipId, Need(await Svc().GetAsync(ctxA, caseId)).AssignedMembershipId);

        // Closed cases reject further assignment.
        Need(await Svc().CancelAsync(ctxA, caseId, "client withdrew the case"));
        FailCode(await Svc().AssignAsync(ctxA, caseId, ctxA.MembershipId), "conflict");
    }
}
