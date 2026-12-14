// Batch64 test-only: true-overlap Task Start concurrency proof (isolated Test DB).
// Sequential guard coverage lives in ProductionTests.Concurrent_Start_Of_Started_Task_Conflicts;
// this file releases two StartTaskAsync calls concurrently through an explicit Barrier(2)
// with separate request scopes, mirroring the proven Finance/Inventory WhenAll shape.
// No product code touched. Synthetic fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskStartConcurrencyTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ITestOutputHelper _output;

    public TaskStartConcurrencyTests(ITestOutputHelper output)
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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Race Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"RCE-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateOpenTaskAsync(ServiceProvider root, MembershipContext ctx, Guid caseId, string suffix)
    {
        using var scope = root.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput($"Race task {suffix}", null, ctx.MembershipId, null));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Open", created.Value.Status);
        return created.Value.TaskId;
    }

    private static async Task<ProductionTask> LoadTaskAsync(ServiceProvider root, Guid taskId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        return await db.ProductionTasks.IgnoreQueryFilters().SingleAsync(t => t.TaskId == taskId);
    }

    private static string ClassifyLoser(string codeAndMessage, out string path)
    {
        Assert.StartsWith("conflict|", codeAndMessage);
        var detail = codeAndMessage["conflict|".Length..];
        if (detail.Contains("changed concurrently"))
        {
            path = "rowversion";
            return detail;
        }
        Assert.Contains("Only open tasks can start", detail);
        path = "guard";
        return detail;
    }

    [Fact]
    public async Task Concurrent_Task_Start_Allows_Exactly_One_Winner()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "raceowner1", "raceowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Race Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "w");
        var taskId = await CreateOpenTaskAsync(root, ctx, caseId, "w");

        using var barrier = new Barrier(2);
        async Task<string> Attempt()
        {
            // Both racers are released by the barrier before either touches the service,
            // so the two StartTaskAsync executions genuinely overlap.
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .StartTaskAsync(ctx, taskId);
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code + "|" + outcome.Error.Message;
        }

        var attempts = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
        Assert.Equal(1, attempts.Count(a => a == "ok"));
        var loser = Assert.Single(attempts.Where(a => a != "ok"));
        var detail = ClassifyLoser(loser, out var path);
        _output.WriteLine($"loser-path={path} detail={detail}");

        var row = await LoadTaskAsync(root, taskId);
        Assert.Equal(ProductionTaskStatus.InProgress, row.Status);
        Assert.NotNull(row.StartedAtUtc);
    }

    [Fact]
    public async Task Concurrent_Task_Start_Repeated_Races_Stay_Exactly_One_Wins()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "raceowner2", "raceowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Race Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "r");

        var guardPath = 0;
        var versionPath = 0;
        for (var i = 0; i < 10; i++)
        {
            // Each race needs a fresh Open task: the first race consumes it.
            var taskId = await CreateOpenTaskAsync(root, ctx, caseId, $"r{i}");
            using var barrier = new Barrier(2);
            async Task<string> Attempt()
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                using var scope = root.CreateScope();
                var outcome = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                    .StartTaskAsync(ctx, taskId);
                return outcome.IsSuccess ? "ok" : outcome.Error!.Code + "|" + outcome.Error.Message;
            }

            var attempts = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
            Assert.Equal(1, attempts.Count(a => a == "ok"));
            var loser = Assert.Single(attempts.Where(a => a != "ok"));
            ClassifyLoser(loser, out var path);
            if (path == "rowversion") versionPath++; else guardPath++;

            var row = await LoadTaskAsync(root, taskId);
            Assert.Equal(ProductionTaskStatus.InProgress, row.Status);
        }

        _output.WriteLine($"races=10 guard-path={guardPath} rowversion-path={versionPath}");
        Assert.Equal(10, guardPath + versionPath);
    }
}
