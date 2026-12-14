// Phase 34: production material requirement store seam. The requirement is a
// production/planning fact; Inventory remains the owner of stock and lots.

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Cases.Ports;

public interface IProductionMaterialRequirementStore
{
    Task<ProductionMaterialRequirement?> GetAsync(Guid requirementId, CancellationToken ct = default);
    Task<List<ProductionMaterialRequirement>> ListByTaskAsync(Guid orgId, Guid taskId,
        bool activeOnly, CancellationToken ct = default);
    Task<ProductionMaterialRequirement?> FindActiveAsync(Guid orgId, Guid taskId, Guid itemId,
        CancellationToken ct = default);
    Task AddAsync(ProductionMaterialRequirement requirement, CancellationToken ct = default);
    Task UpdateAsync(ProductionMaterialRequirement requirement, CancellationToken ct = default);
}
