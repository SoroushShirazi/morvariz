// Batch73 T6: multi-instance worker safety proof (isolated Test DB).
// The relay/runner use RowVersion claims + Detach/skip on lost races; these
// tests prove two overlapping instances dispatch/execute exactly once each.
// No product code touched. Synthetic fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Outbox;
using DentalLab.Application.Queue;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkerConcurrencyTests : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Dual_Relays_Dispatch_The_Same_Event_Exactly_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        var @event = PingEvent.Create(tenant, "dual-relay");
        using (var scope = root.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(tenant);
            var writer = scope.ServiceProvider.GetRequiredService<IOutboxWriter>();
            var enqueued = await writer.EnqueueAsync(@event);
            Assert.True(enqueued.IsSuccess);
        }

        var relayA = root.GetRequiredService<OutboxRelay>();
        var relayB = root.GetRequiredService<OutboxRelay>();
        var results = await Task.WhenAll(
            Task.Run(() => relayA.DispatchDueBatchAsync(CancellationToken.None)),
            Task.Run(() => relayB.DispatchDueBatchAsync(CancellationToken.None)));

        // Exactly one OWNER: the loser either saw no pending row or lost the
        // RowVersion race and skipped without counting.
        Assert.Equal(1, results[0] + results[1]);
        // At-least-once EXECUTION is the documented contract (relay header):
        // both racers may invoke the handler; consumer idempotency (proven by
        // Audit_Sink_Is_Idempotent_For_Duplicate_EventIds) absorbs duplicates.
        var executions = options.Probe.Get("ping:" + @event.EventId.ToString("N"));
        Assert.True(executions >= 1);

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var row = await db.OutboxMessages.IgnoreQueryFilters().SingleAsync();
        Assert.NotNull(row.DispatchedAtUtc);
        Assert.False(row.IsDeadLetter);
    }

    [Fact]
    public async Task Dual_Runners_Claim_The_Same_Job_Exactly_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        using (var scope = root.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(tenant);
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            var enqueued = await queue.EnqueueAsync(new JobRequest("test.ping", "{}", tenant, "dual-run"));
            Assert.True(enqueued.IsSuccess);
        }

        var runnerA = root.GetRequiredService<JobRunner>();
        var runnerB = root.GetRequiredService<JobRunner>();
        var results = await Task.WhenAll(
            Task.Run(() => runnerA.RunDueBatchAsync(CancellationToken.None)),
            Task.Run(() => runnerB.RunDueBatchAsync(CancellationToken.None)));

        // Exactly one execution: the loser fails the Running claim and runs nothing.
        Assert.Equal(1, results[0] + results[1]);
        Assert.Equal(1, options.Probe.Get("job:ping"));

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(JobState.Done, row.State);
    }

    [Fact]
    public async Task Failed_Payment_Leaves_No_Orphan_Outbox_Or_Payment_Rows()
    {
        // Transactional boundary: a rejected business write must not leave an
        // outbox event (or a payment row) behind. Audit is written on success
        // paths only, so the message count stays at zero here.
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var created = await auth.RegisterAsync("paytx", "paytx@lab.test", "Str0ngPassw0rd!");
            Assert.True(created.IsSuccess);
            await auth.RequestEmailConfirmationAsync("paytx@lab.test",
                (id, token) => mail.SendEmailConfirmAsync("paytx@lab.test", id, token));
            Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", "paytx@lab.test"))).IsSuccess);
            var orgId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateAsync(created.Value, "PayTx Lab", "UTC")).Value;
            var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(created.Value, orgId);
            var ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
                await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);

            var clinic = await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "PayTx Clinic", null, null, null, null, null, true, null);
            var item = await scope.ServiceProvider.GetRequiredService<CatalogService>()
                .CreateItemAsync(ctx, "PTX-1", "Crown", "Crown", "unit", 10m, "USD", null);
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var kase = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            Assert.True((await cases.SubmitAsync(ctx, kase.Value.CaseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ctx, kase.Value.CaseId)).IsSuccess);
            var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
            var inv = await fin.CreateInvoiceAsync(ctx, kase.Value.CaseId, null, 0m);
            Assert.True(inv.IsSuccess, inv.Error?.ToString());

            // Over-balance payment is rejected before any write. Fixture setup
            // itself audits its own successful mutations, so the assertion is
            // delta-based: the failed payment must add nothing.
            var before = await scope.ServiceProvider.GetRequiredService<OperationsDbContext>()
                .OutboxMessages.IgnoreQueryFilters().CountAsync();
            var bad = await fin.RecordPaymentAsync(ctx, inv.Value.Details.InvoiceId, 999999m, null, null, "paytx-key-1");
            Assert.True(bad.IsFailure);
            var after = await scope.ServiceProvider.GetRequiredService<OperationsDbContext>()
                .OutboxMessages.IgnoreQueryFilters().CountAsync();
            Assert.Equal(before, after);
        }

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
        Assert.Equal(0, await db.Payments.IgnoreQueryFilters().CountAsync());
    }
}
