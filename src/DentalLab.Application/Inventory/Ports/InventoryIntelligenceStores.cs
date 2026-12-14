// Phase 33: application seams for lot master, conversions and material issue.
// These stores share the same unit of work and the existing stock ledger.

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory.Ports;

public sealed record LotPage(IReadOnlyList<InventoryLot> Items, int Total);
public sealed record MaterialIssuePage(IReadOnlyList<MaterialIssue> Items, int Total);
public sealed record UnitConversionPage(IReadOnlyList<InventoryUnitConversion> Items, int Total);

public interface IInventoryUnitConversionStore
{
    Task<InventoryUnitConversion?> GetAsync(Guid conversionId, CancellationToken ct = default);
    Task<List<InventoryUnitConversion>> ListForItemAsync(Guid orgId, Guid itemId,
        CancellationToken ct = default);
    /// <summary>Org-wide approval queue. approved=null returns both drafts and approved rows.</summary>
    Task<UnitConversionPage> SearchAsync(Guid orgId, bool? approved, int page, int pageSize,
        CancellationToken ct = default);
    Task<InventoryUnitConversion?> FindApprovedAsync(Guid orgId, Guid itemId,
        string fromUnit, string toUnit, DateOnly onDate, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid orgId, Guid itemId, string fromUnit, string toUnit,
        DateOnly effectiveFrom, CancellationToken ct = default);
    Task AddAsync(InventoryUnitConversion conversion, CancellationToken ct = default);
    Task UpdateAsync(InventoryUnitConversion conversion, CancellationToken ct = default);
    /// <summary>Removes a draft proposal. Approved rows are ledger-referenced and must never be deleted.</summary>
    Task DeleteAsync(InventoryUnitConversion conversion, CancellationToken ct = default);
}

public interface IInventoryLotStore
{
    Task<InventoryLot?> GetAsync(Guid lotId, CancellationToken ct = default);
    Task<InventoryLot?> GetByNumberAsync(Guid orgId, Guid itemId, string lotNumber,
        CancellationToken ct = default);
    Task<LotPage> SearchAsync(Guid orgId, Guid? itemId, string? status, string? query,
        bool? expiringOnly, int page, int pageSize, CancellationToken ct = default);
    Task<List<InventoryLot>> ListByItemAsync(Guid orgId, Guid itemId, int cap,
        CancellationToken ct = default);
    Task<List<InventoryLot>> ListExpiringAsync(Guid orgId, DateOnly before, int cap,
        CancellationToken ct = default);
    Task AddAsync(InventoryLot lot, CancellationToken ct = default);
    Task UpdateAsync(InventoryLot lot, CancellationToken ct = default);
}

public interface IMaterialIssueStore
{
    Task<MaterialIssue?> GetAsync(Guid issueId, CancellationToken ct = default);
    Task<MaterialIssue?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<MaterialIssuePage> SearchAsync(Guid orgId, Guid? itemId, Guid? lotId, Guid? caseId,
        Guid? taskId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task AddAsync(MaterialIssue issue, CancellationToken ct = default);
    Task UpdateAsync(MaterialIssue issue, CancellationToken ct = default);
    Task<List<MaterialIssueTransaction>> ListTransactionsAsync(Guid orgId, Guid issueId,
        int cap, CancellationToken ct = default);
    Task AddTransactionAsync(MaterialIssueTransaction transaction, CancellationToken ct = default);
    Task<MaterialIssueTransaction?> FindTransactionByOpKeyAsync(Guid orgId, string opKey,
        CancellationToken ct = default);
}
