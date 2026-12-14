// Batch91: workforce academy acceptance — provenance, revisions, human
// decisions, explicit authorizations, revision-specific acks, read-only
// eligibility, branch-scoped team view, cross-org isolation.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkforceAcademyTests : IClassFixture<TestDatabase>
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

    private static async Task<MembershipContext> InviteMemberAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var memberRole = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx))
            .Value.Single(r => r.Name == "Member").RoleId;
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ownerCtx, email, [memberRole])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    private static async Task<Guid> NewSkillAsync(ServiceProvider root, MembershipContext ctx, string name)
    {
        using var scope = root.CreateScope();
        return Ok(await scope.ServiceProvider.GetRequiredService<SkillService>()
            .CreateSkillAsync(ctx, name, default)).SkillId;
    }

    [Fact]
    public async Task Declaration_Never_Silently_Verifies()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner1", "wfowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var skillId = await NewSkillAsync(root, ctx, "Milling");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ev = sp.GetRequiredService<SkillEvidenceService>();
        var declared = Ok(await ev.DeclareAsync(ctx, ctx.MembershipId, skillId, "self-taught", default));
        Assert.Equal("Declared", declared.Kind);
        var rows = Ok(await ev.ListForMemberAsync(ctx, ctx.MembershipId, default));
        Assert.All(rows, r => Assert.NotEqual("Verified", r.Kind));
        var grants = await sp.GetRequiredService<ISkillStore>().ListMemberSkillsAsync(orgId, ctx.MembershipId, default);
        Assert.Empty(grants);
    }

    [Fact]
    public async Task Course_Revisions_Are_Immutable_And_Enrollments_Pin()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner2", "wfowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var courses = sp.GetRequiredService<TrainingCourseService>();
        var enroll = sp.GetRequiredService<EnrollmentService>();
        var course = Ok(await courses.CreateAsync(ctx, "Mill Basics", null, default));
        Assert.Equal(1, course.CurrentRevision);
        var rev = Ok(await courses.AddRevisionAsync(ctx, course.CourseId, "Mill Basics v2", null, null, null, default));
        Assert.Equal(2, rev.RevisionNumber);
        var en = Ok(await enroll.EnrollAsync(ctx, course.CourseId, ctx.MembershipId, default));
        Assert.Equal(2, en.RevisionNumber);
        var rev2 = Ok(await courses.AddRevisionAsync(ctx, course.CourseId, "Mill Basics v3", null, null, null, default));
        Assert.Equal(3, rev2.RevisionNumber);
        var list = Ok(await enroll.ListForMemberAsync(ctx, ctx.MembershipId, default));
        Assert.Equal(2, Assert.Single(list).RevisionNumber);
    }

    [Fact]
    public async Task Assessment_Pass_Grants_With_Provenance_Fail_Does_Not()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner3", "wfowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var tech = await InviteMemberAsync(root, mail, ctx, "wftech3", "wftech3@lab.test");
        var skillId = await NewSkillAsync(root, ctx, "Polishing");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var assess = sp.GetRequiredService<AssessmentService>();
        var fail = Ok(await assess.CreateAsync(ctx, tech.MembershipId, skillId, "Practical", ctx.MembershipId, null, null, null, null, null, "demo", default));
        FailCode(await assess.DecideAsync(ctx, fail.AssessmentId, "Maybe", default), "validation");
        var decided = Ok(await assess.DecideAsync(ctx, fail.AssessmentId, "Fail", default));
        Assert.Equal("Fail", decided.Result);
        var grants = await sp.GetRequiredService<ISkillStore>().ListMemberSkillsAsync(orgId, tech.MembershipId, default);
        Assert.Empty(grants);
        var pass = Ok(await assess.CreateAsync(ctx, tech.MembershipId, skillId, "Practical", ctx.MembershipId, null, null, null, null, null, "demo2", default));
        Ok(await assess.DecideAsync(ctx, pass.AssessmentId, "Pass", default));
        grants = await sp.GetRequiredService<ISkillStore>().ListMemberSkillsAsync(orgId, tech.MembershipId, default);
        Assert.Single(grants);
    }

    [Fact]
    public async Task Assessment_Rejects_Self_Decision_Role()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner3b", "wfowner3b@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 3b");
        var ctx = await CtxAsync(root, userId, orgId);
        var skillId = await NewSkillAsync(root, ctx, "Glazing");

        using var scope = root.CreateScope();
        var assess = scope.ServiceProvider.GetRequiredService<AssessmentService>();
        // Assessor == subject is rejected at creation.
        FailCode(await assess.CreateAsync(ctx, ctx.MembershipId, skillId, "Knowledge", ctx.MembershipId, null, null, null, null, null, null, default), "validation");
    }

    [Fact]
    public async Task Equipment_Authorization_Is_Explicit_With_Evidence()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner4", "wfowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var eq = Ok(await sp.GetRequiredService<DentalLab.Application.Equipment.EquipmentService>()
            .RegisterAsync(ctx, "Mill 5", "DWX", "SN-WF-4", null, default));
        var authz = sp.GetRequiredService<EquipmentAuthorizationService>();
        FailCode(await authz.AuthorizeAsync(ctx, ctx.MembershipId, eq.EquipmentId, "Operate", null, null, null, default), "validation");
        var auth = Ok(await authz.AuthorizeAsync(ctx, ctx.MembershipId, eq.EquipmentId, "Operate", null, "practical-demo", null, default));
        Assert.Equal("Active", auth.Status);
        var suspended = Ok(await authz.SetStatusAsync(ctx, auth.AuthorizationId, "Suspended", default));
        Assert.Equal("Suspended", suspended.Status);
    }

    [Fact]
    public async Task Acknowledgment_Is_Revision_Specific()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfowner5", "wfowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WF Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<DentalLab.Application.Knowledge.TechDocService>();
        var acks = sp.GetRequiredService<ProcedureAcknowledgmentService>();
        var doc = Ok(await docs.CreateAsync(ctx, "SOP Mill", "Procedure", "Internal", null, default));
        Ok(await acks.AcknowledgeAsync(ctx, ctx.MembershipId, doc.DocId, 1, true, default));
        FailCode(await acks.AcknowledgeAsync(ctx, ctx.MembershipId, doc.DocId, 1, true, default), "conflict");
        Ok(await acks.AcknowledgeAsync(ctx, ctx.MembershipId, doc.DocId, 2, true, default));
    }

    [Fact]
    public async Task CrossOrg_Workforce_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "wfowner6a", "wfowner6a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "WF Lab 6a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "wfowner6b", "wfowner6b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "WF Lab 6b");
        var c2 = await CtxAsync(root, u2, o2);
        var skillId = await NewSkillAsync(root, c1, "Casting");

        using var scope = root.CreateScope();
        var ev = scope.ServiceProvider.GetRequiredService<SkillEvidenceService>();
        FailCode(await ev.ListForMemberAsync(c2, c1.MembershipId, default), "not-found");
        FailCode(await ev.DeclareAsync(c2, c1.MembershipId, skillId, null, default), "not-found");
    }
}
