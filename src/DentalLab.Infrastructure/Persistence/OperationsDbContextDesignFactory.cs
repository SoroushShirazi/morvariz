// Design-time only: lets `dotnet ef` read the model directly from the migrations
// assembly without booting the API. No connection is opened for `migrations add`.
// Runtime hosts still configure OperationsDbContext through AddInfrastructure.

using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DentalLab.Infrastructure.Persistence;

public sealed class OperationsDbContextDesignFactory : IDesignTimeDbContextFactory<OperationsDbContext>
{
    public OperationsDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("DENTALLAB_DESIGN_CONNECTION")
            ?? "Server=localhost;Database=DentalLabOs_Design;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;";
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseSqlServer(connection, sql => sql.UseCompatibilityLevel(150))
            .Options;
        return new OperationsDbContext(options, new AsyncLocalTenantScope());
    }
}
