// Batch85: knowledge stores (thin EF wrappers; rules live in the services).

using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Knowledge;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Knowledge.Stores;

public sealed class ManufacturerStore(OperationsDbContext db) : IManufacturerStore
{
    public Task<Manufacturer?> GetAsync(Guid manufacturerId, CancellationToken ct = default) =>
        db.Manufacturers.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.ManufacturerId == manufacturerId, ct);

    public Task<Manufacturer?> GetByNameAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.Manufacturers.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.OrgId == orgId && m.Name == name, ct);

    public Task<List<Manufacturer>> SearchAsync(Guid orgId, string? query, bool? isActive, int cap, CancellationToken ct = default)
    {
        var q = db.Manufacturers.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(m => m.Name.Contains(needle) || (m.TradingName != null && m.TradingName.Contains(needle)));
        }
        if (isActive.HasValue) q = q.Where(m => m.IsActive == isActive.Value);
        return q.OrderBy(m => m.Name).ThenBy(m => m.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(Manufacturer manufacturer, CancellationToken ct = default)
    {
        db.Manufacturers.Add(manufacturer);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Manufacturer manufacturer, CancellationToken ct = default)
    {
        if (db.Entry(manufacturer).State == EntityState.Detached) db.Manufacturers.Update(manufacturer);
        return Task.CompletedTask;
    }
}

public sealed class KnowledgeProductStore(OperationsDbContext db) : IKnowledgeProductStore
{
    public Task<KnowledgeProduct?> GetAsync(Guid productId, CancellationToken ct = default) =>
        db.KnowledgeProducts.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.ProductId == productId, ct);

    public Task<List<KnowledgeProduct>> ListByManufacturerAsync(Guid orgId, Guid manufacturerId, CancellationToken ct = default) =>
        db.KnowledgeProducts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.ManufacturerId == manufacturerId)
            .OrderBy(p => p.Name).ThenBy(p => p.CreatedAtUtc).ToListAsync(ct);

    public Task<List<KnowledgeProduct>> SearchAsync(Guid orgId, string? query, string? category, int cap, CancellationToken ct = default)
    {
        var q = db.KnowledgeProducts.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(p => p.Name.Contains(needle)
                || (p.ProductCode != null && p.ProductCode.Contains(needle))
                || (p.CatalogNumber != null && p.CatalogNumber.Contains(needle)));
        }
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(p => p.Category == category);
        return q.OrderBy(p => p.Name).ThenBy(p => p.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(KnowledgeProduct product, CancellationToken ct = default)
    {
        db.KnowledgeProducts.Add(product);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(KnowledgeProduct product, CancellationToken ct = default)
    {
        if (db.Entry(product).State == EntityState.Detached) db.KnowledgeProducts.Update(product);
        return Task.CompletedTask;
    }
}

public sealed class TechDocStore(OperationsDbContext db) : ITechDocStore
{
    public Task<TechDocument?> GetAsync(Guid docId, CancellationToken ct = default) =>
        db.TechDocuments.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.DocId == docId, ct);

    public Task<TechDocument?> GetByTitleAsync(Guid orgId, string title, string type, CancellationToken ct = default) =>
        db.TechDocuments.IgnoreQueryFilters().FirstOrDefaultAsync(d =>
            d.OrgId == orgId && d.Title == title && d.Type.ToString() == type, ct);

    public Task<List<TechDocument>> SearchAsync(Guid orgId, string? query, TechDocType? type,
        TechDocStatus? status, TechDocAccess? access, int cap, CancellationToken ct = default)
    {
        var q = db.TechDocuments.IgnoreQueryFilters().AsNoTracking().Where(d => d.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(d => d.Title.Contains(needle));
        }
        if (type.HasValue) q = q.Where(d => d.Type == type.Value);
        if (status.HasValue) q = q.Where(d => d.Status == status.Value);
        if (access.HasValue) q = q.Where(d => d.Access == access.Value);
        return q.OrderBy(d => d.Title).ThenBy(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task<List<TechDocument>> ListVerificationQueueAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.TechDocuments.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.Status == TechDocStatus.InReview)
            .OrderBy(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(TechDocument doc, CancellationToken ct = default)
    {
        db.TechDocuments.Add(doc);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TechDocument doc, CancellationToken ct = default)
    {
        if (db.Entry(doc).State == EntityState.Detached) db.TechDocuments.Update(doc);
        return Task.CompletedTask;
    }
}

public sealed class TechDocRevisionStore(OperationsDbContext db) : ITechDocRevisionStore
{
    public Task<TechDocRevision?> GetAsync(Guid revisionId, CancellationToken ct = default) =>
        db.TechDocRevisions.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RevisionId == revisionId, ct);

    public Task<List<TechDocRevision>> ListForDocAsync(Guid orgId, Guid docId, CancellationToken ct = default) =>
        db.TechDocRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.DocId == docId)
            .OrderBy(r => r.RevisionNumber).ToListAsync(ct);

    public Task AddAsync(TechDocRevision revision, CancellationToken ct = default)
    {
        db.TechDocRevisions.Add(revision);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TechDocRevision revision, CancellationToken ct = default)
    {
        if (db.Entry(revision).State == EntityState.Detached) db.TechDocRevisions.Update(revision);
        return Task.CompletedTask;
    }
}

public sealed class TechDocStepStore(OperationsDbContext db) : ITechDocStepStore
{
    public Task<List<TechDocStep>> ListForRevisionAsync(Guid orgId, Guid revisionId, CancellationToken ct = default) =>
        db.TechDocSteps.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.RevisionId == revisionId)
            .OrderBy(s => s.Position).ToListAsync(ct);

    public Task<List<TechDocStep>> SearchAsync(
        Guid orgId, string term, int cap, CancellationToken ct = default) =>
        db.TechDocSteps.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.Text.Contains(term))
            .OrderBy(s => s.RevisionId).ThenBy(s => s.Position)
            .Take(Math.Clamp(cap, 1, 100)).ToListAsync(ct);

    public async Task ClearForRevisionAsync(Guid orgId, Guid revisionId, CancellationToken ct = default)
    {
        var rows = await db.TechDocSteps.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.RevisionId == revisionId).ToListAsync(ct);
        db.TechDocSteps.RemoveRange(rows);
    }

    public Task AddAsync(TechDocStep step, CancellationToken ct = default)
    {
        db.TechDocSteps.Add(step);
        return Task.CompletedTask;
    }
}

public sealed class TechDocLinkStore(OperationsDbContext db) : ITechDocLinkStore
{
    public Task<TechDocLink?> GetAsync(Guid linkId, CancellationToken ct = default) =>
        db.TechDocLinks.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.LinkId == linkId, ct);

    public Task<List<TechDocLink>> ListForDocAsync(Guid orgId, Guid docId, CancellationToken ct = default) =>
        db.TechDocLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.DocId == docId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public Task<List<TechDocLink>> ListForTargetAsync(Guid orgId, DocTargetKind kind, Guid targetId, CancellationToken ct = default) =>
        db.TechDocLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.TargetKind == kind && l.TargetId == targetId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public Task<bool> ExistsAsync(Guid orgId, Guid docId, DocTargetKind kind, Guid targetId, CancellationToken ct = default) =>
        db.TechDocLinks.IgnoreQueryFilters().AnyAsync(
            l => l.OrgId == orgId && l.DocId == docId && l.TargetKind == kind && l.TargetId == targetId, ct);

    public Task AddAsync(TechDocLink link, CancellationToken ct = default)
    {
        db.TechDocLinks.Add(link);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(TechDocLink link, CancellationToken ct = default)
    {
        db.TechDocLinks.Remove(link);
        return Task.CompletedTask;
    }
}
