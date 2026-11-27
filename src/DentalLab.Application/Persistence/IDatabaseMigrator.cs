// Track D: migration port. Implemented in Infrastructure (EF), invoked by the
// API --migrate command (installer) only. Keeps EF out of the Api assembly
// (arch gate: Api_must_not_reference_EntityFramework).

namespace DentalLab.Application.Persistence;

/// <summary>Applies pending database migrations. Additive only.</summary>
public interface IDatabaseMigrator
{
    Task MigrateAsync(CancellationToken ct = default);
}
