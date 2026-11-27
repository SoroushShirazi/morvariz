// M136: migration governance (P2-4). Proves the migration chain stays additive,
// ordered, and model-faithful: empty-DB apply, snapshot/model parity, required
// hardening indexes present with exact key columns, and no cross-schema FKs
// (ADR-0008). Real SQL Server, no mocks.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Integration;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class MigrationGovernanceTests : IClassFixture<TestDatabase>
{
    private sealed class NameRow
    {
        public string Value { get; set; } = string.Empty;
    }

    private sealed class FkRow
    {
        public string Value { get; set; } = string.Empty;
    }

    [Fact]
    public async Task Migrations_apply_in_order_on_empty_database()
    {
        var builder = new SqlConnectionStringBuilder(TestServices.TestConnectionString);
        var scratch = "MigGov" + Guid.NewGuid().ToString("N")[..8];
        var masterBuilder = new SqlConnectionStringBuilder(TestServices.TestConnectionString)
        {
            InitialCatalog = "master"
        };

        await using (var master = new SqlConnection(masterBuilder.ConnectionString))
        {
            await master.OpenAsync();
            await using var create = master.CreateCommand();
            create.CommandText = $"CREATE DATABASE [{scratch}]; "
                + $"ALTER DATABASE [{scratch}] SET COMPATIBILITY_LEVEL = 150;";
            await create.ExecuteNonQueryAsync();
        }

        try
        {
            builder.InitialCatalog = scratch;
            var options = new DbContextOptionsBuilder<OperationsDbContext>()
                .UseSqlServer(builder.ConnectionString, sql => sql.UseCompatibilityLevel(150))
                .Options;
            await using var db = new OperationsDbContext(options, new AsyncLocalTenantScope());
            await db.Database.MigrateAsync();

            var defined = db.Database.GetMigrations().ToList();
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();

            // Full chain applied, in dependency order, nothing pending.
            Assert.Equal(
                defined.OrderBy(m => m, StringComparer.Ordinal),
                applied.OrderBy(m => m, StringComparer.Ordinal));
            Assert.Equal(applied.OrderBy(m => m, StringComparer.Ordinal), applied);
            Assert.Contains(applied, m => m.Contains("M136_IndexHardening", StringComparison.Ordinal));
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await using var master = new SqlConnection(masterBuilder.ConnectionString);
            await master.OpenAsync();
            await using var drop = master.CreateCommand();
            drop.CommandText = $"ALTER DATABASE [{scratch}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
                + $"DROP DATABASE [{scratch}];";
            await drop.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public void Model_snapshot_matches_current_model()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var differ = db.GetService<IMigrationsModelDiffer>();
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot;
        Assert.NotNull(snapshot);
        // Mirror EF10 Migrator.HasPendingModelChanges: the raw snapshot model
        // is unfinalized, so runtime-initialize it first; compare against the
        // design-time model (NOT db.Model: the read-optimized runtime model
        // drops the configuration the differ needs).
        var initializer = db.GetService<IModelRuntimeInitializer>();
        var snapshotRuntime = initializer.Initialize(snapshot.Model);
        var designTimeModel = db.GetService<IDesignTimeModel>().Model;
        Assert.False(differ.HasDifferences(
            snapshotRuntime.GetRelationalModel(),
            designTimeModel.GetRelationalModel()));
    }

    [Fact]
    public async Task Applied_migrations_follow_declared_order()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var defined = db.Database.GetMigrations().ToList();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Equal(
            defined.OrderBy(m => m, StringComparer.Ordinal),
            applied.OrderBy(m => m, StringComparer.Ordinal));
        Assert.Equal(applied.OrderBy(m => m, StringComparer.Ordinal), applied);
    }

    [Fact]
    public void Hardening_indexes_exist_in_model()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var tasks = db.Model.FindEntityType(typeof(ProductionTask));
        Assert.NotNull(tasks);
        Assert.Contains(tasks.GetIndexes(),
            ix => ix.GetDatabaseName() == "IX_ProductionTask_Org_Case_Status");
        Assert.DoesNotContain(tasks.GetIndexes(),
            ix => ix.GetDatabaseName() == "IX_ProductionTask_Org_Case");

        var deliveries = db.Model.FindEntityType(typeof(WebhookDelivery));
        Assert.NotNull(deliveries);
        Assert.Contains(deliveries.GetIndexes(),
            ix => ix.GetDatabaseName() == "IX_WebhookDelivery_Status_NextAttempt");
    }

    [Fact]
    public async Task Hardening_indexes_exist_in_database_with_expected_key_columns()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());

        var taskCols = await db.Database.SqlQueryRaw<NameRow>(
            @"SELECT STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS Value
               FROM sys.indexes i
               JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
               JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
               WHERE i.name = 'IX_ProductionTask_Org_Case_Status' AND ic.is_included_column = 0")
            .SingleAsync();
        Assert.Equal("OrgId,CaseId,Status", taskCols.Value);

        var deliveryCols = await db.Database.SqlQueryRaw<NameRow>(
            @"SELECT STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS Value
               FROM sys.indexes i
               JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
               JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
               WHERE i.name = 'IX_WebhookDelivery_Status_NextAttempt' AND ic.is_included_column = 0")
            .SingleAsync();
        Assert.Equal("Status,NextAttemptUtc,CreatedAtUtc", deliveryCols.Value);

        var retired = await db.Database.SqlQueryRaw<NameRow>(
            "SELECT name AS Value FROM sys.indexes WHERE name = 'IX_ProductionTask_Org_Case'")
            .ToListAsync();
        Assert.Empty(retired);
    }

    [Fact]
    public async Task No_cross_schema_foreign_keys()
    {
        // ADR-0008: modules share one DbContext but never declare cross-schema
        // FKs; links across schemas are Guid references checked by services.
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var offenders = await db.Database.SqlQueryRaw<FkRow>(
            @"SELECT fk.name AS Value
               FROM sys.foreign_keys fk
               JOIN sys.tables pt ON pt.object_id = fk.parent_object_id
               JOIN sys.schemas ps ON ps.schema_id = pt.schema_id
               JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
               JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
               WHERE ps.name <> rs.name")
            .ToListAsync();
        Assert.Empty(offenders);
    }
}
