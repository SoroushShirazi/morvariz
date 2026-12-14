// Track D: EF implementation of the migration port (lives in Infrastructure so
// the Api assembly never references EntityFramework — enforced by arch test).

using DentalLab.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Persistence;

public sealed class EfDatabaseMigrator(OperationsDbContext db) : IDatabaseMigrator
{
    public Task MigrateAsync(CancellationToken ct = default) => db.Database.MigrateAsync(ct);
}
