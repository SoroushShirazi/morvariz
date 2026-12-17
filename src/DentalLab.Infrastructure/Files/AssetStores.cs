// M07: asset store implementations (thin EF wrappers; guards live in DigitalAssetService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Files.Ports;
using DentalLab.Domain.Files;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Files;

public sealed class AssetStore(OperationsDbContext db) : IAssetStore
{
    public Task<DigitalAsset?> GetAsync(Guid assetId, CancellationToken ct = default) =>
        db.DigitalAssets.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.AssetId == assetId, ct);

    public async Task<AssetPage> ListForOrgAsync(
        Guid orgId, Guid? caseId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.DigitalAssets.IgnoreQueryFilters().Where(a => a.OrgId == orgId && !a.IsDeleted);
        if (caseId.HasValue)
        {
            var linked = db.CaseAssetLinks.IgnoreQueryFilters()
                .Where(l => l.OrgId == orgId && l.CaseId == caseId.Value)
                .Select(l => l.AssetId);
            q = q.Where(a => linked.Contains(a.AssetId));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new AssetPage(items, total);
    }

    public async Task<AssetPage> SearchAsync(AssetSearchQuery query, CancellationToken ct = default)
    {
        var q = db.DigitalAssets.IgnoreQueryFilters().Where(a => a.OrgId == query.OrgId && !a.IsDeleted);
        if (query.CaseId.HasValue)
        {
            var linked = db.CaseAssetLinks.IgnoreQueryFilters()
                .Where(l => l.OrgId == query.OrgId && l.CaseId == query.CaseId.Value)
                .Select(l => l.AssetId);
            q = q.Where(a => linked.Contains(a.AssetId));
        }
        if (!string.IsNullOrEmpty(query.NameQuery))
            q = q.Where(a => a.FileName.Contains(query.NameQuery));
        if (!string.IsNullOrEmpty(query.ContentType))
            q = q.Where(a => a.ContentType == query.ContentType);
        if (query.FromUtc.HasValue)
            q = q.Where(a => a.CreatedAtUtc >= query.FromUtc.Value);
        if (query.ToUtc.HasValue)
            q = q.Where(a => a.CreatedAtUtc <= query.ToUtc.Value);
        var total = await q.CountAsync(ct);
        q = (query.Sort, query.Desc) switch
        {
            ("fileName", false) => q.OrderBy(a => a.FileName).ThenByDescending(a => a.CreatedAtUtc),
            ("fileName", true) => q.OrderByDescending(a => a.FileName).ThenByDescending(a => a.CreatedAtUtc),
            ("sizeBytes", false) => q.OrderBy(a => a.SizeBytes).ThenByDescending(a => a.CreatedAtUtc),
            ("sizeBytes", true) => q.OrderByDescending(a => a.SizeBytes).ThenByDescending(a => a.CreatedAtUtc),
            (_, false) => q.OrderBy(a => a.CreatedAtUtc),
            _ => q.OrderByDescending(a => a.CreatedAtUtc),
        };
        var items = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new AssetPage(items, total);
    }

    public Task AddAsync(DigitalAsset asset, CancellationToken ct = default)
    {
        db.DigitalAssets.Add(asset);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(DigitalAsset asset, CancellationToken ct = default)
    {
        if (db.Entry(asset).State == EntityState.Detached) db.DigitalAssets.Update(asset);
        return Task.CompletedTask;
    }

    public Task<bool> HasSuccessorAsync(Guid orgId, Guid assetId, CancellationToken ct = default) =>
        db.DigitalAssets.IgnoreQueryFilters()
            .AnyAsync(a => a.OrgId == orgId && a.SupersedesAssetId == assetId && !a.IsDeleted, ct);

    public async Task<List<DigitalAsset>> ListVersionChainAsync(
        Guid orgId, Guid assetId, CancellationToken ct = default)
    {
        var target = await db.DigitalAssets.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.AssetId == assetId && a.OrgId == orgId && !a.IsDeleted, ct);
        if (target is null) return [];
        var chain = new List<DigitalAsset> { target };
        var seen = new HashSet<Guid> { target.AssetId };
        var current = target;
        // Walk predecessors (bounded), then successors (one successor per asset).
        while (current.SupersedesAssetId is Guid prior && chain.Count < 100 && seen.Add(prior))
        {
            var row = await db.DigitalAssets.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.AssetId == prior && a.OrgId == orgId && !a.IsDeleted, ct);
            if (row is null) break;
            chain.Insert(0, row);
            current = row;
        }
        current = target;
        while (chain.Count < 100)
        {
            var next = await db.DigitalAssets.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.OrgId == orgId && a.SupersedesAssetId == current.AssetId && !a.IsDeleted, ct);
            if (next is null || !seen.Add(next.AssetId)) break;
            chain.Add(next);
            current = next;
        }
        return chain;
    }
}

public sealed class CaseAssetLinkStore(OperationsDbContext db) : ICaseAssetLinkStore
{
    public Task<bool> ExistsAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default) =>
        db.CaseAssetLinks.IgnoreQueryFilters()
            .AnyAsync(l => l.OrgId == orgId && l.CaseId == caseId && l.AssetId == assetId, ct);

    public Task<CaseAssetLink?> GetLinkAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default) =>
        db.CaseAssetLinks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.OrgId == orgId && l.CaseId == caseId && l.AssetId == assetId, ct);

    public Task<List<CaseAssetLink>> ListLinksAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseAssetLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.CaseId == caseId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public Task<List<DigitalAsset>> ListAssetsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        (from l in db.CaseAssetLinks.IgnoreQueryFilters()
         join a in db.DigitalAssets.IgnoreQueryFilters() on l.AssetId equals a.AssetId
         where l.OrgId == orgId && l.CaseId == caseId && a.OrgId == orgId && !a.IsDeleted
         orderby l.CreatedAtUtc
         select a).ToListAsync(ct);

    // Feature 37: portal-visible assets only (M115 flag).
    public Task<List<DigitalAsset>> ListPortalAssetsForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        (from l in db.CaseAssetLinks.IgnoreQueryFilters()
         join a in db.DigitalAssets.IgnoreQueryFilters() on l.AssetId equals a.AssetId
         where l.OrgId == orgId && l.CaseId == caseId && l.PortalVisible && a.OrgId == orgId && !a.IsDeleted
         orderby l.CreatedAtUtc
         select a).ToListAsync(ct);

    public Task<int> CountPortalPendingApprovalsForClinicAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        (from l in db.CaseAssetLinks.IgnoreQueryFilters().AsNoTracking()
         join a in db.DigitalAssets.IgnoreQueryFilters().AsNoTracking() on l.AssetId equals a.AssetId
         join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on l.CaseId equals c.CaseId
         where l.OrgId == orgId && l.PortalVisible && a.OrgId == orgId && !a.IsDeleted
               && c.OrgId == orgId && c.ClinicId == clinicId
               && !db.DentistPortalScopes.IgnoreQueryFilters().Any(s =>
                   s.OrgId == orgId && s.MembershipId == a.UploadedByMembershipId)
               && !db.DesignApprovals.IgnoreQueryFilters().Any(d =>
                   d.OrgId == orgId && d.CaseId == l.CaseId && d.AssetId == l.AssetId && d.AssetVersion == a.Version)
         select l.CaseAssetLinkId).CountAsync(ct);

    public Task<List<PendingPortalApproval>> ListPortalPendingApprovalsForClinicAsync(
        Guid orgId, Guid clinicId, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 100);
        return (from l in db.CaseAssetLinks.IgnoreQueryFilters().AsNoTracking()
                join a in db.DigitalAssets.IgnoreQueryFilters().AsNoTracking() on l.AssetId equals a.AssetId
                join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on l.CaseId equals c.CaseId
                where l.OrgId == orgId && l.PortalVisible && a.OrgId == orgId && !a.IsDeleted
                      && c.OrgId == orgId && c.ClinicId == clinicId
                      && !db.DentistPortalScopes.IgnoreQueryFilters().Any(s =>
                          s.OrgId == orgId && s.MembershipId == a.UploadedByMembershipId)
                      && !db.DesignApprovals.IgnoreQueryFilters().Any(d =>
                          d.OrgId == orgId && d.CaseId == l.CaseId && d.AssetId == l.AssetId && d.AssetVersion == a.Version)
                orderby l.CreatedAtUtc descending
                select new PendingPortalApproval(
                    c.CaseId, c.CaseNumber, a.AssetId, a.FileName, a.Version, l.CreatedAtUtc))
            .Take(limit).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CaseAssetRef>> ListCaseRefsAsync(
        Guid orgId, IReadOnlyList<Guid> assetIds, CancellationToken ct = default)
    {
        if (assetIds.Count == 0) return [];
        return await db.CaseAssetLinks.IgnoreQueryFilters()
            .Where(l => l.OrgId == orgId && assetIds.Contains(l.AssetId))
            .Select(l => new CaseAssetRef(l.AssetId, l.CaseId))
            .ToListAsync(ct);
    }

    public Task AddAsync(CaseAssetLink link, CancellationToken ct = default)
    {
        db.CaseAssetLinks.Add(link);
        return Task.CompletedTask;
    }

    public async Task RemoveAsync(Guid orgId, Guid caseId, Guid assetId, CancellationToken ct = default) =>
        await db.CaseAssetLinks.IgnoreQueryFilters()
            .Where(l => l.OrgId == orgId && l.CaseId == caseId && l.AssetId == assetId)
            .ExecuteDeleteAsync(ct);

    public Task<bool> HasLinksAsync(Guid orgId, Guid assetId, CancellationToken ct = default) =>
        db.CaseAssetLinks.IgnoreQueryFilters().AnyAsync(l => l.OrgId == orgId && l.AssetId == assetId, ct);
}
