// 503 incident (2026-10-20): a browser navigation aborts in-flight SQL; the old handler
// reported that as 503 `dependency-unavailable` and then threw while writing the error onto
// the dead response. These tests pin the classification rules and the idempotent audit sink.

using DentalLab.Application.Audit;
using DentalLab.Infrastructure.Audit;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class FailureHandlingTests : IClassFixture<TestDatabase>
{
    [Fact]
    public void OperationCanceled_Is_ClientCancelled_Never_An_Outage()
    {
        Assert.Equal(DatabaseFailureKind.ClientCancelled,
            DatabaseFailureClassifier.Classify(new OperationCanceledException(), requestAborted: false));
        Assert.Equal(DatabaseFailureKind.ClientCancelled,
            DatabaseFailureClassifier.Classify(new TaskCanceledException(), requestAborted: false));
    }

    [Fact]
    public void AbortedRequest_Wins_Over_Any_Exception_Shape()
    {
        // The browser is gone: whatever surfaced is not an outage we can report.
        Assert.Equal(DatabaseFailureKind.ClientCancelled,
            DatabaseFailureClassifier.Classify(new InvalidOperationException("boom"), requestAborted: true));
    }

    [Fact]
    public void Unique_And_ForeignKey_Violations_Are_Conflicts_Not_Outages()
    {
        Assert.Equal(DatabaseFailureKind.Conflict, DatabaseFailureClassifier.ClassifySqlNumber(2601));
        Assert.Equal(DatabaseFailureKind.Conflict, DatabaseFailureClassifier.ClassifySqlNumber(2627));
        Assert.Equal(DatabaseFailureKind.Conflict, DatabaseFailureClassifier.ClassifySqlNumber(547));
        Assert.Equal(DatabaseFailureKind.Conflict, DatabaseFailureClassifier.ClassifySqlNumber(1205));
    }

    [Fact]
    public void Genuine_Connectivity_Failures_Are_DependencyUnavailable()
    {
        Assert.Equal(DatabaseFailureKind.DependencyUnavailable, DatabaseFailureClassifier.ClassifySqlNumber(-1));
        Assert.Equal(DatabaseFailureKind.DependencyUnavailable, DatabaseFailureClassifier.ClassifySqlNumber(40613));
        Assert.Equal(DatabaseFailureKind.DependencyUnavailable, DatabaseFailureClassifier.ClassifySqlNumber(40501));
    }

    [Fact]
    public void Unmapped_Sql_Numbers_Stay_Unknown_So_Bugs_Are_500_Not_503()
    {
        Assert.Equal(DatabaseFailureKind.Unknown, DatabaseFailureClassifier.ClassifySqlNumber(50000));
        Assert.Equal(DatabaseFailureKind.Unknown, DatabaseFailureClassifier.ClassifySqlNumber(208));
    }

    [Fact]
    public void Timeouts_Are_DependencyUnavailable()
    {
        Assert.Equal(DatabaseFailureKind.DependencyUnavailable,
            DatabaseFailureClassifier.Classify(new TimeoutException(), requestAborted: false));
    }

    [Fact]
    public void Unknown_Exceptions_Stay_Unknown_So_They_Never_Become_503()
    {
        Assert.Equal(DatabaseFailureKind.Unknown,
            DatabaseFailureClassifier.Classify(new InvalidOperationException("bug"), requestAborted: false));
        Assert.Equal(DatabaseFailureKind.Unknown,
            DatabaseFailureClassifier.Classify(null, requestAborted: false));
    }

    [Fact]
    public async Task Audit_Sink_Is_Idempotent_For_Duplicate_EventIds()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var orgId = Guid.NewGuid();
        var @event = AuditRecorded.Create(orgId, "membership", "actor", "case.created",
            "case", Guid.NewGuid().ToString(), "success", "duplicate-delivery probe");

        // Two deliveries of the SAME event (the race the unique index must absorb).
        for (var i = 0; i < 2; i++)
        {
            using var scope = root.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<AuditLogHandler>();
            await handler.HandleAsync(@event, CancellationToken.None);
        }

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var count = await db.AuditEvents.IgnoreQueryFilters()
                .CountAsync(a => a.EventId == @event.EventId);
            Assert.Equal(1, count);
        }
    }
}
