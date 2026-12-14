// Phase 67: dashboard case-flow aggregation over immutable history events.
// Service-level acceptance: per-day submitted/completed buckets (UTC days),
// bounded windows, validation, tenant isolation. No API involved.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseFlowTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task CaseFlow_Requires_Cases_Read()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "flownoperm", "flownoperm@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Flow NoPerm");
        var ctx = new MembershipContext(userId, Guid.NewGuid(), orgId, null, false,
            new List<string>(), 1);
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var outcome = await svc.CaseFlowAsync(ctx, 7);
        Assert.True(outcome.IsFailure);
        Assert.Equal("forbidden", outcome.Error!.Code);
    }

    [Fact]
    public async Task CaseFlow_Buckets_Submitted_Per_Utc_Day_With_Window_And_Isolation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "flowowner", "flowowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Flow Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var catalog = sp.GetRequiredService<CatalogService>();
            var svc = sp.GetRequiredService<CaseService>();
            var clinic = await crm.CreateClinicAsync(ctx, "Flow Clinic", null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess);
            var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, "Dr Flow", null, null, null);
            Assert.True(dentist.IsSuccess);
            var item = await catalog.CreateItemAsync(ctx, "FLOW-1", "Flow Crown", "Crown", "unit", 50m, "USD", null);
            Assert.True(item.IsSuccess);
            var created = await svc.CreateAsync(ctx, clinic.Value, dentist.Value, "FLOW-1", "Normal", null, null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            caseId = created.Value.CaseId;
            Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var flow = await svc.CaseFlowAsync(ctx, 7);
            Assert.True(flow.IsSuccess, flow.Error?.ToString());
            Assert.Equal(7, flow.Value.Days.Count);
            Assert.Equal(7, flow.Value.WindowDays);
            Assert.Equal("utc-day", flow.Value.Basis);
            // Buckets ascend to today (UTC).
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            Assert.Equal(today, flow.Value.Days[^1].Date);
            Assert.Equal(today.AddDays(-6), flow.Value.Days[0].Date);
            Assert.Equal(1, flow.Value.Days.Sum(d => d.Submitted));
            Assert.Equal(0, flow.Value.Days.Sum(d => d.Completed));
            Assert.True(flow.Value.Days[^1].Submitted >= 1);

            // Out-of-range windows are rejected, not clamped.
            var zero = await svc.CaseFlowAsync(ctx, 0);
            Assert.True(zero.IsFailure);
            Assert.Equal("validation", zero.Error!.Code);
            var huge = await svc.CaseFlowAsync(ctx, 200);
            Assert.True(huge.IsFailure);
            Assert.Equal("validation", huge.Error!.Code);
        }

        // A second org sees none of the first org's flow (tenant isolation).
        var userB = await SignupAsync(root, mail, "flowother", "flowother@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Flow Other");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var other = await svc.CaseFlowAsync(ctxB, 7);
            Assert.True(other.IsSuccess);
            Assert.All(other.Value.Days, d => Assert.Equal(0, d.Submitted + d.Completed));
        }
    }
}
