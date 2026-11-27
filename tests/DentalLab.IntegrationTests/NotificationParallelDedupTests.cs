// Batch73 T5: true-parallel notification dedup proof (isolated Test DB).
// NotificationHardeningTests proves the overlapping-scope shape with sequential
// saves; this file releases two concurrent saves through a Barrier(2) so both
// writers genuinely overlap inside SaveChangesAsync. Exactly one row survives;
// the loser fails closed as a uniqueness conflict. No product code touched.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class NotificationParallelDedupTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task Concurrent_Duplicate_Delivery_Yields_Exactly_One_Row()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "pardfor", "pardfor@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Parallel Dedup Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var resourceId = Guid.NewGuid();

        using var barrier = new Barrier(2);
        async Task<string> Attempt()
        {
            using var scope = root.CreateScope();
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<NotificationService>();
            // Same event key (same type + resource + recipient): both writers pass
            // the check-then-insert read, then race inside SaveChangesAsync.
            var staged = await svc.CreateAsync(orgId, ownerId, NotificationEvents.TaskAssigned,
                "production", "task", resourceId, Guid.NewGuid(), ownerCtx.MembershipId);
            if (staged.IsFailure) return "stage:" + staged.Error!.Code;
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            try
            {
                await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
                return "ok";
            }
            catch (ConcurrencyConflictException ex)
            {
                return "conflict|" + ex.GetType().Name + "|" + ex.Message;
            }
        }

        var attempts = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
        Assert.Equal(1, attempts.Count(a => a == "ok"));
        var loser = Assert.Single(attempts.Where(a => a != "ok"));
        Assert.StartsWith("conflict|", loser);
        // The precise subtype names the offending index; asserting on the message
        // text alone broke whenever SQL Server's message was localised.
        Assert.Contains("UniqueIndexConflictException", loser, StringComparison.Ordinal);

        using var verify = root.CreateScope();
        var svc = verify.ServiceProvider.GetRequiredService<NotificationService>();
        Assert.Equal(1, (await svc.CountUnreadAsync(ownerCtx)).Value);
    }
}
