// Batch86: integration job orchestration log. Jobs execute synchronously
// (all shipped operations are safe local reads/validations) and transition
// Queued → Running → Succeeded/Failed in one unit of work — the rows are a
// durable history, not a message broker. Idempotent submit: a repeated key
// returns the original job. Retry re-executes safe operations on the same
// row (attempt-counted); terminal rows are never rewritten.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Connectors;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Integration;

public sealed record IntegrationJobDetails(
    Guid JobId, Guid ConnectorId, string ConnectorName, string ConnectorKind,
    string Operation, string Status, int AttemptCount, string? LastError,
    string? ExternalJobId, string? ResultSummary,
    Guid? CaseId, Guid? PackageId, Guid? AssetId, Guid? HandoffId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed record ConnectorLiveStatus(
    Guid ConnectorId, string Name, string Status, string ConnectorKind,
    DateTimeOffset? LastSuccessAtUtc, DateTimeOffset? LastFailureAtUtc, string? LastError,
    int RecentSucceeded, int RecentFailed);

public sealed class IntegrationJobService(
    IIntegrationJobStore jobs,
    IExternalSystemStore systems,
    IntegrationService connectors,
    ExchangeService exchange,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<IntegrationJobDetails>>> ListRecentAsync(
        MembershipContext ctx, Guid? connectorId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<IReadOnlyList<IntegrationJobDetails>>.Fail(Errors.Forbidden());
        List<IntegrationJob> rows;
        if (connectorId.HasValue)
        {
            var sys = await systems.GetAsync(connectorId.Value, ct);
            if (sys is null || sys.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<IntegrationJobDetails>>.Fail(Errors.NotFound("connector", connectorId.Value.ToString()));
            rows = await jobs.ListForConnectorAsync(ctx.OrgId, connectorId.Value, 50, ct);
        }
        else rows = await jobs.ListRecentAsync(ctx.OrgId, 50, ct);
        var out_ = new List<IntegrationJobDetails>();
        foreach (var j in rows) out_.Add(await connectors.ToJobDetailsAsync(j, ct));
        return Result<IReadOnlyList<IntegrationJobDetails>>.Ok(out_);
    }

    public async Task<Result<IntegrationJobDetails>> GetAsync(
        MembershipContext ctx, Guid jobId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<IntegrationJobDetails>.Fail(Errors.Forbidden());
        var job = await jobs.GetAsync(jobId, ct);
        if (job is null || job.OrgId != ctx.OrgId)
            return Result<IntegrationJobDetails>.Fail(Errors.NotFound("job", jobId.ToString()));
        return Result<IntegrationJobDetails>.Ok(await connectors.ToJobDetailsAsync(job, ct));
    }

    /// <summary>Live connector status derived ONLY from recorded evidence
    /// (registration ≠ connected; see LastSuccess/LastFailure).</summary>
    public async Task<Result<ConnectorLiveStatus>> StatusAsync(
        MembershipContext ctx, Guid connectorId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<ConnectorLiveStatus>.Fail(Errors.Forbidden());
        var sys = await systems.GetAsync(connectorId, ct);
        if (sys is null || sys.OrgId != ctx.OrgId)
            return Result<ConnectorLiveStatus>.Fail(Errors.NotFound("connector", connectorId.ToString()));
        var recent = await jobs.ListForConnectorAsync(ctx.OrgId, connectorId, 20, ct);
        return Result<ConnectorLiveStatus>.Ok(new ConnectorLiveStatus(
            sys.ConnectorId, sys.Name, sys.Status.ToString(), sys.ConnectorKind.ToString(),
            sys.LastSuccessAtUtc, sys.LastFailureAtUtc, sys.LastError,
            recent.Count(j => j.Status == IntegrationJobStatus.Succeeded),
            recent.Count(j => j.Status == IntegrationJobStatus.Failed)));
    }

    public async Task<Result<IntegrationJobDetails>> SubmitAsync(
        MembershipContext ctx, Guid connectorId, string operation, string idempotencyKey,
        Guid? caseId, Guid? assetId, Guid? handoffId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage")) return Result<IntegrationJobDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IntegrationJobDetails>.Fail(writable.Error);
        if (!Enum.TryParse<IntegrationJobOperation>(operation, ignoreCase: true, out var op) || !Enum.IsDefined(op))
            return Result<IntegrationJobDetails>.Fail(Errors.Validation("Unknown job operation."));
        idempotencyKey = (idempotencyKey ?? string.Empty).Trim();
        if (idempotencyKey.Length is < 1 or > 100)
            return Result<IntegrationJobDetails>.Fail(Errors.Validation("Idempotency key is required (1-100 characters)."));
        var replay = await jobs.GetByKeyAsync(ctx.OrgId, idempotencyKey, ct);
        if (replay is not null) return Result<IntegrationJobDetails>.Ok(await connectors.ToJobDetailsAsync(replay, ct));
        // Only safe, self-contained checks run through generic submit. Package
        // operations have dedicated endpoints (they create versioned records).
        if (op != IntegrationJobOperation.TestConnection)
            return Result<IntegrationJobDetails>.Fail(Errors.Validation(
                "Generic submit supports TestConnection only; use the package endpoints for exports and import validation."));
        return await connectors.TestConnectionAsync(ctx, connectorId, idempotencyKey, ct);
    }

    /// <summary>Retry re-executes a failed job's safe operation on the same
    /// row. Succeeded/cancelled jobs are never rewritten; unknown-outcome
    /// reconciliation is a human step (no blind resubmission).</summary>
    public async Task<Result<IntegrationJobDetails>> RetryAsync(
        MembershipContext ctx, Guid jobId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage")) return Result<IntegrationJobDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IntegrationJobDetails>.Fail(writable.Error);
        var job = await jobs.GetAsync(jobId, ct);
        if (job is null || job.OrgId != ctx.OrgId)
            return Result<IntegrationJobDetails>.Fail(Errors.NotFound("job", jobId.ToString()));
        if (job.Status != IntegrationJobStatus.Failed)
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict(
                $"Only failed jobs can be retried (current: {job.Status})."));
        var sys = await systems.GetAsync(job.ConnectorId, ct);
        if (sys is null || sys.OrgId != ctx.OrgId)
            return Result<IntegrationJobDetails>.Fail(Errors.NotFound("connector", job.ConnectorId.ToString()));
        if (sys.Status == ConnectorStatus.Disabled)
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict("The connector is disabled; enable it before retrying."));
        var connector = IntegrationConnectors.Resolve(sys.ConnectorKind.ToString());
        if (connector.IsFailure) return Result<IntegrationJobDetails>.Fail(connector.Error);
        if (!IntegrationConnectors.Supports(connector.Value, job.Operation))
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict("This connector does not declare the required capability."));
        job.Status = IntegrationJobStatus.Running;
        job.StartedAtUtc = clock.UtcNow;
        await jobs.UpdateAsync(job, ct);
        Result<string> outcome = job.Operation switch
        {
            IntegrationJobOperation.TestConnection => await CheckForRetryAsync(connector.Value, sys, ct),
            IntegrationJobOperation.ExportPackage =>
                await exchange.RevalidateExportAsync(job, ct),
            IntegrationJobOperation.ValidateImport =>
                await RevalidateImportSummaryAsync(job, ct),
            _ => Result<string>.Fail(Errors.Conflict("This operation cannot be retried automatically; reconcile manually."))
        };
        if (outcome.IsSuccess) IntegrationService.Finalize(job, true, outcome.Value);
        else IntegrationService.Finalize(job, false, outcome.Error.Message);
        if (job.Operation is IntegrationJobOperation.TestConnection or IntegrationJobOperation.ExportPackage or IntegrationJobOperation.ValidateImport)
            IntegrationService.Stamp(sys, outcome.IsSuccess, outcome.IsSuccess ? null : outcome.Error.Message);
        await systems.UpdateAsync(sys, ct);
        await jobs.UpdateAsync(job, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<IntegrationJobDetails>.Fail(Errors.Conflict("Job changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.job.retried",
            "job", job.JobId.ToString(), outcome.IsSuccess ? "success" : "failure", ct: ct);
        return Result<IntegrationJobDetails>.Ok(await connectors.ToJobDetailsAsync(job, ct));
    }

    private static async Task<Result<string>> CheckForRetryAsync(
        IIntegrationConnector connector, ExternalSystem sys, CancellationToken ct)
    {
        var outcome = await connector.CheckAsync(sys, ct);
        if (outcome.IsFailure) return Result<string>.Fail(outcome.Error);
        return Result<string>.Ok((connector.Simulated ? "SIMULATED: " : "") + outcome.Value.Detail);
    }

    private async Task<Result<string>> RevalidateImportSummaryAsync(IntegrationJob job, CancellationToken ct)
    {
        var outcome = await exchange.RevalidateImportAsync(job, ct);
        if (outcome.IsFailure) return Result<string>.Fail(outcome.Error);
        return Result<string>.Ok(outcome.Value.Summary);
    }
}
