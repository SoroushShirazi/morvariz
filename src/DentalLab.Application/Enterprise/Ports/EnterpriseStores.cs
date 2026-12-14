// Batch88: enterprise ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Cases;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Equipment;

namespace DentalLab.Application.Enterprise.Ports;

public interface IWorkcellStore
{
    Task<Workcell?> GetAsync(Guid workcellId, CancellationToken ct = default);
    Task<Workcell?> GetByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<List<Workcell>> SearchAsync(Guid orgId, string? query, Guid? branchId, bool? isActive, int cap, CancellationToken ct = default);
    Task AddAsync(Workcell workcell, CancellationToken ct = default);
    Task UpdateAsync(Workcell workcell, CancellationToken ct = default);
}

public interface IWorkcellEquipmentLinkStore
{
    Task<bool> ExistsAsync(Guid orgId, Guid workcellId, Guid equipmentId, CancellationToken ct = default);
    Task<List<WorkcellEquipmentLink>> ListForWorkcellAsync(Guid orgId, Guid workcellId, CancellationToken ct = default);
    Task<List<WorkcellEquipmentLink>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default);
    /// <summary>Phase 32: bounded batch load for availability calculations.</summary>
    Task<List<WorkcellEquipmentLink>> ListForEquipmentIdsAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds,
        CancellationToken ct = default);
    Task AddAsync(WorkcellEquipmentLink link, CancellationToken ct = default);
    Task RemoveAsync(WorkcellEquipmentLink link, CancellationToken ct = default);
}

public interface ICaseBranchTransferStore
{
    Task<List<CaseBranchTransfer>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CaseBranchTransfer?> GetAsync(Guid transferId, CancellationToken ct = default);
    Task<List<CaseBranchTransfer>> ListPendingForBranchAsync(Guid orgId, Guid branchId, CancellationToken ct = default);
    Task AddAsync(CaseBranchTransfer transfer, CancellationToken ct = default);
    Task UpdateAsync(CaseBranchTransfer transfer, CancellationToken ct = default);
}

public interface IClinicAgreementStore
{
    Task<ClinicAgreement?> GetAsync(Guid agreementId, CancellationToken ct = default);
    Task<List<ClinicAgreement>> ListForClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task AddAsync(ClinicAgreement agreement, CancellationToken ct = default);
    Task UpdateAsync(ClinicAgreement agreement, CancellationToken ct = default);
}
