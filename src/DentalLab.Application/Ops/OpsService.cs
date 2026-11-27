// G48 (fazes 471-480): reliability + recovery center read model (REQ-OPS).
// Read-only aggregation over real infrastructure state. Every section traces to
// a live probe — nothing is simulated green:
// - database: live CanConnect + applied/pending migrations from DatabaseFacade.
// - queues: per-org outbox/job depths counted from real rows (no payloads).
// - storage: per-org live bytes from DigitalAsset metadata vs configured cap.
// - version/deployment: real assembly/environment info + real config flags.
// - backup/restore: NO mechanism exists (509 NOT_STARTED) — always reported as
//   "unverified" with the safe verification path, never as success.
// Requires audit.read; org mismatch is Forbidden (route anchor). Failures carry
// truncated operational messages only (no secrets, no stack traces, no payloads).

using DentalLab.Application.Identity;
using DentalLab.Application.Ops.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Ops;

public sealed record OpsDatabaseSection(
    string Status,
    bool Connected,
    int AppliedCount,
    IReadOnlyList<string> Applied,
    IReadOnlyList<string> Pending,
    string Note,
    // Stable key for localized rendering; Note stays as the fallback text.
    string? NoteCode = null);

public sealed record OpsQueuesSection(
    string Status,
    int OutboxPending,
    int OutboxOverdue,
    int OutboxDeadLetter,
    int JobsQueued,
    int JobsRunning,
    int JobsDeadLetter,
    string Note,
    // Stable key for localized rendering; Note stays as the fallback text.
    string? NoteCode = null);

public sealed record OpsStorageSection(
    string Status,
    long MaxBytes,
    long UsedBytes,
    int FileCount,
    string Note,
    // Stable key for localized rendering; Note stays as the fallback text.
    string? NoteCode = null);

public sealed record OpsBackupSection(
    string Status,
    string? LastVerifiedUtc,
    string Mechanism,
    string VerificationPath,
    // Stable key for localized rendering; VerificationPath stays as the fallback.
    string? VerificationPathCode = null);

public sealed record OpsHealth(
    Guid OrgId,
    string Overall,
    OpsDatabaseSection Database,
    OpsQueuesSection Queues,
    OpsStorageSection Storage,
    OpsServiceInfo Service,
    OpsDeploymentInfo Deployment,
    OpsBackupSection Backup,
    IReadOnlyList<OpsFailure> RecentFailures,
    bool Truncated,
    DateTimeOffset AsOfUtc);

public sealed class OpsService(IOpsStore store, IClock clock)
{
    private const int FailureCap = 20;

    public async Task<Result<OpsHealth>> HealthAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("audit.read")) return Result<OpsHealth>.Fail(Errors.Forbidden());
        var asOf = clock.UtcNow;

        var connected = await store.CanConnectAsync(ct);
        var migrations = await store.GetMigrationStateAsync(ct);
        var dbStatus = !connected ? "unavailable"
            : migrations.Pending.Count > 0 ? "degraded" : "available";

        var depths = await store.GetQueueDepthsAsync(ctx.OrgId, ct);
        var queueStatus = !connected ? "unavailable"
            : depths.OutboxDeadLetter > 0 || depths.JobsDeadLetter > 0 ? "degraded"
            : depths.OutboxOverdue > 0 ? "degraded" : "available";

        var storage = await store.GetStorageStateAsync(ctx.OrgId, ct);
        var storageStatus = !connected ? "unavailable"
            : storage.UsedBytes > storage.MaxBytes ? "degraded" : "available";

        var service = await store.GetServiceInfoAsync(ct);
        var deployment = await store.GetDeploymentInfoAsync(ct);
        var failures = await store.GetRecentFailuresAsync(ctx.OrgId, FailureCap, ct);

        var overall = dbStatus == "unavailable" || queueStatus == "unavailable" || storageStatus == "unavailable"
            ? "unavailable"
            : dbStatus == "degraded" || queueStatus == "degraded" || storageStatus == "degraded"
                ? "degraded" : "available";

        return Result<OpsHealth>.Ok(new OpsHealth(
            ctx.OrgId,
            overall,
            new OpsDatabaseSection(
                dbStatus, connected, migrations.Applied.Count, migrations.Applied, migrations.Pending,
                connected
                    ? $"{migrations.Applied.Count} applied, {migrations.Pending.Count} pending."
                    : "Database is not reachable; migration state could not be read.",
                connected ? "ops.note.databaseApplied" : "ops.note.databaseUnreachable"),
            new OpsQueuesSection(
                queueStatus,
                depths.OutboxPending, depths.OutboxOverdue, depths.OutboxDeadLetter,
                depths.JobsQueued, depths.JobsRunning, depths.JobsDeadLetter,
                "Live per-organization depths. Outbox and job runners dispatch in the background; dead-letters need operator review.",
                "ops.note.queues"),
            new OpsStorageSection(
                storageStatus, storage.MaxBytes, storage.UsedBytes, storage.FileCount,
                $"Live bytes from stored file metadata vs the configured cap ({storage.FileCount} files).",
                "ops.note.storage"),
            service,
            deployment,
            new OpsBackupSection(
                "unverified",
                null,
                "none",
                "No backup mechanism exists yet (phase 509 NOT_STARTED). Verify with an isolated restore test on a scratch database — never against Dev/prod — then record RPO/RTO and evidence.",
                "ops.note.backupVerification"),
            failures,
            false,
            asOf));
    }
}
