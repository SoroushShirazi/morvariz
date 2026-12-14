// G48 (fazes 471-480): ops read-model port. Application owns the contract;
// Infrastructure implements it with EF/DatabaseFacade (arch gate: Api and
// Application never touch EntityFramework). All reads are non-destructive and
// never return connection strings, secrets, tokens, or raw stack traces.

namespace DentalLab.Application.Ops.Ports;

public sealed record OpsMigrationState(
    IReadOnlyList<string> Applied,
    IReadOnlyList<string> Pending);

public sealed record OpsQueueDepths(
    int OutboxPending,
    int OutboxOverdue,
    int OutboxDeadLetter,
    int JobsQueued,
    int JobsRunning,
    int JobsDeadLetter);

public sealed record OpsStorageState(
    long MaxBytes,
    long UsedBytes,
    int FileCount);

public sealed record OpsFailure(
    string Kind,
    string Ref,
    string Message,
    DateTimeOffset At);

public sealed record OpsServiceInfo(
    string Service,
    string Version,
    string Environment,
    string Framework,
    DateTimeOffset UtcNow);

public sealed record OpsDeploymentInfo(
    bool WindowsServiceEnabled,
    bool FrontendBundleConfigured);

public interface IOpsStore
{
    Task<bool> CanConnectAsync(CancellationToken ct = default);
    Task<OpsMigrationState> GetMigrationStateAsync(CancellationToken ct = default);
    Task<OpsQueueDepths> GetQueueDepthsAsync(Guid orgId, CancellationToken ct = default);
    Task<OpsStorageState> GetStorageStateAsync(Guid orgId, CancellationToken ct = default);
    Task<IReadOnlyList<OpsFailure>> GetRecentFailuresAsync(Guid orgId, int take, CancellationToken ct = default);
    Task<OpsServiceInfo> GetServiceInfoAsync(CancellationToken ct = default);
    Task<OpsDeploymentInfo> GetDeploymentInfoAsync(CancellationToken ct = default);
}
