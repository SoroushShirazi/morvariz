// M04 service-level acceptance: lifecycle, SoD, IDOR-at-service, revocation, audit, races.
// Every test starts from a reset database. HTTP particle behavior is covered in M04ApiTests.

using System.IdentityModel.Tokens.Jwt;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M04IdentityTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestOptions Options, TestMailBox Mail) New()
    {
        var options = new TestOptions();
        var root = TestServices.Build(options);
        return (root, options, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        // Mirror the endpoint: registration triggers a confirmation send (captured by TestMailBox).
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        var token = mail.GetToken("confirm", email);
        Assert.True((await auth.ConfirmEmailAsync(created.Value, token)).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
        var result = await orgs.CreateAsync(userId, name, "UTC");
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

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FullCycle_Register_Confirm_Login_Tokens()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var userId = await SignupAsync(root, mail, "owner1", "owner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lab One");

        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var login = await auth.LoginAsync("owner1", Pw, orgId);
        Assert.True(login.IsSuccess);
        Assert.NotNull(login.Value.Tokens);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(login.Value.Tokens!.AccessToken);
        Assert.Equal(orgId.ToString(), jwt.Claims.First(c => c.Type == "org").Value);
        Assert.Equal("0", jwt.Claims.First(c => c.Type == "mv").Value);
        Assert.Contains(jwt.Claims.Where(c => c.Type == "perm").Select(c => c.Value), p => p == "users.manage");
    }

    [Fact]
    public async Task Login_Failures_Do_Not_Enumerate_And_Are_Audited()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        await SignupAsync(root, mail, "u2", "u2@lab.test");

        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var unknown = await auth.LoginAsync("nobody@lab.test", "whatever123A", null);
        var wrongPw = await auth.LoginAsync("u2", "WrongPass123!", null);
        FailCode(unknown, "authentication.failed");
        FailCode(wrongPw, "authentication.failed");

        await RunRelayAsync(root);
        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var failures = await db.AuditEvents.IgnoreQueryFilters()
            .CountAsync(a => a.Action == "auth.login" && a.Outcome == "failure");
        Assert.True(failures >= 2);
    }

    [Fact]
    public async Task Invitation_Accept_Flow_Grants_Roles()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner3", "owner3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Three");
        var ctx = await CtxAsync(root, ownerId, orgId);

        Guid memberRole;
        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var all = await roles.ListAsync(ctx);
            memberRole = all.Value.Single(r => r.Name == "Member").RoleId;
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctx, "tech@lab.test", [memberRole])).IsSuccess);
        }

        var token = mail.GetToken("invite", "tech@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var accepted = await ms.AcceptAsync(token, "tech1", Pw);
            Assert.True(accepted.IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var login = await auth.LoginAsync("tech1", Pw, orgId);
            Assert.True(login.IsSuccess);
        }
    }

    [Fact]
    public async Task Invitation_Expiry_And_Double_Accept_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner4", "owner4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Four");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctx, "gone@lab.test", [])).IsSuccess);
        }
        // Expire directly (white-box arrange for time travel).
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.Invitations.IgnoreQueryFilters().SingleAsync(i => i.Email == "gone@lab.test");
            row.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var token = mail.GetToken("invite", "gone@lab.test");
            Assert.True((await ms.AcceptAsync(token, "gone1", Pw)).IsFailure);
        }

        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctx, "twice@lab.test", [])).IsSuccess);
        }
        var twiceToken = mail.GetToken("invite", "twice@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.AcceptAsync(twiceToken, "twice1", Pw)).IsSuccess);
            var second = await ms.AcceptAsync(twiceToken, "twice2", Pw);
            Assert.True(second.IsFailure);
        }
    }

    [Fact]
    public async Task Parallel_Accept_Race_Yields_Single_Membership()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner5", "owner5@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Five");
        var ctx = await CtxAsync(root, ownerId, orgId);
        using (var scope = root.CreateScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<MembershipService>()
                .InviteAsync(ctx, "race@lab.test", [])).IsSuccess);
        var token = mail.GetToken("invite", "race@lab.test");

        async Task<bool> Attempt(string user)
        {
            using var scope = root.CreateScope();
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            return (await ms.AcceptAsync(token, user, Pw)).IsSuccess;
        }
        var results = await Task.WhenAll(Enumerable.Range(1, 4).Select(i => Attempt("race" + i)));
        Assert.Equal(1, results.Count(r => r));

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var count = await db.Memberships.IgnoreQueryFilters()
            .CountAsync(m => m.OrgId == orgId && m.Status == Domain.Identity.MembershipStatus.Active);
        Assert.Equal(2, count); // owner + exactly one racer
    }

    [Fact]
    public async Task Suspend_Kills_Tokens_And_Refresh()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner6", "owner6@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Six");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        var adminId = await SignupAsync(root, mail, "admin6", "admin6@lab.test");
        Guid adminMembership;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            var adminRole = (await roles.ListAsync(ownerCtx)).Value.Single(r => r.Name == "Administrator").RoleId;
            Assert.True((await ms.InviteAsync(ownerCtx, "admin6@lab.test", [adminRole])).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var accepted = await ms.AcceptAsync(mail.GetToken("invite", "admin6@lab.test"), "admin6x", Pw);
            Assert.True(accepted.IsSuccess);
            adminMembership = accepted.Value;
        }
        // NOTE: the invitation went to admin6@lab.test, whose account already exists, so Accept
        // binds the membership to that account (the userName parameter applies to new accounts only).
        string refresh;
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var login = await auth.LoginAsync("admin6", Pw, orgId);
            Assert.True(login.IsSuccess);
            refresh = login.Value.Tokens!.RefreshToken;
        }
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.SuspendAsync(ownerCtx, adminMembership, "policy violation")).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var retry = await auth.RefreshAsync(refresh);
            Assert.True(retry.IsFailure);
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.Memberships.IgnoreQueryFilters().SingleAsync(m => m.MembershipId == adminMembership);
            Assert.Equal(Domain.Identity.MembershipStatus.Suspended, row.Status);
            Assert.Equal(1, row.TokenVersion);
        }
        _ = adminId;
    }

    [Fact]
    public async Task Owner_Protection_And_Transfer()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner7", "owner7@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Seven");

        Guid adminMembership;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ownerCtx = await CtxAsync(root, ownerId, orgId);
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            var adminRole = (await roles.ListAsync(ownerCtx)).Value.Single(r => r.Name == "Administrator").RoleId;
            Assert.True((await ms.InviteAsync(ownerCtx, "admin7@lab.test", [adminRole])).IsSuccess);
            var accepted = await ms.AcceptAsync(mail.GetToken("invite", "admin7@lab.test"), "admin7", Pw);
            adminMembership = accepted.Value;

            // Self-remove is forbidden even for the owner.
            var ownerCtx2 = await CtxAsync(root, ownerId, orgId);
            var ownerMembership = (await ms.ListMembersAsync(ownerCtx2)).Value
                .Single(m => m.UserId == ownerId).MembershipId;
            FailCode(await ms.RemoveAsync(ownerCtx2, ownerMembership, "leaving"), "forbidden");

            // Admin cannot remove the owner: transfer first.
            var adminCtx = await CtxAsync(root, (await sp.GetRequiredService<IUserAccounts>()
                .FindByNameAsync("admin7"))!.UserId, orgId);
            FailCode(await ms.RemoveAsync(adminCtx, ownerMembership, "coup"), "conflict");

            // Transfer then works; a STALE ex-owner context must fail (rebuild proves freshness matters).
            var orgs = sp.GetRequiredService<OrganizationService>();
            Assert.True((await orgs.TransferOwnershipAsync(ownerCtx2, adminMembership)).IsSuccess);
            var staleCtx = await CtxAsync(root, ownerId, orgId);
            FailCode(await orgs.TransferOwnershipAsync(staleCtx, adminMembership), "forbidden");
        }
    }

    [Fact]
    public async Task Escalation_Blocked_Unknown_Permissions_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner8", "owner8@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Eight");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        Guid memberId;
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ownerCtx, "plain@lab.test", [])).IsSuccess);
            memberId = (await ms.AcceptAsync(mail.GetToken("invite", "plain@lab.test"), "plain8", Pw)).Value;
        }
        var memberCtx = await CtxAsync(root,
            (await root.CreateScope().ServiceProvider.GetRequiredService<IUserAccounts>().FindByNameAsync("plain8"))!.UserId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            // Plain member cannot touch roles at all.
            FailCode(await ms.SetRolesAsync(memberCtx, memberId, []), "forbidden");
            // Unknown permission strings never enter the catalog.
            FailCode(await roles.CreateAsync(ownerCtx, "Power", ["bogus.perm"]), "validation");
            // Admin cannot grant what they do not hold (Administrator lacks cases.*).
            var adminId = await SignupAsync(root, mail, "admin8", "admin8@lab.test");
            using (var s2 = root.CreateScope())
            {
                var sp2 = s2.ServiceProvider;
                var ms2 = sp2.GetRequiredService<MembershipService>();
                var adminRole = (await sp2.GetRequiredService<RoleService>().ListAsync(ownerCtx))
                    .Value.Single(r => r.Name == "Administrator").RoleId;
                Assert.True((await ms2.InviteAsync(ownerCtx, "admin8@lab.test", [adminRole])).IsSuccess);
                Assert.True((await ms2.AcceptAsync(mail.GetToken("invite", "admin8@lab.test"), "admin8x", Pw)).IsSuccess);
            }
            var adminCtx2 = await CtxAsync(root, adminId, orgId);
            var caseRole = await sp.GetRequiredService<RoleService>().CreateAsync(ownerCtx, "Cases", ["cases.read"]);
            Assert.True(caseRole.IsSuccess);
            FailCode(await sp.GetRequiredService<MembershipService>().SetRolesAsync(adminCtx2, memberId, [caseRole.Value]), "forbidden");
            // Owner bypass works and is audited.
            Assert.True((await sp.GetRequiredService<MembershipService>().SetRolesAsync(ownerCtx, memberId, [caseRole.Value])).IsSuccess);
        }
    }

    [Fact]
    public async Task Uniqueness_Rules_Hold()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner9", "owner9@lab.test");
        await CreateOrgAsync(root, ownerId, "Lab Nine");
        var ctx = await CtxAsync(root, ownerId, (await OrgIdOf(root, ownerId)));

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var orgs = sp.GetRequiredService<OrganizationService>();
            FailCode(await orgs.CreateAsync(ownerId, "Lab Nine", "UTC"), "conflict");
            var auth = sp.GetRequiredService<AuthService>();
            FailCode(await auth.RegisterAsync("other", "owner9@lab.test", Pw), "conflict");
            var roles = sp.GetRequiredService<RoleService>();
            FailCode(await roles.CreateAsync(ctx, "Member", []), "conflict");
            var ms = sp.GetRequiredService<MembershipService>();
            FailCode(await ms.InviteAsync(ctx, "owner9@lab.test", []), "conflict");
        }
    }

    [Fact]
    public async Task Refresh_Rotation_And_Reuse_Detection()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var userId = await SignupAsync(root, mail, "owner10", "owner10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lab Ten");

        string first, second;
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var login = await auth.LoginAsync("owner10", Pw, orgId);
            first = login.Value.Tokens!.RefreshToken;
            var rotated = await auth.RefreshWithReuseDetectionAsync(first);
            Assert.True(rotated.IsSuccess);
            second = rotated.Value.RefreshToken;
        }
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            Assert.True((await auth.RefreshWithReuseDetectionAsync(first)).IsFailure); // reuse → family dead
            Assert.True((await auth.RefreshWithReuseDetectionAsync(second)).IsFailure); // even the new one
        }
    }

    [Fact]
    public async Task Unconfirmed_Login_Fails_Then_Confirm_Allows_Login()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        Guid userId;
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var created = await auth.RegisterAsync("pending1", "pending1@lab.test", Pw);
            Assert.True(created.IsSuccess);
            userId = created.Value;
            // Correct password but pending confirmation: an actionable error instead of
            // a dead end. Safe to reveal — the caller already proved the password.
            var early = await auth.LoginAsync("pending1", Pw, null);
            FailCode(early, "email-not-confirmed");
            // A WRONG password for the same unconfirmed account stays identical to any
            // other bad credential, so the confirmation state never leaks without it.
            FailCode(await auth.LoginAsync("pending1", "WrongPass123!", null), "authentication.failed");
            FailCode(await auth.LoginAsync("nobody@lab.test", Pw, null), "authentication.failed");
        }
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            await auth.RequestEmailConfirmationAsync("pending1@lab.test",
                (id, token) => mail.SendEmailConfirmAsync("pending1@lab.test", id, token));
            Assert.True((await auth.ConfirmEmailAsync(userId, mail.GetToken("confirm", "pending1@lab.test"))).IsSuccess);
            var login = await auth.LoginAsync("pending1", Pw, null);
            Assert.True(login.IsSuccess);
            Assert.NotNull(login.Value.Tokens);
            // Wrong password and unknown identity stay indistinguishable.
            FailCode(await auth.LoginAsync("pending1", "WrongPass123!", null), "authentication.failed");
            FailCode(await auth.LoginAsync("nobody@lab.test", Pw, null), "authentication.failed");
        }
    }

    [Fact]
    public async Task Unconfirmed_Retries_Do_Not_Lock_Account()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        Guid userId;
        using (var scope = root.CreateScope())
        {
            // Register only: request the confirmation send but do NOT redeem it yet.
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var created = await auth.RegisterAsync("nolock", "nolock@lab.test", Pw);
            Assert.True(created.IsSuccess);
            userId = created.Value;
            await auth.RequestEmailConfirmationAsync("nolock@lab.test",
                (id, token) => mail.SendEmailConfirmAsync("nolock@lab.test", id, token));
        }
        // Six pre-confirmation attempts (the normal register→retry path) burn no strikes.
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            for (var i = 0; i < 6; i++)
                FailCode(await auth.LoginAsync("nolock", Pw, null), "email-not-confirmed");
        }
        // Confirming afterwards unlocks sign-in immediately — no 10-minute trap.
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            Assert.True((await auth.ConfirmEmailAsync(userId, mail.GetToken("confirm", "nolock@lab.test"))).IsSuccess);
            var login = await auth.LoginAsync("nolock", Pw, null);
            Assert.True(login.IsSuccess);
        }
    }

    [Fact]
    public async Task Confirmed_Wrong_Passwords_Still_Lock_Account()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        // SignupAsync already confirms the account — no second confirmation round-trip.
        await SignupAsync(root, mail, "lockme", "lockme@lab.test");
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            for (var i = 0; i < 5; i++)
                FailCode(await auth.LoginAsync("lockme", "WrongPass123!", null), "authentication.failed");
            // Correct password is now rejected while locked — the lockout code names
            // the wait and the reset path instead of blaming the password.
            FailCode(await auth.LoginAsync("lockme", Pw, null), "authentication.locked");
        }
    }

    [Fact]
    public async Task Logout_Revokes_Refresh_Token()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var userId = await SignupAsync(root, mail, "owner12", "owner12@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lab Twelve");

        string refresh;
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            refresh = (await auth.LoginAsync("owner12", Pw, orgId)).Value.Tokens!.RefreshToken;
        }
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            Assert.True((await auth.LogoutAsync(refresh)).IsSuccess);
            // Idempotent: second call also succeeds.
            Assert.True((await auth.LogoutAsync(refresh)).IsSuccess);
            Assert.True((await auth.RefreshAsync(refresh)).IsFailure);
        }
    }

    [Fact]
    public async Task Audit_Trail_Covers_Governance_Actions()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner11", "owner11@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Eleven");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctx, "audit@lab.test", [])).IsSuccess);
            Assert.True((await ms.AcceptAsync(mail.GetToken("invite", "audit@lab.test"), "audit11", Pw)).IsSuccess);
            var memberId = (await ms.ListMembersAsync(ctx)).Value.Single(m => m.UserName == "audit11").MembershipId;
            Assert.True((await ms.SuspendAsync(ctx, memberId, "test")).IsSuccess);
        }
        await RunRelayAsync(root);

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var actions = await db.AuditEvents.IgnoreQueryFilters()
            .Where(a => a.TenantId == orgId)
            .Select(a => a.Action).ToListAsync();
        Assert.Contains("invitation.created", actions);
        Assert.Contains("invitation.accepted", actions);
        Assert.Contains("membership.suspended", actions);
        var suspend = await db.AuditEvents.IgnoreQueryFilters()
            .FirstAsync(a => a.Action == "membership.suspended");
        Assert.Equal(ctx.MembershipId.ToString(), suspend.ActorId);
        Assert.Equal("test", suspend.Reason);
    }

    [Fact]
    public async Task Branch_Lifecycle_With_Scope_Guard()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        var ownerId = await SignupAsync(root, mail, "owner12", "owner12@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Lab Twelve");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var orgs = sp.GetRequiredService<OrganizationService>();
            var ms = sp.GetRequiredService<MembershipService>();
            var branch = await orgs.CreateBranchAsync(ctx, "North");
            Assert.True(branch.IsSuccess);
            FailCode(await orgs.CreateBranchAsync(ctx, "North"), "conflict");

            var memberId = (await ms.ListMembersAsync(ctx)).Value.Single(m => m.UserId == ownerId).MembershipId;
            Assert.True((await ms.SetBranchAsync(ctx, memberId, branch.Value)).IsSuccess);
            FailCode(await orgs.DeactivateBranchAsync(ctx, branch.Value), "conflict");

            Assert.True((await ms.SetBranchAsync(ctx, memberId, null)).IsSuccess);
            Assert.True((await orgs.DeactivateBranchAsync(ctx, branch.Value)).IsSuccess);
        }
    }

    [Fact]
    public async Task Password_Reset_And_Change_Flows()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _, mail) = New();
        await SignupAsync(root, mail, "owner13", "owner13@lab.test");

        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            await auth.RequestPasswordResetAsync("owner13@lab.test",
                (email, token) => mail.SendResetAsync(email, Guid.Empty, token));
            var token = mail.GetToken("reset", "owner13@lab.test");
            Assert.True((await auth.ConfirmPasswordResetAsync(
                "owner13@lab.test", token, "weak")).IsFailure);
            // Single-attempt tokens burn on redemption (even when the new password is rejected):
            // the client requests a fresh link instead of replaying the old one.
            await auth.RequestPasswordResetAsync("owner13@lab.test",
                (email, fresh) => mail.SendResetAsync(email, Guid.Empty, fresh));
            var freshToken = mail.GetToken("reset", "owner13@lab.test");
            var strong = await auth.ConfirmPasswordResetAsync(
                "owner13@lab.test", freshToken, "NewStr0ngPass!");
            Assert.True(strong.IsSuccess, strong.Error?.Message ?? strong.Error?.Code);
            Assert.True((await auth.LoginAsync("owner13", Pw, null)).IsFailure);
            var relogin = await auth.LoginAsync("owner13", "NewStr0ngPass!", null);
            Assert.True(relogin.IsSuccess);
        }
    }

    private static void FailCode<T>(Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error?.Code);
    }

    private static void FailCode(Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error?.Code);
    }

    private static async Task<Guid> OrgIdOf(ServiceProvider root, Guid userId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        return (await ms.ListActiveByUserAsync(userId)).Single().OrgId;
    }
}
