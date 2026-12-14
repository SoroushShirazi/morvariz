// M03: EF + SQL Server 2019 proof (A1/A7 verification): real migrations, compat 150,
// rowversion concurrency, fail-closed tenant filter. All against the local 2019 instance.

using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EfMigrationTests : IClassFixture<TestDatabase>
{
    private static (Infrastructure.Persistence.OperationsDbContext Db, IDisposable Scope) NewScopedDb(Guid tenant)
    {
        var scope = new AsyncLocalTenantScope();
        var dispose = scope.BeginScope(tenant);
        return (TestServices.NewDbContext(scope), dispose);
    }

    [Fact]
    public async Task Migration_M03_Operations_is_applied()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, m => m.Contains("M03_Operations"));
    }

    [Fact]
    public async Task Test_database_runs_compatibility_level_150()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var level = await db.Database
            .SqlQueryRaw<byte>("SELECT compatibility_level AS Value FROM sys.databases WHERE name = DB_NAME()")
            .SingleAsync();
        Assert.Equal((byte)150, level);
    }

    [Fact]
    public async Task Concurrent_writes_conflict_via_rowversion()
    {
        await TestDatabaseSetup.ResetAsync();
        var tenant = Guid.NewGuid();
        var (db1, s1) = NewScopedDb(tenant);
        var (db2, s2) = NewScopedDb(tenant);
        using (s1) using (s2) using (db1) using (db2)
        {
            var job = new JobQueueItem
            {
                JobType = "test.ping", PayloadJson = "{}",
                TenantId = tenant, IdempotencyKey = Guid.NewGuid().ToString("N"),
                State = JobState.Queued, CreatedAtUtc = DateTimeOffset.UtcNow
            };
            db1.JobQueueItems.Add(job);
            await db1.SaveChangesAsync();

            var copy1 = await db1.JobQueueItems.SingleAsync(j => j.Id == job.Id);
            var copy2 = await db2.JobQueueItems.SingleAsync(j => j.Id == job.Id);
            copy1.LastError = "first wins";
            copy2.LastError = "second loses";
            await db1.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Tenant_filter_isolates_and_fails_closed()
    {
        await TestDatabaseSetup.ResetAsync();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using (var setup = TestServices.NewDbContext(new AsyncLocalTenantScope()))
        {
            setup.JobQueueItems.Add(new JobQueueItem
            {
                JobType = "t", PayloadJson = "{}", TenantId = tenantA,
                IdempotencyKey = "a1", State = JobState.Queued, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            setup.JobQueueItems.Add(new JobQueueItem
            {
                JobType = "t", PayloadJson = "{}", TenantId = tenantB,
                IdempotencyKey = "b1", State = JobState.Queued, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await setup.SaveChangesAsync();
        }

        // No scope -> fail closed: zero rows (INV-001), not an exception, not a leak.
        using (var db = TestServices.NewDbContext(new AsyncLocalTenantScope()))
            Assert.Empty(await db.JobQueueItems.ToListAsync());

        var (dbA, sA) = NewScopedDb(tenantA);
        using (sA) using (dbA)
        {
            var rows = await dbA.JobQueueItems.ToListAsync();
            Assert.Single(rows);
            Assert.Equal(tenantA, rows[0].TenantId);
        }
    }
}
