// G31 service-level acceptance: time-off requests (leave/sick) with human
// approval. Draft → Submitted → Approved/Rejected, Cancel from Draft/Submitted.
// Self-service or users.manage; reviewers need users.manage and can never
// decide their own request (SoD); overlapping active ranges rejected; foreign
// or unknown ids are blind 404s; every transition is audited.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class LeaveTests : IClassFixture<TestDatabase>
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

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<MembershipContext> JoinAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string suffix, bool admin)
    {
        Guid roleId = Guid.Empty;
        if (admin)
        {
            using var scope = root.CreateScope();
            var roles = scope.ServiceProvider.GetRequiredService<IRoleStore>();
            roleId = (await roles.ListByOrgAsync(ownerCtx.OrgId)).Single(r => r.Name == "Administrator").RoleId;
        }
        var userId = await SignupAsync(root, mail, $"leave-{suffix}", $"leave-{suffix}@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var email = $"leave-{suffix}@lab.test";
            Assert.True((await ms.InviteAsync(ownerCtx, email, admin ? [roleId] : [])).IsSuccess);
            Assert.True((await ms.AcceptAsync(mail.GetToken("invite", email), $"leave-{suffix}", Pw)).IsSuccess);
        }
        return await CtxAsync(root, userId, ownerCtx.OrgId);
    }

    private static DateOnly D(int day) => new(2026, 11, day);

    [Fact]
    public async Task Leave_Flow_Submit_Approve_With_SoD_And_Overlap_Guard()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "leaveowner", "leaveowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Leave Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var memberCtx = await JoinAsync(root, mail, ctx, "member", admin: false);

        LeaveService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<LeaveService>();

        using (var scope = root.CreateScope())
        {
            // Validation first: unknown kind, inverted range.
            FailCode(await Svc(scope).CreateAsync(memberCtx, "Holiday", D(2), D(3), null), "validation");
            FailCode(await Svc(scope).CreateAsync(memberCtx, "Leave", D(5), D(3), null), "validation");

            // Draft → Submitted → Approved, days counted inclusively.
            var draft = Ok(await Svc(scope).CreateAsync(memberCtx, "Leave", D(2), D(4), "Family trip"));
            Assert.Equal("Draft", draft.Status);
            Assert.Equal(3, draft.Days);
            Assert.False(draft.CanReview);
            var submitted = Ok(await Svc(scope).SubmitAsync(memberCtx, draft.RequestId));
            Assert.Equal("Submitted", submitted.Status);
            var approved = Ok(await Svc(scope).ApproveAsync(ctx, draft.RequestId, "Enjoy"));
            Assert.Equal("Approved", approved.Status);
            Assert.Equal("Enjoy", approved.ReviewNote);

            // Overlapping an approved range is a conflict, even as sick leave.
            FailCode(await Svc(scope).CreateAsync(memberCtx, "Sick", D(3), D(6), null), "conflict");
            // Adjacent ranges are fine.
            var next = Ok(await Svc(scope).CreateAsync(memberCtx, "Sick", D(5), D(6), "Flu"));
            // Still draft: approving fails, cancelling works.
            FailCode(await Svc(scope).ApproveAsync(ctx, next.RequestId, null), "conflict");
            Ok(await Svc(scope).CancelAsync(memberCtx, next.RequestId));

            // Self-approval is rejected even for the owner (SoD).
            var own = Ok(await Svc(scope).CreateAsync(ctx, "Leave", D(10), D(11), "Rest"));
            Ok(await Svc(scope).SubmitAsync(ctx, own.RequestId));
            FailCode(await Svc(scope).ApproveAsync(ctx, own.RequestId, null), "conflict");

            // Plain members cannot review others' requests.
            var other = Ok(await Svc(scope).CreateAsync(memberCtx, "Leave", D(20), D(21), null));
            Ok(await Svc(scope).SubmitAsync(memberCtx, other.RequestId));
            var member2 = await JoinAsync(root, mail, ctx, "memberx", admin: false);
            FailCode(await Svc(scope).ApproveAsync(member2, other.RequestId, null), "forbidden");
        }

        // Every transition left an audit trail (drain the outbox relay first).
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "leave-request")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("leave.created", actions);
            Assert.Contains("leave.submitted", actions);
            Assert.Contains("leave.approved", actions);
            Assert.Contains("leave.cancelled", actions);
        }
    }

    [Fact]
    public async Task Leave_Access_Is_Scoped_With_Blind_Foreign()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "leaveowner2", "leaveowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Leave Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var memberCtx = await JoinAsync(root, mail, ctx, "m2", admin: false);
        var adminCtx = await JoinAsync(root, mail, ctx, "a2", admin: true);

        LeaveService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<LeaveService>();

        using (var scope = root.CreateScope())
        {
            var req = Ok(await Svc(scope).CreateAsync(memberCtx, "Leave", D(2), D(3), null));

            // Plain member sees only their own rows.
            Assert.Single(Ok(await Svc(scope).ListAsync(memberCtx)));
            // Manager sees the whole org.
            Assert.True(Ok(await Svc(scope).ListAsync(adminCtx)).Count >= 1);
            // Cross-member reads/writes without users.manage are forbidden...
            var member2 = await JoinAsync(root, mail, ctx, "m2b", admin: false);
            FailCode(await Svc(scope).SubmitAsync(member2, req.RequestId), "forbidden");
            // ...but the row id itself never leaks (submit on unknown id is 404 either way).
            FailCode(await Svc(scope).SubmitAsync(member2, Guid.NewGuid()), "not-found");

            // Reject requires a reason; approve-then-review-again is a conflict.
            Ok(await Svc(scope).SubmitAsync(memberCtx, req.RequestId));
            FailCode(await Svc(scope).RejectAsync(adminCtx, req.RequestId, "  "), "validation");
            Ok(await Svc(scope).RejectAsync(adminCtx, req.RequestId, "Short-staffed"));
            FailCode(await Svc(scope).ApproveAsync(adminCtx, req.RequestId, null), "conflict");
            FailCode(await Svc(scope).CancelAsync(memberCtx, req.RequestId), "conflict");
        }

        // Foreign org: blind 404 on every path.
        var userB = await SignupAsync(root, mail, "leaveowner2b", "leaveowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Leave Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            Assert.Empty(Ok(await Svc(scope).ListAsync(ctxB)));
            var anyId = Ok(await Svc(scope).CreateAsync(ctxB, "Sick", D(2), D(2), null)).RequestId;
            // ctxB's own row works; ctx cannot see it and vice versa.
            FailCode(await Svc(scope).SubmitAsync(ctx, anyId), "not-found");
            using var scope2 = root.CreateScope();
            var mine = Ok(await Svc(scope2).CreateAsync(ctx, "Leave", D(2), D(2), null));
            FailCode(await Svc(scope2).SubmitAsync(ctxB, mine.RequestId), "not-found");
        }
    }
}
