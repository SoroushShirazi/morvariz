// Shared delivery-broker test doubles. Direct service tests (M35/M37) prove
// the challenge lifecycle with an in-memory queue: the code reaches the
// QUEUE payload (asserted parsed out), while the DB row must contain only a
// SHA-256 hash. HTTP contract tests instead run the real DbDeliveryQueue and
// assert through the provider captures after driving the JobRunner.

using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Domain.Common;

namespace DentalLab.IntegrationTests;

public sealed class CaptureDeliveryQueue : IDeliveryQueue
{
    private readonly List<(DeliveryRequest Request, Guid TenantId, string Key)> _enqueued = [];

    public Task<Result<Guid>> EnqueueAsync(
        DeliveryRequest request, Guid tenantId, string idempotencyKey,
        CancellationToken ct = default)
    {
        lock (_enqueued) _enqueued.Add((request, tenantId, idempotencyKey));
        return Task.FromResult(Result<Guid>.Ok(request.MessageId));
    }

    public int EnqueuedCount { get { lock (_enqueued) return _enqueued.Count; } }

    public DeliveryRequest? LastFor(string recipient)
    {
        lock (_enqueued)
        {
            for (var i = _enqueued.Count - 1; i >= 0; i--)
                if (string.Equals(_enqueued[i].Request.Recipient, recipient, StringComparison.OrdinalIgnoreCase))
                    return _enqueued[i].Request;
            return null;
        }
    }

    public string? LastCodeFor(string recipient)
    {
        var req = LastFor(recipient);
        if (req is null) return null;
        using var doc = JsonDocument.Parse(req.PayloadJson);
        return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}

public sealed class AllowDeliveryGate : IDeliveryGate
{
    public bool CanDeliver(DeliveryChannel channel, out string? reason)
    {
        reason = null;
        return true;
    }

    public string ProviderFor(DeliveryChannel channel) => "test";
}

public sealed class DenyDeliveryGate : IDeliveryGate
{
    public bool CanDeliver(DeliveryChannel channel, out string? reason)
    {
        reason = channel.ToString().ToLowerInvariant();
        return false;
    }

    public string ProviderFor(DeliveryChannel channel) => "none";
}

public sealed class AllowDeliveryThrottle : IDeliveryThrottle
{
    public Task<Result> CheckAsync(DeliveryChannel channel, string recipientHash, CancellationToken ct = default) =>
        Task.FromResult(Result.Ok());
}

/// <summary>Test-host inline delivery: HTTP contract tests keep proving the
/// same send semantics synchronously (same dispatcher, same provider
/// captures) without driving the background runner in every test. The real
/// queue→runner→redact→status loop is proven by DeliveryBrokerTests and by
/// the E2E suite against the real worker. Failures surface immediately here
/// instead of dead-lettering, which keeps contract tests fail-loud.</summary>
public sealed class InlineDeliveryQueue(IDeliveryDispatcher dispatcher) : IDeliveryQueue
{
    public async Task<Result<Guid>> EnqueueAsync(
        DeliveryRequest request, Guid tenantId, string idempotencyKey,
        CancellationToken ct = default)
    {
        if (request.MessageId == Guid.Empty)
            return Result<Guid>.Fail(Errors.Validation("Delivery message id is required."));
        var payload = System.Text.Json.JsonSerializer.Serialize(new
        {
            messageId = request.MessageId,
            template = request.TemplateKey,
            locale = request.Locale,
            priority = request.Priority,
            expiresAtUtc = request.ExpiresAtUtc,
            payload = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(request.PayloadJson) ? "{}" : request.PayloadJson).RootElement,
        });
        var outcome = await dispatcher.DispatchAsync(payload, tenantId, ct);
        return outcome.IsFailure ? Result<Guid>.Fail(outcome.Error!) : Result<Guid>.Ok(request.MessageId);
    }
}
