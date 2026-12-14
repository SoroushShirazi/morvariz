// Batch D tenant-isolation negatives: organization B cannot read, modify,
// enumerate, or link through organization A's clinic graph. Every probe uses
// real persisted records; blind 404s leak nothing (no existence oracle via
// counts, related entities, or alternate endpoints).

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ClinicIsolationTests : IClassFixture<TestDatabase>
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

    private static T Need<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Need(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private sealed record Seed(Guid ClinicId, Guid DentistId, Guid ItemId, Guid CaseId);

    private static async Task<Seed> SeedAAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicId = Need(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, "Isolation Clinic A", "Ava", "ava@clinic.test",
                null, null, null, true, "Phone"));
        var dentistId = Need(await sp.GetRequiredService<CrmService>()
            .CreateDentistAsync(ctx, clinicId, "Dr. Ava", null, null, null));
        var itemId = Need(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, "ISO-A1", "Crown", "Crown", "unit", 10m, "USD", null));
        Need(await sp.GetRequiredService<PricingService>()
            .SetClinicOverrideAsync(ctx, clinicId, itemId, 9m, null));
        var caseId = Need(await sp.GetRequiredService<CaseService>()
            .CreateAsync(ctx, clinicId, dentistId, "ISO-A-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(itemId, "11", "A2", null, 1, null)])).CaseId;
        return new Seed(clinicId, dentistId, itemId, caseId);
    }

    [Fact]
    public async Task Clinic_Graph_Is_Blind_Across_Organizations()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "isoa", "isoa@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Iso Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var seed = await SeedAAsync(root, ctxA);

        var userB = await SignupAsync(root, mail, "isob", "isob@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Iso Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        T Svc<T>() where T : notnull
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<T>();
        }

        // Reads: detail, dentists, dentist, overrides, statement, onboarding.
        FailCode(await Svc<CrmService>().GetClinicAsync(ctxB, seed.ClinicId), "not-found");
        FailCode(await Svc<CrmService>().ListDentistsAsync(ctxB, seed.ClinicId, true), "not-found");
        FailCode(await Svc<CrmService>().GetDentistAsync(ctxB, seed.DentistId), "not-found");
        FailCode(await Svc<PricingService>().ListClinicOverridesAsync(ctxB, seed.ClinicId), "not-found");
        FailCode(await Svc<FinanceService>().StatementAsync(ctxB, seed.ClinicId), "not-found");
        FailCode(await Svc<ClinicOnboardingService>().ProgressAsync(ctxB, seed.ClinicId), "not-found");

        // Writes: update, deactivate/reactivate, dentist create, override set.
        FailCode(await Svc<CrmService>().UpdateClinicAsync(ctxB, seed.ClinicId, "Hijacked",
            null, null, null, null, null, true, null), "not-found");
        FailCode(await Svc<CrmService>().DeactivateClinicAsync(ctxB, seed.ClinicId, "hostile"), "not-found");
        FailCode(await Svc<CrmService>().ReactivateClinicAsync(ctxB, seed.ClinicId), "not-found");
        FailCode(await Svc<CrmService>().CreateDentistAsync(ctxB, seed.ClinicId, "Dr. Mallory", null, null, null), "not-found");
        FailCode(await Svc<PricingService>().SetClinicOverrideAsync(ctxB, seed.ClinicId, seed.ItemId, 1m, null), "not-found");

        // Linking through: cases cannot be filed under a foreign clinic.
        FailCode(await Svc<CaseService>().CreateAsync(ctxB, seed.ClinicId, null, "ISO-X", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(seed.ItemId, "11", "A2", null, 1, null)]), "not-found");

        // Enumeration leaks nothing: search by A's exact name yields zero, not a hint.
        var found = Need(await Svc<CrmService>().SearchClinicsAsync(ctxB, "Isolation Clinic A", true, 1, 50));
        Assert.Empty(found);
        Assert.Equal(0, Need(await Svc<CrmService>().CountClinicsAsync(ctxB, "Isolation Clinic A", true)));

        // A's records are untouched by the hostile attempts.
        var intact = Need(await Svc<CrmService>().GetClinicAsync(ctxA, seed.ClinicId));
        Assert.Equal("Isolation Clinic A", intact.Name);
        Assert.True(intact.IsActive);
        Assert.Single(Need(await Svc<CrmService>().ListDentistsAsync(ctxA, seed.ClinicId, true)));
    }

    [Fact]
    public async Task Clinic_Paths_Require_Permissions_And_Known_Ids()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "isoa2", "isoa2@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Iso Lab A2");
        var ctxA = await CtxAsync(root, userA, orgA);
        var seed = await SeedAAsync(root, ctxA);

        T Svc<T>() where T : notnull
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<T>();
        }

        // Unknown ids are blind 404s, not errors that disclose scope.
        FailCode(await Svc<CrmService>().GetClinicAsync(ctxA, Guid.NewGuid()), "not-found");
        FailCode(await Svc<CrmService>().GetDentistAsync(ctxA, Guid.NewGuid()), "not-found");
        FailCode(await Svc<FinanceService>().StatementAsync(ctxA, Guid.NewGuid()), "not-found");

        // Permission gates hold without a usable fallback.
        var bare = ctxA with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await Svc<CrmService>().GetClinicAsync(bare, seed.ClinicId), "forbidden");
        FailCode(await Svc<CrmService>().SearchClinicsAsync(bare, null, true, 1, 50), "forbidden");
        FailCode(await Svc<CrmService>().UpdateClinicAsync(bare, seed.ClinicId, "X",
            null, null, null, null, null, true, null), "forbidden");
        FailCode(await Svc<PricingService>().ListClinicOverridesAsync(bare, seed.ClinicId), "forbidden");
        FailCode(await Svc<FinanceService>().StatementAsync(bare, seed.ClinicId), "forbidden");
    }
}
