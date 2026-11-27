// G12-S2 acceptance: skill-gated task assignment (REQ-ORG-05, REQ-WKF-04).
// Proves: required skill set at creation · unskilled create-assign rejected ·
// unskilled reassign/substitution rejected · skilled paths succeed · start is the
// last gate (revocation never auto-unassigns but blocks start) · set/clear needs
// tasks.update on non-terminal tasks · cross-org skill ids are blind 404s ·
// tasks without a requirement are unaffected. Fresh scope per arrange/act step.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskSkillGuardTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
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

    private static async Task<MembershipContext> InviteMemberAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string user, string email)
    {
        using (var scope = root.CreateScope())
        {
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
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Skill Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"SKL-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "S-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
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

    [Fact]
    public async Task Skill_Gates_Create_Reassign_And_Start()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "sklgowner", "sklgowner@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Skill Guard Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var plainCtx = await InviteMemberAsync(root, mail, ownerCtx, "sklgplain", "sklgplain@lab.test");
        var caseId = await CreateAcceptedCaseAsync(root, ownerCtx, "g1");

        Guid skillId;
        using (var scope = root.CreateScope())
        {
            var skills = scope.ServiceProvider.GetRequiredService<SkillService>();
            skillId = Need(await skills.CreateSkillAsync(ownerCtx, "Ceramic layering")).SkillId;
            Need(await skills.GrantSkillAsync(ownerCtx, ownerCtx.MembershipId, skillId, "advanced"));
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Unskilled create-assign is rejected; unassigned create with requirement succeeds.
            FailCode(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Layer porcelain", null, plainCtx.MembershipId, null, skillId)), "validation");
            var guarded = Need(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Layer porcelain", null, null, null, skillId)));
            Assert.Equal(skillId, guarded.RequiredSkillId);

            // Substitution to an unskilled member is rejected; skilled reassignment succeeds.
            FailCode(await svc.ReassignTaskAsync(ownerCtx, guarded.TaskId, plainCtx.MembershipId), "validation");
            var assigned = Need(await svc.ReassignTaskAsync(ownerCtx, guarded.TaskId, ownerCtx.MembershipId));
            Assert.Equal(ownerCtx.MembershipId, assigned.AssignedMembershipId);
            Need(await svc.StartTaskAsync(ownerCtx, assigned.TaskId));

            // Unknown skill ids are rejected at creation.
            FailCode(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Mystery work", null, null, null, Guid.NewGuid())), "not-found");
        }

        // Revocation never auto-unassigns, but start becomes the last gate.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var skills = scope.ServiceProvider.GetRequiredService<SkillService>();
            var second = Need(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Second layer", null, ownerCtx.MembershipId, null, skillId)));
            Need(await skills.RevokeSkillAsync(ownerCtx, ownerCtx.MembershipId, skillId));
            // The standing assignment is untouched (no automation)...
            var reread = Need(await svc.SearchTasksAsync(ownerCtx, caseId, null, null, null, page: 1, pageSize: 50));
            Assert.Equal(ownerCtx.MembershipId,
                reread.Items.Single(t => t.TaskId == second.TaskId).AssignedMembershipId);
            // ...but substitution and start now reject the unskilled member.
            FailCode(await svc.ReassignTaskAsync(ownerCtx, second.TaskId, ownerCtx.MembershipId), "validation");
            FailCode(await svc.StartTaskAsync(ownerCtx, second.TaskId), "validation");
        }

        // Tasks without a requirement are unaffected.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var open = Need(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Unguarded polish", null, plainCtx.MembershipId, null)));
            Assert.Null(open.RequiredSkillId);
            Need(await svc.StartTaskAsync(ownerCtx, open.TaskId));
        }
    }

    [Fact]
    public async Task Required_Skill_Set_Clear_Terminal_And_Cross_Org()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "sklsowner", "sklsowner@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Skill Set Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var plainCtx = await InviteMemberAsync(root, mail, ownerCtx, "sklsplain", "sklsplain@lab.test");
        var caseId = await CreateAcceptedCaseAsync(root, ownerCtx, "s1");

        var otherOwner = await SignupAsync(root, mail, "sklsother", "sklsother@lab.test");
        var otherOrg = await CreateOrgAsync(root, otherOwner, "Skill Other Lab");
        var otherCtx = await CtxAsync(root, otherOwner, otherOrg);
        Guid foreignSkill;
        using (var scope = root.CreateScope())
        {
            foreignSkill = Need(await scope.ServiceProvider.GetRequiredService<SkillService>()
                .CreateSkillAsync(otherCtx, "Foreign skill")).SkillId;
        }

        Guid skillId, taskId;
        using (var scope = root.CreateScope())
        {
            var skills = scope.ServiceProvider.GetRequiredService<SkillService>();
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            skillId = Need(await skills.CreateSkillAsync(ownerCtx, "CAD design")).SkillId;
            taskId = Need(await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Design coping", null, plainCtx.MembershipId, null))).TaskId;

            // Setting a requirement the current assignee lacks is rejected.
            FailCode(await svc.SetRequiredSkillAsync(ownerCtx, taskId, skillId), "validation");
            // Unknown and foreign skill ids are blind 404s.
            FailCode(await svc.SetRequiredSkillAsync(ownerCtx, taskId, Guid.NewGuid()), "not-found");
            FailCode(await svc.SetRequiredSkillAsync(ownerCtx, taskId, foreignSkill), "not-found");
            // Grant, then set succeeds; clear restores unguarded assignment.
            Need(await skills.GrantSkillAsync(ownerCtx, plainCtx.MembershipId, skillId, null));
            Assert.Equal(skillId, Need(await svc.SetRequiredSkillAsync(ownerCtx, taskId, skillId)).RequiredSkillId);
            Assert.Null(Need(await svc.SetRequiredSkillAsync(ownerCtx, taskId, null)).RequiredSkillId);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Terminal tasks cannot change requirements.
            Need(await svc.StartTaskAsync(ownerCtx, taskId));
            Need(await svc.CompleteTaskAsync(ownerCtx, taskId, "Done properly"));
            FailCode(await svc.SetRequiredSkillAsync(ownerCtx, taskId, skillId), "conflict");
            // Without tasks.update the endpoint is forbidden, not validated.
            FailCode(await svc.SetRequiredSkillAsync(plainCtx, taskId, null), "forbidden");
            // Foreign tasks stay blind.
            FailCode(await svc.SetRequiredSkillAsync(otherCtx, taskId, foreignSkill), "not-found");
        }
    }
}
