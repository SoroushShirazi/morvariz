// Batch73 T5: true-overlap Task Complete concurrency proof (isolated Test DB).
// Mirrors TaskStartConcurrencyTests: two CompleteTaskAsync executions released
// through a Barrier(2) with separate scopes. Exactly one wins; the loser fails
// closed via the active-task guard or the RowVersion path. No product code
// touched. Synthetic fixtures only.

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
public sealed class TaskCompleteConcurrencyTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ITestOutputHelper _output;

    public TaskCompleteConcurrencyTests(ITestOutputHelper output)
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

    private static async Task<Guid> CreateOpenTaskAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, "Complete Race Clinic", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, "CRCE-1", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Race complete task", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        return task.Value.TaskId;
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
        Assert.Contains("Only active tasks can complete", detail);
        path = "guard";
        return detail;
    }

    [Fact]
    public async Task Concurrent_Task_Complete_Allows_Exactly_One_Winner()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "compowner1", "compowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Complete Race Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var taskId = await CreateOpenTaskAsync(root, ctx);

        using var barrier = new Barrier(2);
        async Task<string> Attempt()
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CompleteTaskAsync(ctx, taskId, "race completion note");
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code + "|" + outcome.Error.Message;
        }

        var attempts = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
        Assert.Equal(1, attempts.Count(a => a == "ok"));
        var loser = Assert.Single(attempts.Where(a => a != "ok"));
        var detail = ClassifyLoser(loser, out var path);
        _output.WriteLine($"loser-path={path} detail={detail}");

        using var verify = root.CreateScope();
        var row = await verify.ServiceProvider.GetRequiredService<OperationsDbContext>()
            .ProductionTasks.IgnoreQueryFilters().SingleAsync(t => t.TaskId == taskId);
        Assert.Equal(ProductionTaskStatus.Completed, row.Status);
    }
}
