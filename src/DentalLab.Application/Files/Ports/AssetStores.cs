// M07: asset ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Files;

namespace DentalLab.Application.Files.Ports;

public sealed record AssetPage(IReadOnlyList<DigitalAsset> Items, int Total);

public sealed record AssetSearchQuery(
    Guid OrgId,
    Guid? CaseId,
    string? NameQuery,
    string? ContentType,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    string Sort,
    bool Desc,
    int Page,
    int PageSize);

public interface IAssetStore
{
    Task<DigitalAsset?> GetAsync(Guid assetId, CancellationToken ct = default);
    Task<AssetPage> ListForOrgAsync(Guid orgId, Guid? caseId, int page, int pageSize, CancellationToken ct = default);
    Task<AssetPage> SearchAsync(AssetSearchQuery query, CancellationToken ct = default);
    Task AddAsync(DigitalAsset asset, CancellationToken ct = default);
    Task UpdateAsync(DigitalAsset asset, CancellationToken ct = default);
    /// <summary>G09-S1: true when the asset already has a successor version (chain rule).</summary>
    Task<bool> HasSuccessorAsync(Guid orgId, Guid assetId, CancellationToken ct = default);

    /// <summary>MP14: predecessor + successor chain for one asset (bounded walk).
    /// Used for version-aware technical analysis; never used for authorization.</summary>
    Task<List<DigitalAsset>> ListVersionChainAsync(Guid orgId, Guid assetId, CancellationToken ct = default);
}

/// <summary>Asset→case link rows for batch case resolution (single query per page).</summary>
public sealed record CaseAssetRef(Guid AssetId, Guid CaseId);

public sealed record PendingPortalApproval(
    Guid CaseId, string CaseNumber, Guid AssetId, string FileName, int AssetVersion,
    DateTimeOffset SharedAtUtc);

public interface ICaseAssetLinkStore
{
    Task<bool> ExistsAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default);
    Task<CaseAssetLink?> GetLinkAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default);
    Task<List<DigitalAsset>> ListAssetsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    // Feature 37: portal-visible assets only (M115 flag).
    Task<List<DigitalAsset>> ListPortalAssetsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    /// <summary>Feature 01: portal-visible laboratory-uploaded assets for a
    /// clinic's cases that have no clinic decision for their exact version yet.
    /// This is the authoritative "awaiting clinic approval" dashboard count.</summary>
    Task<int> CountPortalPendingApprovalsForClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    /// <summary>Feature 01: bounded list backing the portal pending-approvals
    /// worklist (same definition as the dashboard count).</summary>
    Task<List<PendingPortalApproval>> ListPortalPendingApprovalsForClinicAsync(
        Guid orgId, Guid clinicId, int take, CancellationToken ct = default);
    Task<List<CaseAssetLink>> ListLinksAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddAsync(CaseAssetLink link, CancellationToken ct = default);
    Task RemoveAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default);
    Task<bool> HasLinksAsync(Guid orgId, Guid assetId, CancellationToken ct = default);
    Task<IReadOnlyList<CaseAssetRef>> ListCaseRefsAsync(Guid orgId, IReadOnlyList<Guid> assetIds, CancellationToken ct = default);
}
