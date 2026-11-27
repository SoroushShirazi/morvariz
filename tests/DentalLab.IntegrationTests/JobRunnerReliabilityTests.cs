// INITIATIVE 4: JobRunner reliability — leased claims, reclaim, dead-letter, shutdown.
// Pins: concurrent workers never double-run a job; crashed leases are reclaimed;
// poison dead-letters after N without killing the batch; shutdown stops between jobs.

using DentalLab.Application.Queue;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class JobRunnerReliabilityTests : IClassFixture<TestDatabase>
{
    private static async Task<Guid> EnqueueAsync(IServiceProvider root, string jobType, string key)
    {
        using var scope = root.CreateScope();
        using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(Guid.NewGuid());
        var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
        var result = await queue.EnqueueAsync(new JobRequest(jobType, "{}", Guid.NewGuid(), key));
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<JobQueueItem> ReadJobAsync(IServiceProvider root, Guid jobId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        return await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
    }

    private static async Task ForceDueAsync(IServiceProvider root, Guid jobId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Parallel_batches_claim_each_job_once()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        await EnqueueAsync(root, "test.ping", "parallel-1");
        await EnqueueAsync(root, "test.ping", "parallel-2");
        await EnqueueAsync(root, "test.ping", "parallel-3");

        var runner = root.GetRequiredService<JobRunner>();
        // Eight workers race the same due set, as in a multi-instance rollout.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => runner.RunDueBatchAsync(CancellationToken.None)));

        Assert.Equal(3, options.Probe.Get("job:ping"));
        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        Assert.Equal(3, await db.JobQueueItems.IgnoreQueryFilters().CountAsync(j => j.State == JobState.Done));
    }

    [Fact]
    public async Task Expired_lease_is_reclaimed_after_simulated_crash()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var jobId = await EnqueueAsync(root, "test.ping", "crash-1");

        // Simulate a worker that claimed the job then died: Running row with
        // a stale lease and no heartbeat.
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
            row.State = JobState.Running;
            row.LockedBy = "runner-dead-beef";
            row.LockedUntilUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
            row.StartedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        var runner = root.GetRequiredService<JobRunner>();
        Assert.Equal(1, await runner.RunDueBatchAsync(CancellationToken.None));

        var reclaimed = await ReadJobAsync(root, jobId);
        Assert.Equal(JobState.Done, reclaimed.State);
        Assert.Equal(1, reclaimed.Attempts); // the crashed attempt counts against the budget
        Assert.NotEqual("runner-dead-beef", reclaimed.LockedBy);
        Assert.Null(reclaimed.LockedUntilUtc);
        Assert.Equal(1, options.Probe.Get("job:ping"));
    }

    [Fact]
    public async Task Live_lease_is_never_stolen()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var jobId = await EnqueueAsync(root, "test.ping", "live-lease-1");

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
            row.State = JobState.Running;
            row.LockedBy = "runner-live-other";
            row.LockedUntilUtc = DateTimeOffset.UtcNow.AddMinutes(5);
            await db.SaveChangesAsync();
        }

        var runner = root.GetRequiredService<JobRunner>();
        Assert.Equal(0, await runner.RunDueBatchAsync(CancellationToken.None));

        var untouched = await ReadJobAsync(root, jobId);
        Assert.Equal(JobState.Running, untouched.State);
        Assert.Equal("runner-live-other", untouched.LockedBy);
        Assert.Equal(0, options.Probe.Get("job:ping"));
    }

    [Fact]
    public async Task Poison_job_dead_letters_after_N_without_killing_batch()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { JobMaxAttempts = 3 };
        using var root = TestServices.Build(options);
        var poisonId = await EnqueueAsync(root, "test.always-fail", "poison-1");
        var healthyId = await EnqueueAsync(root, "test.ping", "healthy-1");

        var runner = root.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None); // attempt 1 fails, ping succeeds
        await ForceDueAsync(root, poisonId);
        await runner.RunDueBatchAsync(CancellationToken.None); // attempt 2 fails
        await ForceDueAsync(root, poisonId);
        await runner.RunDueBatchAsync(CancellationToken.None); // attempt 3 -> dead-letter

        var poison = await ReadJobAsync(root, poisonId);
        Assert.Equal(JobState.DeadLetter, poison.State);
        Assert.Equal(3, poison.Attempts);
        Assert.Equal(3, options.Probe.Get("job:fail")); // executed exactly N times

        var healthy = await ReadJobAsync(root, healthyId);
        Assert.Equal(JobState.Done, healthy.State); // the batch survived the poison job
        Assert.Equal(1, options.Probe.Get("job:ping"));
    }

    [Fact]
    public async Task Cancelled_token_stops_batch_before_any_claim()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var jobId = await EnqueueAsync(root, "test.ping", "shutdown-1");

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => root.GetRequiredService<JobRunner>().RunDueBatchAsync(cts.Token));

        var row = await ReadJobAsync(root, jobId);
        Assert.Equal(JobState.Queued, row.State); // shutdown never claims work
        Assert.Null(row.LockedBy);
        Assert.Equal(0, options.Probe.Get("job:ping"));
    }

    [Fact]
    public void Retry_delay_is_exponential_capped_and_jittered()
    {
        // Attempt n waits ~5*2^n seconds, capped at MaxDelayMinutes*60, ±20% jitter.
        for (var i = 0; i < 50; i++)
        {
            var d1 = JobRunner.ComputeRetryDelay(1, 15);
            Assert.InRange(d1.TotalSeconds, 8.0, 12.0);
        }
        for (var i = 0; i < 50; i++)
        {
            var capped = JobRunner.ComputeRetryDelay(10, 15);
            Assert.InRange(capped.TotalSeconds, 15 * 60 * 0.8, 15 * 60 * 1.2);
        }
        Assert.True(JobRunner.ComputeRetryDelay(1, 15) < JobRunner.ComputeRetryDelay(3, 15));
    }

    [Fact]
    public void Dispatch_planner_round_robins_by_job_type()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid(); var d = Guid.NewGuid();
        var plan = JobDispatchPlanner.InterleaveByJobType([
            (a, "flood"), (b, "flood"), (c, "rare"), (d, "flood"),
        ]);
        // Within-type order preserved, every type represented early.
        Assert.Equal([a, c, b, d], plan);
    }
}
