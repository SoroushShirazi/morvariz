// Batch92: governance acceptance — scope, sources, risks, changes, controls,
// incidents, privacy, retention, data requests, reviews, evidence, isolation.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Governance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class GovernanceRecordsTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task Scope_Declaration_Is_Explicit_Never_Inferred()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner1", "gvowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ScopeService>();
        var empty = Ok(await svc.GetAsync(ctx, default));
        Assert.Equal("Unassessed", empty.LegalManufacturerStatus);
        var declared = Ok(await svc.DeclareAsync(ctx, "DE", "FR", "Berlin", "UnderReview", "lawyer review pending", default));
        Assert.Equal("UnderReview", declared.LegalManufacturerStatus);
        Assert.Equal(ctx.MembershipId, declared.ReviewedByMembershipId);
    }

    [Fact]
    public async Task Sources_Record_Only_Https_With_RequiresReview()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner2", "gvowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RegulatorySourceService>();
        FailCode(await svc.RecordAsync(ctx, "MDR", "not-a-url", "EU", null, "EU", "Custom devices", "scope", "Unassessed", null, null, default), "validation");
        var rec = Ok(await svc.RecordAsync(ctx, "MDR overview", "https://commission.europa.eu/law/law-topic/data-protection_en",
            "European Commission", null, "EU", "Data protection principles", "lab scope", "Unassessed", null, null, default));
        Assert.Equal("RequiresReview", rec.VerificationStatus);
    }

    [Fact]
    public async Task Risk_Lifecycle_Has_No_Scores()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner3", "gvowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var risks = scope.ServiceProvider.GetRequiredService<RiskService>();
        var risk = Ok(await risks.CreateAsync(ctx, "R-1", "Mill failure", "Milling machine may fail during a job", "Equipment", default));
        Assert.Equal("Open", risk.Status);
        var mitigated = Ok(await risks.SetStatusAsync(ctx, risk.RiskId, "Mitigated", "spare spindle on site", "residual downtime possible", default));
        Assert.Equal("Mitigated", mitigated.Status);
        var list = Ok(await risks.ListAsync(ctx, "Mitigated", default));
        Assert.Single(list);
    }

    [Fact]
    public async Task Change_Verified_Requires_Evidence()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner4", "gvowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var changes = scope.ServiceProvider.GetRequiredService<ChangeService>();
        var ch = Ok(await changes.CreateAsync(ctx, "C-1", "Procedure", "Update polishing SOP", "audit finding", default));
        FailCode(await changes.TransitionAsync(ctx, ch.ChangeId, "Verified", null, null, default), "validation");
        var verified = Ok(await changes.TransitionAsync(ctx, ch.ChangeId, "Verified", "approved", "re-ran 3 cases, margins ok", default));
        Assert.Equal("Verified", verified.Status);
    }

    [Fact]
    public async Task Incident_Confirmed_Requires_Resolution()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner5", "gvowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sec = scope.ServiceProvider.GetRequiredService<SecurityService>();
        var inc = Ok(await sec.ReportIncidentAsync(ctx, "INC-1", "Phishing", "mailbox", default));
        Assert.Equal("Observation", inc.Status);
        FailCode(await sec.SetIncidentStatusAsync(ctx, inc.IncidentId, "Confirmed", null, default), "validation");
        var confirmed = Ok(await sec.SetIncidentStatusAsync(ctx, inc.IncidentId, "Confirmed", "contained, rotated creds", default));
        Assert.Equal("Confirmed", confirmed.Status);
        var ctl = Ok(await sec.RecordControlAsync(ctx, "Authentication", "Enforce MFA", "TOTP required for all members", " Butler log 2026-11", default));
        Assert.NotEqual(Guid.Empty, ctl.ControlId);
    }

    [Fact]
    public async Task Privacy_Retention_And_Requests_Are_Configured_Not_Invented()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner6", "gvowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var priv = scope.ServiceProvider.GetRequiredService<PrivacyService>();
        var item = Ok(await priv.RecordItemAsync(ctx, "PatientRef", "Cases", "Order tracking", "org", "lab staff", "cases.Cases", false, default));
        Assert.False(item.Sensitive);
        var policy = Ok(await priv.SetPolicyAsync(ctx, "cases.Cases", "7 years per policy v3", false, default));
        Assert.False(policy.LegalHold);
        var req = Ok(await priv.IntakeRequestAsync(ctx, "Access", "my data", default));
        Assert.Equal("Received", req.Status);
        Assert.False(req.IdentityVerified);
    }

    [Fact]
    public async Task Evidence_Dashboard_Uses_Labels_Not_Scores()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "gvowner7", "gvowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "GV Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var ev = scope.ServiceProvider.GetRequiredService<EvidenceService>();
        var rows = Ok(await ev.GetAsync(ctx, default));
        Assert.All(rows, r => Assert.DoesNotContain("score", r.Label, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(rows, r => r.Key == "risks");
    }

    [Fact]
    public async Task CrossOrg_Governance_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "gvowner8a", "gvowner8a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "GV Lab 8a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "gvowner8b", "gvowner8b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "GV Lab 8b");
        var c2 = await CtxAsync(root, u2, o2);

        using var scope = root.CreateScope();
        var risks = scope.ServiceProvider.GetRequiredService<RiskService>();
        var risk = Ok(await risks.CreateAsync(c1, "R-X", "Title here", "Description long enough", "Privacy", default));
        FailCode(await risks.SetStatusAsync(c2, risk.RiskId, "Accepted", null, null, default), "not-found");
        var sec = scope.ServiceProvider.GetRequiredService<SecurityService>();
        FailCode(await sec.SetIncidentStatusAsync(c2, Guid.NewGuid(), "Resolved", "x", default), "not-found");
    }
}
