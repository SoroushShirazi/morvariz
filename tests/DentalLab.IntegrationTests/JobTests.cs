// M03: job mechanics (ADR-0011, INV-012): idempotent enqueue, once-only execution,
// retry-then-success, retry-then-dead-letter. No silent drops anywhere.

using DentalLab.Application.Queue;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class JobTests : IClassFixture<TestDatabase>
{
    private static async Task ForceDueAsync(IServiceProvider sp, Guid jobId)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Enqueue_is_idempotent_per_key()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var queue = sp.GetRequiredService<IJobQueue>();

        var first = await queue.EnqueueAsync(new JobRequest("test.ping", "{}", tenant, "key-1"));
        var second = await queue.EnqueueAsync(new JobRequest("test.ping", "{}", tenant, "key-1"));

        Assert.True(first.IsSuccess && second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
    }

    [Fact]
    public async Task Runner_executes_job_once_then_skips()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        Guid jobId;
        using (var scope = root.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(tenant);
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            jobId = (await queue.EnqueueAsync(new JobRequest("test.ping", "{}", tenant, "run-once"))).Value;
        }

        var runner = root.GetRequiredService<JobRunner>();
        Assert.Equal(1, await runner.RunDueBatchAsync(CancellationToken.None));
        Assert.Equal(1, options.Probe.Get("job:ping"));
        Assert.Equal(0, await runner.RunDueBatchAsync(CancellationToken.None));
        Assert.Equal(1, options.Probe.Get("job:ping"));

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        Assert.Equal(JobState.Done, row.State);
    }

    [Fact]
    public async Task Flaky_job_retries_then_succeeds()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        Guid jobId;
        using (var scope = root.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(tenant);
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            jobId = (await queue.EnqueueAsync(new JobRequest("test.flaky", "{}", tenant, "flaky-1"))).Value;
        }

        var runner = root.GetRequiredService<JobRunner>();
        Assert.Equal(0, await runner.RunDueBatchAsync(CancellationToken.None)); // attempt 1 fails
        Assert.Equal(1, options.Probe.Get("job:flaky"));

        await ForceDueAsync(root, jobId);
        Assert.Equal(1, await runner.RunDueBatchAsync(CancellationToken.None)); // attempt 2 succeeds
        Assert.Equal(2, options.Probe.Get("job:flaky"));

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        Assert.Equal(JobState.Done, row.State);
        Assert.Equal(1, row.Attempts);
    }

    [Fact]
    public async Task Always_failing_job_dead_letters_after_max_attempts()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { JobMaxAttempts = 2 };
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        Guid jobId;
        using (var scope = root.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<TestScope>().Begin(tenant);
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            jobId = (await queue.EnqueueAsync(new JobRequest("test.always-fail", "{}", tenant, "fail-1"))).Value;
        }

        var runner = root.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None);
        await ForceDueAsync(root, jobId);
        await runner.RunDueBatchAsync(CancellationToken.None);

        using var verify = root.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.JobQueueItems.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        Assert.Equal(JobState.DeadLetter, row.State);
        Assert.Equal(2, row.Attempts);
        Assert.Contains("boom", row.LastError);
    }
}
