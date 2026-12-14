// Batch93: partner ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Integration;

namespace DentalLab.Application.Integration.Ports;

public interface IPartnerStore
{
    Task<PartnerApplication?> GetAsync(Guid partnerId, CancellationToken ct = default);
    Task<List<PartnerApplication>> ListForOrgAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(PartnerApplication row, CancellationToken ct = default);
    Task UpdateAsync(PartnerApplication row, CancellationToken ct = default);
}

public interface IPartnerCredentialStore
{
    Task<PartnerCredential?> GetAsync(Guid credentialId, CancellationToken ct = default);
    Task<PartnerCredential?> FindByHashAsync(Guid orgId, string keyHash, CancellationToken ct = default);
    Task<List<PartnerCredential>> ListByPrefixAsync(string prefix, CancellationToken ct = default);
    Task<List<PartnerCredential>> ListForPartnerAsync(Guid orgId, Guid partnerId, CancellationToken ct = default);
    Task AddAsync(PartnerCredential row, CancellationToken ct = default);
    Task UpdateAsync(PartnerCredential row, CancellationToken ct = default);
}

public interface IWebhookSubscriptionStore
{
    Task<WebhookSubscription?> GetAsync(Guid subscriptionId, CancellationToken ct = default);
    Task<List<WebhookSubscription>> ListForPartnerAsync(Guid orgId, Guid partnerId, CancellationToken ct = default);
    Task<List<WebhookSubscription>> ListForEventAsync(Guid orgId, string eventType, CancellationToken ct = default);
    Task AddAsync(WebhookSubscription row, CancellationToken ct = default);
    Task UpdateAsync(WebhookSubscription row, CancellationToken ct = default);
}

public interface IWebhookDeliveryStore
{
    Task<WebhookDelivery?> GetAsync(Guid deliveryId, CancellationToken ct = default);
    Task<WebhookDelivery?> FindByEventAsync(Guid orgId, Guid subscriptionId, string eventId, CancellationToken ct = default);
    Task<List<WebhookDelivery>> ListForSubscriptionAsync(Guid orgId, Guid subscriptionId, int cap, CancellationToken ct = default);
    Task<List<WebhookDelivery>> ListDueAsync(Guid orgId, int cap, CancellationToken ct = default);
    /// <summary>Cross-tenant due scan for the background worker. The worker
    /// re-establishes the tenant scope per delivery before touching data.</summary>
    Task<List<WebhookDelivery>> ListDueAcrossOrgsAsync(int cap, CancellationToken ct = default);
    Task AddAsync(WebhookDelivery row, CancellationToken ct = default);
    Task UpdateAsync(WebhookDelivery row, CancellationToken ct = default);
}

public interface IPartnerCallbackStore
{
    Task<PartnerCallbackLog?> FindByKeyAsync(Guid orgId, Guid partnerId, string idempotencyKey, CancellationToken ct = default);
    Task AddAsync(PartnerCallbackLog row, CancellationToken ct = default);
    Task<List<PartnerCallbackLog>> ListForPartnerAsync(Guid orgId, Guid partnerId, int cap, CancellationToken ct = default);
}
