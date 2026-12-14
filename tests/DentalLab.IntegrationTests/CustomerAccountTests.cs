// Phase 36 acceptance: customer account lifecycle over the authoritative Clinic
// master, duplicate detection, verification, ownership, history and isolation.

using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Crm;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CustomerAccountTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail,
        string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value,
            mail.GetToken("confirm", email))).IsSuccess);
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

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId,
        Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId),
            m.TokenVersion);
    }

    private static async Task<Guid> NewClinicAsync(ServiceProvider root, MembershipContext ctx,
        string name, string? email = null, string? phone = null)
    {
        using var scope = root.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, name, "Contact", email, phone, null, null, true, null);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value;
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
    public async Task Clinic_Creation_Account_Lifecycle_Verification_Duplicates_And_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "custowner", "custowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Customer Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinicId = await NewClinicAsync(root, ctx, "Smile Craft", "smile@clinic.test", "+1 555 0100");

        using var scope = root.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<CustomerAccountService>();

        var initial = Ok(await accounts.GetByClinicAsync(ctx, clinicId));
        Assert.Equal("Onboarding", initial.Status);
        Assert.Equal("Unverified", initial.VerificationState);
        Assert.Equal("Clinic", initial.AccountType);
        Assert.Null(initial.OwnerMembershipId);
        Assert.Null(initial.ActivatedAtUtc);
        Assert.Contains(initial.History, e => e.EventType == "Created");

        var list = Ok(await accounts.ListAsync(ctx, "Smile", null, 1, 25));
        Assert.Equal(1, list.Total);
        Assert.Equal("Smile Craft", Assert.Single(list.Items).ClinicName);
        var codeFilter = Ok(await accounts.ListAsync(ctx, "Smile", "Onboarding", 1, 25));
        Assert.Equal(1, codeFilter.Total);
        Assert.Equal(0, Ok(await accounts.ListAsync(ctx, "Smile", "Active", 1, 25)).Total);

        var updated = Ok(await accounts.UpdateAsync(ctx, initial.AccountId, "C-100", "ClinicGroup"));
        Assert.Equal("C-100", updated.CustomerCode);
        Assert.Equal("ClinicGroup", updated.AccountType);
        Assert.Contains(updated.History, e => e.EventType == "CodeChanged");
        Assert.Contains(updated.History, e => e.EventType == "TypeChanged");

        // Same email/phone creates a conservative duplicate warning (never an auto-merge).
        var secondClinicId = await NewClinicAsync(root, ctx, "Smile Craft North",
            "smile@clinic.test", "+1 555 0100");
        var second = Ok(await accounts.GetByClinicAsync(ctx, secondClinicId));
        Assert.Contains(second.Duplicates, d => d.AccountId == initial.AccountId
            && d.Reasons.Contains("email", StringComparison.Ordinal)
            && d.Reasons.Contains("phone", StringComparison.Ordinal));
        FailCode(await accounts.UpdateAsync(ctx, second.AccountId, "C-100", "Clinic"),
            "conflict");
        FailCode(await accounts.UpdateAsync(ctx, second.AccountId, null, "IndividualDentist"),
            "validation");

        // Explicit lifecycle: no shortcut from Onboarding to Active.
        FailCode(await accounts.TransitionAsync(ctx, initial.AccountId, "Active", null),
            "conflict");
        Ok(await accounts.TransitionAsync(ctx, initial.AccountId, "PendingVerification", null));
        FailCode(await accounts.TransitionAsync(ctx, initial.AccountId, "Active", null),
            "validation");
        var verified = Ok(await accounts.SetVerificationAsync(ctx, initial.AccountId,
            "Verified", "Clinic identity checked against the business record."));
        Assert.Equal("Verified", verified.VerificationState);
        var active = Ok(await accounts.TransitionAsync(ctx, initial.AccountId, "Active", null));
        Assert.Equal("Active", active.Status);
        Assert.NotNull(active.ActivatedAtUtc);
        FailCode(await accounts.SetVerificationAsync(ctx, initial.AccountId, "Unverified",
            "Attempt to remove verification while active."), "conflict");
        FailCode(await accounts.TransitionAsync(ctx, initial.AccountId, "Onboarding", null),
            "conflict");

        Assert.Equal("Restricted", Ok(await accounts.TransitionAsync(ctx,
            initial.AccountId, "Restricted", "Temporary commercial review.")).Status);
        Assert.Equal("Active", Ok(await accounts.TransitionAsync(ctx,
            initial.AccountId, "Active", "Review completed.")).Status);
        Assert.Equal("Dormant", Ok(await accounts.TransitionAsync(ctx,
            initial.AccountId, "Dormant", "No activity this season.")).Status);
        Assert.Equal("Active", Ok(await accounts.TransitionAsync(ctx,
            initial.AccountId, "Active", "Customer resumed ordering.")).Status);
        Assert.Equal("Closed", Ok(await accounts.TransitionAsync(ctx,
            initial.AccountId, "Closed", "Relationship ended.")).Status);
        FailCode(await accounts.UpdateAsync(ctx, initial.AccountId, "C-200", "Clinic"),
            "conflict");
        var reopened = Ok(await accounts.TransitionAsync(ctx, initial.AccountId, "Active",
            "Customer returned with a new agreement."));
        Assert.Equal("Active", reopened.Status);

        Assert.Contains(reopened.History, e => e.EventType == "StatusChanged"
            && e.ToValue == "Restricted");
        Assert.Contains(reopened.History, e => e.EventType == "VerificationChanged");
        Assert.Equal(1, Ok(await accounts.ListAsync(ctx, null, "Active", 1, 25)).Total);
    }

    [Fact]
    public async Task Account_Operations_Are_Tenant_And_Permission_Scoped_And_Owner_Is_Validated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "custa", "custa@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Customer Tenant A");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var clinicA = await NewClinicAsync(root, ctxA, "Tenant A Clinic");
        var ownerB = await SignupAsync(root, mail, "custb", "custb@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Customer Tenant B");
        var ctxB = await CtxAsync(root, ownerB, orgB);
        var clinicB = await NewClinicAsync(root, ctxB, "Tenant B Clinic");

        using var scope = root.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<CustomerAccountService>();
        var a = Ok(await accounts.GetByClinicAsync(ctxA, clinicA));
        var b = Ok(await accounts.GetByClinicAsync(ctxB, clinicB));

        // Tenant isolation is a blind 404 for reads and mutations.
        FailCode(await accounts.GetAsync(ctxB, a.AccountId), "not-found");
        FailCode(await accounts.TransitionAsync(ctxB, a.AccountId, "PendingVerification", null),
            "not-found");
        FailCode(await accounts.AssignOwnerAsync(ctxB, a.AccountId,
            ctxB.MembershipId, "Cross-tenant owner attempt."), "not-found");
        Assert.DoesNotContain(Ok(await accounts.ListAsync(ctxB, null, null, 1, 50)).Items,
            i => i.AccountId == a.AccountId);
        Assert.Single(Ok(await accounts.ListAsync(ctxA, null, null, 1, 50)).Items.Where(
            i => i.AccountId == a.AccountId));

        // crm.read cannot mutate.
        var reader = new MembershipContext(ctxA.UserId, ctxA.MembershipId, orgA, null,
            false, ["crm.read"], 1);
        FailCode(await accounts.UpdateAsync(reader, a.AccountId, "READ-ONLY", "Clinic"),
            "forbidden");
        FailCode(await accounts.TransitionAsync(reader, a.AccountId, "PendingVerification", null),
            "forbidden");

        // Owner assignment requires an active member and a reason.
        FailCode(await accounts.AssignOwnerAsync(ctxA, a.AccountId, Guid.NewGuid(),
            "Unknown member."), "validation");
        FailCode(await accounts.AssignOwnerAsync(ctxA, a.AccountId, ctxA.MembershipId, "x"),
            "validation");
        var assigned = Ok(await accounts.AssignOwnerAsync(ctxA, a.AccountId,
            ctxA.MembershipId, "Primary relationship owner."));
        Assert.Equal(ctxA.MembershipId, assigned.OwnerMembershipId);
        Assert.Contains(assigned.History, e => e.EventType == "OwnerChanged");
        FailCode(await accounts.AssignOwnerAsync(ctxA, a.AccountId, ctxA.MembershipId,
            "Same owner again."), "validation");

        // crm.write can set up verification/activation, but restriction/closure
        // needs crm.deactivate.
        var writer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgA, null,
            false, ["crm.write"], 1);
        Ok(await accounts.TransitionAsync(writer, a.AccountId, "PendingVerification", null));
        Ok(await accounts.SetVerificationAsync(writer, a.AccountId, "Verified",
            "Writer verified the clinic record."));
        Ok(await accounts.TransitionAsync(writer, a.AccountId, "Active", null));
        FailCode(await accounts.TransitionAsync(writer, a.AccountId, "Restricted",
            "No deactivate permission."), "forbidden");
        Assert.Equal("Active", Ok(await accounts.GetAsync(ctxA, a.AccountId)).Status);
    }
}
