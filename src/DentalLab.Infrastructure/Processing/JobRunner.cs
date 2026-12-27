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
using DentalLab.Application.Delivery.Ports;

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
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex))
            {
                // Concurrent producer inserted the same (TenantId, IdempotencyKey)
                // between our read and write. The unique index is the arbiter:
                // detach the losing row and return the winner's job id.
                db.Entry(row).State = EntityState.Detached;
                var raced = await db.JobQueueItems
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(j => j.TenantId == request.TenantId && j.IdempotencyKey == request.IdempotencyKey)
                    .Select(j => (Guid?)j.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (raced is not null) return Result<Guid>.Ok(raced.Value);
                return Result<Guid>.Fail(Errors.Conflict("A job with this idempotency key already exists."));
            }
        }
        return Result<Guid>.Ok(row.Id);
    }

    private static bool IsUniqueIndexViolation(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException sql
        && (sql.Number == 2601 || sql.Number == 2627);
}

public sealed class JobRunner(
    IServiceScopeFactory scopes,
    IOptions<JobQueueOptions> options,
    IClock clock,
    ILogger<JobRunner> logger) : BackgroundService
{
    /// <summary>Stable per-process owner id stamped on every lease claim
    /// (<see cref="JobQueueItem.LockedBy"/>). Unique per runner instance so a
    /// crashed process can never be confused with a live one.</summary>
    internal string RunnerId { get; } = "runner-" + Guid.NewGuid().ToString("N");

    /// <summary>Lease lifetime granted by each claim. A live owner renews it
    /// with a heartbeat; any runner may reclaim the row after expiry.</summary>
    internal const int LeaseSeconds = 120;

    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(LeaseSeconds / 3);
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
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var now = clock.UtcNow;

        // Due = queued-and-ready OR running-on-an-expired-lease (crashed
        // worker recovery). Live leases are never stolen: only the recorded
        // owner may touch the row while LockedUntilUtc is in the future.
        var due = await db.JobQueueItems
            .IgnoreQueryFilters() // allowlisted system read (INV-001c)
            .Where(j => (j.State == JobState.Queued
                    && (j.NotBeforeUtc == null || j.NotBeforeUtc <= now)
                    && (j.NextAttemptUtc == null || j.NextAttemptUtc <= now))
                || (j.State == JobState.Running
                    && j.LockedUntilUtc != null && j.LockedUntilUtc <= now))
            .OrderByDescending(j => j.Priority)
            .ThenBy(j => j.CreatedAtUtc)
            .Take(options.Value.BatchSize)
            .Select(j => new { j.Id, j.JobType })
            .ToListAsync(cancellationToken);

        // Round-robin interleave by job type so a flood of one handler can
        // never starve the others within a batch (starvation guard).
        var dueIds = JobDispatchPlanner.InterleaveByJobType(
            due.Select(d => (d.Id, d.JobType)));

        var done = 0;
        foreach (var id in dueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // One poison job (or one bad claim) must never kill the batch:
            // isolate per-job failures here; RunOneAsync already returns false
            // for expected failure modes and only throws on cancellation.
            try
            {
                if (await RunOneAsync(scopes, id, cancellationToken)) done++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Job {Id} skipped: unexpected runner error; row left for reclaim.", id);
            }
        }
        return done;
    }

    private async Task<bool> RunOneAsync(
        IServiceScopeFactory factory, Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var now = clock.UtcNow;

        var job = await db.JobQueueItems.IgnoreQueryFilters().FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
        if (job is null) return false;

        // Leased claim. Queued rows are claimed outright; Running rows are
        // only claimable once their lease expired (previous owner crashed or
        // stalled). The guarded SaveChanges below is the atomic arbiter: a
        // concurrent runner loses with DbUpdateConcurrencyException.
        var isReclaim = false;
        if (job.State == JobState.Queued)
        {
            // Fresh claim: attempts counted on failure, not on claim.
        }
        else if (job.State == JobState.Running
            && job.LockedUntilUtc != null && job.LockedUntilUtc <= now)
        {
            // Crash recovery: the expired attempt burned unknown work
            // (at-least-once), so it counts against the budget. A job that
            // already exhausted its budget while crashing dead-letters
            // without re-running.
            isReclaim = true;
            job.Attempts++;
            job.LastError = job.Attempts >= job.MaxAttempts
                ? $"Lease held by '{job.LockedBy ?? "unknown"}' expired; attempt budget exhausted during recovery."
                : $"Lease held by '{job.LockedBy ?? "unknown"}' expired; reclaimed by '{RunnerId}'.";
            if (job.Attempts >= job.MaxAttempts)
            {
                job.State = JobState.DeadLetter;
                job.LockedBy = RunnerId;
                job.LockedUntilUtc = null;
                if (job.JobType.StartsWith("delivery.", StringComparison.OrdinalIgnoreCase)) job.PayloadJson = "{}";
                DentalLabDiagnostics.JobsDeadLettered.Add(1);
                logger.LogError("Job {Id} ({Type}) dead-lettered on lease reclaim after {Attempts} attempts.",
                    job.Id, job.JobType, job.Attempts);
                try { await db.SaveChangesAsync(cancellationToken); }
                catch (DbUpdateConcurrencyException) { return false; }
                return false;
            }
        }
        else
        {
            // Done, DeadLetter, Failed, or Running on a live lease owned by
            // someone else: not ours to run.
            return false;
        }

        job.State = JobState.Running;
        job.LockedBy = RunnerId;
        job.LockedUntilUtc = now.AddSeconds(LeaseSeconds);
        job.StartedAtUtc ??= now;
        job.NextAttemptUtc = null;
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

            // Heartbeat: while the handler runs, renew our lease so a
            // long-but-live execution is never mistaken for a crash. The
            // heartbeat owns its own scope and stops the moment the handler
            // completes; it only ever extends OUR lease (LockedBy match).
            using var beatCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var beatTask = HeartbeatAsync(factory, job.Id, RunnerId, beatCts.Token);
            Result outcome;
            try
            {
                outcome = await handlers[0].ExecuteAsync(job.PayloadJson, job.TenantId, cancellationToken);
            }
            finally
            {
                await beatCts.CancelAsync();
                await beatTask;
            }
            if (outcome.IsFailure) throw new InvalidOperationException(outcome.Error.Message);

            job.State = JobState.Done;
            job.CompletedAtUtc = clock.UtcNow;
            job.LastError = null;
            job.LockedUntilUtc = null; // lease released; LockedBy stays as last-owner audit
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
                job.LockedUntilUtc = null; // lease released; LockedBy stays as last-owner audit
                if (redactOnTerminal) job.PayloadJson = "{}";
                DentalLabDiagnostics.JobsDeadLettered.Add(1);
                logger.LogError(ex, "Job {Id} ({Type}) dead-lettered after {Attempts} attempts.", job.Id, job.JobType, job.Attempts);
            }
            else
            {
                // Back to Queued for the next pass (Attempts preserves the history).
                // Lease released: LockedUntilUtc cleared so the row is purely
                // queue-scheduled via NextAttemptUtc again.
                job.State = JobState.Queued;
                job.LockedUntilUtc = null;
                job.NextAttemptUtc = clock.UtcNow.Add(ComputeRetryDelay(job.Attempts, options.Value.MaxDelayMinutes));
                DentalLabDiagnostics.JobsFailed.Add(1);
                logger.LogWarning(ex, "Job {Id} ({Type}) attempt {Attempt} failed{Reclaimed}; retry at {At}.",
                    job.Id, job.JobType, job.Attempts, isReclaim ? " (reclaimed lease)" : "", job.NextAttemptUtc);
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

    /// <summary>Exponential backoff with ±20% jitter so a fleet of runners
    /// does not retry a failing dependency in lockstep (thundering herd).
    /// Attempt n waits ~5·2ⁿ seconds, capped at <paramref name="maxDelayMinutes"/>.</summary>
    public static TimeSpan ComputeRetryDelay(int attempts, int maxDelayMinutes)
    {
        var capped = Math.Min(5 * Math.Pow(2, attempts), maxDelayMinutes * 60);
        return TimeSpan.FromMilliseconds(capped * 1000 * (0.8 + (Random.Shared.NextDouble() * 0.4)));
    }

    /// <summary>Renews OUR lease while a handler runs. Never throws: any
    /// failure (lost race, cancelled, DB down) just ends the heartbeat — the
    /// lease then expires naturally and the row becomes reclaimable.</summary>
    private async Task HeartbeatAsync(
        IServiceScopeFactory factory, Guid jobId, string owner, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(HeartbeatInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    using var scope = factory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
                    var row = await db.JobQueueItems.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
                    if (row is null || row.State != JobState.Running || row.LockedBy != owner) return;
                    row.LockedUntilUtc = clock.UtcNow.AddSeconds(LeaseSeconds);
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return; }
                catch (DbUpdateConcurrencyException) { return; } // lost the lease; stop beating
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Job {Id} heartbeat failed; lease will expire for reclaim.", jobId);
                    return;
                }
            }
        }
        catch (OperationCanceledException) { /* handler finished: heartbeat done */ }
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
