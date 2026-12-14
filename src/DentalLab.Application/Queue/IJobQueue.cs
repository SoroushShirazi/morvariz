// M03 foundation: durable job queue port (ADR-0011, owner approval A7: built-in, no Hangfire).
// Payloads always carry tenant + actor + idempotency key; workers re-validate scope per step.

using DentalLab.Domain.Common;

namespace DentalLab.Application.Queue;

public sealed record JobRequest(
    string JobType,
    string PayloadJson,
    Guid TenantId,
    string IdempotencyKey,
    DateTimeOffset? NotBeforeUtc = null,
    int Priority = 50,
    /// <summary>When false the row is only Added; the caller commits it with
    /// its own unit of work (transactional outbox: business write + job row
    /// commit atomically). Defaults true to preserve existing callers.</summary>
    bool CommitImmediately = true);

public interface IJobQueue
{
    /// <summary>Idempotent enqueue: an existing (tenant, key) returns the original job id.</summary>
    Task<Result<Guid>> EnqueueAsync(JobRequest request, CancellationToken cancellationToken = default);
}

public interface IJobHandler
{
    string JobType { get; }
    Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken);
}

/// <summary>Secret-hygiene marker for job handlers whose payload carries
/// short-lived secrets (OTP codes, tokens). The runner replaces the payload
/// with "{}" on terminal state (Done/DeadLetter) so secrets exist in the
/// database only while queued or sending. Providers must still never log
/// secrets: redaction is a second layer, not the first.</summary>
public interface IRedactPayloadOnCompletion
{
}
