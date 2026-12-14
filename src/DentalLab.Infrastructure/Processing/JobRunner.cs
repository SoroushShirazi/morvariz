// M03 foundation: durable job queue + runner (ADR-0011). Enqueue is idempotent per
// (tenant, key); execution is at-least-once — handlers MUST be idempotent (INV-012).

using DentalLab.Application.Delivery;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Delivery;
using DentalLab.Infrastructure.Diagnostics;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Processing;

public sealed class DbJobQueue(OperationsDbContext db, IClock clock, IOptions<JobQueueOptions> options) : IJobQueue
{
    public async Task<Result<Guid>> EnqueueAsync(JobRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) return Result<Guid>.Fail(Errors.Validation("Job request is required."));
        if (string.IsNullOrWhiteSpace(request.JobType)) return Result<Guid>.Fail(Errors.Validation("JobType is required."));
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) return Result<Guid>.Fail(Errors.Validation("IdempotencyKey is required."));
        // Anonymous identity flows (login/OTP/invite links) are platform-scoped:
        // Guid.Empty is the established platform tenant there (audit pre-org
        // events use it too). Delivery jobs are the only producers allowed to
        // carry it; business jobs must still pin a real tenant.
        var platformDelivery = request.TenantId == Guid.Empty
            && request.JobType.StartsWith("delivery.", StringComparison.OrdinalIgnoreCase);
        if (request.TenantId == Guid.Empty && !platformDelivery)
            return Result<Guid>.Fail(Errors.Validation("TenantId is required."));

        var existing = await db.JobQueueItems
            .IgnoreQueryFilters()
            .Where(j => j.TenantId == request.TenantId && j.IdempotencyKey == request.IdempotencyKey)
            .Select(j => j.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing != Guid.Empty) return Result<Guid>.Ok(existing);

        var row = new JobQueueItem
        {
            JobType = request.JobType,
            PayloadJson = string.IsNullOrWhiteSpace(request.PayloadJson) ? "{}" : request.PayloadJson,
            TenantId = request.TenantId,
            IdempotencyKey = request.IdempotencyKey,
            State = JobState.Queued,
            MaxAttempts = options.Value.MaxAttempts,
            Priority = request.Priority,
            NotBeforeUtc = request.NotBeforeUtc,
            CreatedAtUtc = clock.UtcNow
        };
        db.JobQueueItems.Add(row);
        if (request.CommitImmediately)
            await db.SaveChangesAsync(cancellationToken);
        return Result<Guid>.Ok(row.Id);
    }
}

public sealed class JobRunner(
    IServiceScopeFactory scopes,
    IOptions<JobQueueOptions> options,
    IClock clock,
    ILogger<JobRunner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var _ = DentalLabDiagnostics.ActivitySource.StartActivity("jobs.runner");
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunDueBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Job runner batch failed."); }

            try { await Task.Delay(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<int> RunDueBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var now = clock.UtcNow;

        var dueIds = await db.JobQueueItems
            .IgnoreQueryFilters() // allowlisted system read (INV-001c)
            .Where(j => j.State == JobState.Queued
                && (j.NotBeforeUtc == null || j.NotBeforeUtc <= now)
                && (j.NextAttemptUtc == null || j.NextAttemptUtc <= now))
            .OrderByDescending(j => j.Priority)
            .ThenBy(j => j.CreatedAtUtc)
            .Take(options.Value.BatchSize)
            .Select(j => j.Id)
            .ToListAsync(cancellationToken);

        var done = 0;
        foreach (var id in dueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await RunOneAsync(scopes, id, cancellationToken)) done++;
        }
        return done;
    }

    private async Task<bool> RunOneAsync(
        IServiceScopeFactory factory, Guid id, CancellationToken cancellationToken)
    {
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();

        var job = await db.JobQueueItems.IgnoreQueryFilters().FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
        if (job is null || job.State != JobState.Queued) return false;

        // Claim guarded by RowVersion: a concurrent runner loses with DbUpdateConcurrencyException.
        job.State = JobState.Running;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return false; }

        var handlers = scope.ServiceProvider.GetServices<IJobHandler>()
            .Where(h => string.Equals(h.JobType, job.JobType, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Secret hygiene: delivery payloads carry short-lived secrets; the
        // row keeps them only while queued or sending (see
        // IRedactPayloadOnCompletion). Keyed on job type so a handler
        // misconfiguration can never leave secrets in a dead-letter row.
        var redactOnTerminal = job.JobType.StartsWith("delivery.", StringComparison.OrdinalIgnoreCase);

        try
        {
            if (handlers.Count != 1)
                throw new InvalidOperationException(
                    $"Expected exactly 1 handler for job type '{job.JobType}', found {handlers.Count}.");

            var outcome = await handlers[0].ExecuteAsync(job.PayloadJson, job.TenantId, cancellationToken);
            if (outcome.IsFailure) throw new InvalidOperationException(outcome.Error.Message);

            job.State = JobState.Done;
            job.CompletedAtUtc = clock.UtcNow;
            job.LastError = null;
            if (redactOnTerminal) job.PayloadJson = "{}";
            await db.SaveChangesAsync(cancellationToken);
            DentalLabDiagnostics.JobsExecuted.Add(1);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cooperative shutdown: do not count as failure, retry or emit
            // delivery state/metrics for a job we did not actually fail.
            throw;
        }
        catch (Exception ex)
        {
            var delivery = DeliveryEnvelope.TryRead(job.JobType, job.PayloadJson);
            var failureCode = delivery is null
                ? DeliveryFailureClassifier.Unknown
                : DeliveryFailureClassifier.Classify(ex);
            job.Attempts++;
            // Delivery jobs persist only the stable PII-free code; the raw
            // exception stays in server logs. Non-delivery jobs keep the
            // truncated message for operator triage (existing contract,
            // pinned by JobTests; PII hygiene there is handler-owned).
            job.LastError = delivery is null
                ? (ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message)
                : failureCode;
            if (job.Attempts >= job.MaxAttempts)
            {
                job.State = JobState.DeadLetter;
                if (redactOnTerminal) job.PayloadJson = "{}";
                DentalLabDiagnostics.JobsDeadLettered.Add(1);
                logger.LogError(ex, "Job {Id} ({Type}) dead-lettered after {Attempts} attempts.", job.Id, job.JobType, job.Attempts);
            }
            else
            {
                // Back to Queued for the next pass (Attempts preserves the history).
                job.State = JobState.Queued;
                var delay = TimeSpan.FromSeconds(Math.Min(5 * Math.Pow(2, job.Attempts), options.Value.MaxDelayMinutes * 60));
                job.NextAttemptUtc = clock.UtcNow.Add(delay);
                DentalLabDiagnostics.JobsFailed.Add(1);
                logger.LogWarning(ex, "Job {Id} ({Type}) attempt {Attempt} failed; retry at {At}.",
                    job.Id, job.JobType, job.Attempts, job.NextAttemptUtc);
            }
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException)
            {
                // Lost race after claiming work: another runner owns the row.
                // Skip all side effects so the loser never mutates business
                // state or emits metrics for a job it does not own.
                return false;
            }

            // Keep the business-readable delivery state in lockstep with the
            // durable job. The failure code is stable and PII-free; the raw
            // exception stays in logs only.
            if (delivery is not null)
            {
                try
                {
                    var states = scope.ServiceProvider.GetService<IDeliveryMessageStore>();
                    if (states is not null && delivery.MessageId is Guid messageId)
                    {
                        if (job.State == JobState.DeadLetter)
                            await states.MarkFailedAsync(messageId, failureCode!, CancellationToken.None);
                        else
                            await states.MarkRetryAsync(messageId, failureCode!, CancellationToken.None);
                    }
                    scope.ServiceProvider.GetService<IDeliveryMetrics>()?.Failed(
                        delivery.Channel, delivery.Template, failureCode!);
                }
                catch (Exception stateEx)
                {
                    logger.LogWarning(stateEx,
                        "Delivery state update failed for job {Id}; the job row remains authoritative.", job.Id);
                }
            }
            return false;
        }
    }

    /// <summary>Minimal, safe envelope fields needed by the failure path. Only
    /// delivery jobs carry them; no recipient or secret is copied.</summary>
    private sealed record DeliveryEnvelope(Guid? MessageId, string Template, DeliveryChannel Channel)
    {
        public static DeliveryEnvelope? TryRead(string jobType, string payloadJson)
        {
            var channel = jobType switch
            {
                DeliveryJobTypes.Email => DeliveryChannel.Email,
                DeliveryJobTypes.Sms => DeliveryChannel.Sms,
                DeliveryJobTypes.InApp => DeliveryChannel.InApp,
                _ => (DeliveryChannel?)null
            };
            if (channel is null) return null;
            Guid? messageId = null;
            var template = channel == DeliveryChannel.InApp
                ? DeliveryTemplate.InAppNotice
                : channel == DeliveryChannel.Sms ? DeliveryTemplate.OtpSms : DeliveryTemplate.OtpEmail;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(
                    string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson);
                if (doc.RootElement.TryGetProperty("messageId", out var id)
                    && id.TryGetGuid(out var parsedId)) messageId = parsedId;
                if (doc.RootElement.TryGetProperty("template", out var t)
                    && t.ValueKind == System.Text.Json.JsonValueKind.String)
                    template = t.GetString() ?? template;
            }
            catch (System.Text.Json.JsonException) { /* poison payload: code-only failure */ }
            return new DeliveryEnvelope(messageId, template, channel.Value);
        }
    }
}
