// Dispatch requires an approved quality release (P0 gate). Tests that exercise
// shipment/analytics/partner flows seed the decision directly, because they are
// not testing the inspection workflow itself.

using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

internal static class QualityReleaseFixture
{
    public static async Task SeedApprovedAsync(IServiceProvider root, Guid orgId, Guid caseId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.QualityReleases.Add(new QualityRelease
        {
            ReleaseId = Guid.NewGuid(),
            OrgId = orgId,
            CaseId = caseId,
            Status = QualityReleaseStatus.Approved,
            RequestedByMembershipId = Guid.Empty,
            RequestedAtUtc = DateTimeOffset.UtcNow,
            DecidedByMembershipId = Guid.Empty,
            DecidedAtUtc = DateTimeOffset.UtcNow,
            DecisionNote = "integration test fixture",
        });
        await db.SaveChangesAsync();
    }
}
