// Batch85: knowledge ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Knowledge;

namespace DentalLab.Application.Knowledge.Ports;

public interface IManufacturerStore
{
    Task<Manufacturer?> GetAsync(Guid manufacturerId, CancellationToken ct = default);
    Task<Manufacturer?> GetByNameAsync(Guid orgId, string name, CancellationToken ct = default);
    Task<List<Manufacturer>> SearchAsync(Guid orgId, string? query, bool? isActive, int cap, CancellationToken ct = default);
    Task AddAsync(Manufacturer manufacturer, CancellationToken ct = default);
    Task UpdateAsync(Manufacturer manufacturer, CancellationToken ct = default);
}

public interface IKnowledgeProductStore
{
    Task<KnowledgeProduct?> GetAsync(Guid productId, CancellationToken ct = default);
    Task<List<KnowledgeProduct>> ListByManufacturerAsync(Guid orgId, Guid manufacturerId, CancellationToken ct = default);
    Task<List<KnowledgeProduct>> SearchAsync(Guid orgId, string? query, string? category, int cap, CancellationToken ct = default);
    Task AddAsync(KnowledgeProduct product, CancellationToken ct = default);
    Task UpdateAsync(KnowledgeProduct product, CancellationToken ct = default);
}

public interface ITechDocStore
{
    Task<TechDocument?> GetAsync(Guid docId, CancellationToken ct = default);
    Task<TechDocument?> GetByTitleAsync(Guid orgId, string title, string type, CancellationToken ct = default);
    Task<List<TechDocument>> SearchAsync(Guid orgId, string? query, TechDocType? type,
        TechDocStatus? status, TechDocAccess? access, int cap, CancellationToken ct = default);
    Task<List<TechDocument>> ListVerificationQueueAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(TechDocument doc, CancellationToken ct = default);
    Task UpdateAsync(TechDocument doc, CancellationToken ct = default);
}

public interface ITechDocRevisionStore
{
    Task<TechDocRevision?> GetAsync(Guid revisionId, CancellationToken ct = default);
    Task<List<TechDocRevision>> ListForDocAsync(Guid orgId, Guid docId, CancellationToken ct = default);
    Task AddAsync(TechDocRevision revision, CancellationToken ct = default);
    Task UpdateAsync(TechDocRevision revision, CancellationToken ct = default);
}

public interface ITechDocStepStore
{
    Task<List<TechDocStep>> ListForRevisionAsync(Guid orgId, Guid revisionId, CancellationToken ct = default);
    /// <summary>MP27: tenant-scoped step text retrieval for the knowledge
    /// assistant. The caller validates document visibility and revision state.</summary>
    Task<List<TechDocStep>> SearchAsync(Guid orgId, string term, int cap, CancellationToken ct = default);
    Task ClearForRevisionAsync(Guid orgId, Guid revisionId, CancellationToken ct = default);
    Task AddAsync(TechDocStep step, CancellationToken ct = default);
}

public interface ITechDocLinkStore
{
    Task<TechDocLink?> GetAsync(Guid linkId, CancellationToken ct = default);
    Task<List<TechDocLink>> ListForDocAsync(Guid orgId, Guid docId, CancellationToken ct = default);
    Task<List<TechDocLink>> ListForTargetAsync(Guid orgId, DocTargetKind kind, Guid targetId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid orgId, Guid docId, DocTargetKind kind, Guid targetId, CancellationToken ct = default);
    Task AddAsync(TechDocLink link, CancellationToken ct = default);
    Task RemoveAsync(TechDocLink link, CancellationToken ct = default);
}
