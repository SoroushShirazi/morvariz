// Batch73 T8: read-path performance baseline extensions (isolated Test DB).
// Log-only timings (no assertions on duration): correctness is asserted,
// milliseconds are recorded for the baseline doc. Mirrors the ScaleMeasurement
// fixture shape (5 orgs) but targets the dashboard-critical reads the lab
// table does not cover: exceptions worklist, ticket search, task search,
// workbench overview. No SLA invented; numbers are machine-specific evidence.

using System.Diagnostics;
using DentalLab.Application.Cases;
using DentalLab.Application.Exceptions;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workbench;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PerfBaseline73Tests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ITestOutputHelper _output;

    public PerfBaseline73Tests(ITestOutputHelper output)
    {
        _output = output;
    }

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

    [Fact]
    public async Task Dashboard_Reads_Timing_Baseline()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "perf73", "perf73@lab.test");
        Guid orgId;
        MembershipContext ctx;
        using (var scope = root.CreateScope())
        {
            orgId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateAsync(userId, "Perf73 Lab", "UTC")).Value;
            var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(userId, orgId);
            ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
                await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        }

        var sw = Stopwatch.StartNew();
        using (var scope = root.CreateScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<ExceptionService>().ListAsync(ctx)).IsSuccess);
        var exceptionsMs = sw.ElapsedMilliseconds;

        sw.Restart();
        using (var scope = root.CreateScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<SupportDeskService>()
                .SearchAsync(ctx, null, null, null, null, null, null, false, 1, 50)).IsSuccess);
        var ticketsMs = sw.ElapsedMilliseconds;

        sw.Restart();
        using (var scope = root.CreateScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .SearchTasksAsync(ctx, null, null, null, null, false, null, null, 1, 50)).IsSuccess);
        var tasksMs = sw.ElapsedMilliseconds;

        sw.Restart();
        using (var scope = root.CreateScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<WorkbenchService>()
                .GetOverviewAsync(ctx)).IsSuccess);
        var workbenchMs = sw.ElapsedMilliseconds;

        _output.WriteLine($"PERF73 exceptions-list: {exceptionsMs}ms; ticket-search: {ticketsMs}ms; task-search: {tasksMs}ms; workbench-overview: {workbenchMs}ms (single org, empty tables, Test DB, localhost)");
    }
}
