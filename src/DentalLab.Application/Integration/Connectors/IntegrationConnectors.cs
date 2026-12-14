// Batch86: connector contract + the only two implementations.
// FileBased performs real local validation/manifest work and makes no
// external calls. TestAdapter is an explicitly simulated loopback for
// UI/orchestration testing — its results are prefixed SIMULATED and it
// never produces external job ids. No other connector kinds exist:
// CAD/CAM API, DICOM, and live device connectors are blocked (no SDK,
// license, credentials, or hardware) and must not be faked.

using System.Text.Json;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;

namespace DentalLab.Application.Integration.Connectors;

public static class IntegrationCapabilities
{
    public const string PackageExport = "package.export";
    public const string ImportValidate = "import.validate";
    public const string StatusQuery = "status.query";
    public const string ConnectionTest = "connection.test";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        PackageExport, ImportValidate, StatusQuery, ConnectionTest
    };
}

public sealed record ConnectorCheckResult(bool Ok, string Detail, bool Simulated);

public interface IIntegrationConnector
{
    string Kind { get; }
    string Version { get; }
    IReadOnlySet<string> Capabilities { get; }
    bool Simulated { get; }
    Task<Result<ConnectorCheckResult>> CheckAsync(ExternalSystem system, CancellationToken ct = default);
}

public sealed class FileBasedConnector : IIntegrationConnector
{
    public string Kind => nameof(ConnectorKind.FileBased);
    public string Version => "1.0";
    public IReadOnlySet<string> Capabilities => IntegrationCapabilities.All;
    public bool Simulated => false;

    public Task<Result<ConnectorCheckResult>> CheckAsync(ExternalSystem system, CancellationToken ct = default)
    {
        _ = ct;
        var parsed = IntegrationConfigValidator.Validate(system.ConfigJson);
        if (parsed.IsFailure) return Task.FromResult(Result<ConnectorCheckResult>.Fail(parsed.Error));
        return Task.FromResult(Result<ConnectorCheckResult>.Ok(new ConnectorCheckResult(
            true, "Configuration valid; file exchange ready. No external calls were made.", false)));
    }
}

public sealed class TestAdapterConnector : IIntegrationConnector
{
    public string Kind => nameof(ConnectorKind.TestAdapter);
    public string Version => "1.0";
    public IReadOnlySet<string> Capabilities => IntegrationCapabilities.All;
    public bool Simulated => true;

    public Task<Result<ConnectorCheckResult>> CheckAsync(ExternalSystem system, CancellationToken ct = default)
    {
        _ = ct;
        var parsed = IntegrationConfigValidator.Validate(system.ConfigJson);
        if (parsed.IsFailure) return Task.FromResult(Result<ConnectorCheckResult>.Fail(parsed.Error));
        return Task.FromResult(Result<ConnectorCheckResult>.Ok(new ConnectorCheckResult(
            true, "SIMULATED loopback check passed. No external system was contacted.", true)));
    }
}

public static class IntegrationConnectors
{
    public static Result<IIntegrationConnector> Resolve(string kind) => kind switch
    {
        nameof(ConnectorKind.FileBased) => Result<IIntegrationConnector>.Ok(new FileBasedConnector()),
        nameof(ConnectorKind.TestAdapter) => Result<IIntegrationConnector>.Ok(new TestAdapterConnector()),
        _ => Result<IIntegrationConnector>.Fail(Errors.Validation("Unknown connector kind."))
    };

    public static bool Supports(IIntegrationConnector connector, IntegrationJobOperation operation) =>
        connector.Capabilities.Contains(operation switch
        {
            IntegrationJobOperation.ExportPackage => IntegrationCapabilities.PackageExport,
            IntegrationJobOperation.ValidateImport => IntegrationCapabilities.ImportValidate,
            IntegrationJobOperation.TestConnection => IntegrationCapabilities.ConnectionTest,
            IntegrationJobOperation.StatusQuery => IntegrationCapabilities.StatusQuery,
            _ => string.Empty
        });
}

/// <summary>Non-secret configuration gate. Only whitelisted display keys
/// are accepted; any secret-looking key is rejected so credentials can
/// never be smuggled into ordinary configuration records.</summary>
public static class IntegrationConfigValidator
{
    public static readonly IReadOnlySet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "label", "notes", "profile", "defaultUnits"
    };

    private static readonly string[] SecretFragments =
    [
        "password", "passwd", "secret", "token", "apikey", "api-key",
        "privatekey", "private-key", "credential", "accesstoken", "refreshtoken"
    ];

    public static Result<Dictionary<string, string>> Validate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Result<Dictionary<string, string>>.Ok(new Dictionary<string, string>());
        if (json.Length > 2000)
            return Result<Dictionary<string, string>>.Fail(Errors.Validation("Configuration is limited to 2000 characters."));
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException)
        { return Result<Dictionary<string, string>>.Fail(Errors.Validation("Configuration must be a JSON object.")); }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Result<Dictionary<string, string>>.Fail(Errors.Validation("Configuration must be a JSON object."));
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var lower = prop.Name.ToLowerInvariant();
                if (SecretFragments.Any(f => lower.Contains(f, StringComparison.Ordinal)))
                    return Result<Dictionary<string, string>>.Fail(Errors.Validation(
                        $"Configuration key '{prop.Name}' looks like a credential and is not allowed here. Store secrets in the deployment secret mechanism, not in configuration."));
                if (!AllowedKeys.Contains(prop.Name))
                    return Result<Dictionary<string, string>>.Fail(Errors.Validation(
                        $"Unknown configuration key '{prop.Name}'. Allowed: {string.Join(", ", AllowedKeys)}."));
                if (prop.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(prop.Value.GetString()))
                    return Result<Dictionary<string, string>>.Fail(Errors.Validation(
                        $"Configuration key '{prop.Name}' must be a non-empty string."));
                if (prop.Value.GetString()!.Length > 200)
                    return Result<Dictionary<string, string>>.Fail(Errors.Validation(
                        $"Configuration key '{prop.Name}' is limited to 200 characters."));
                map[prop.Name] = prop.Value.GetString()!.Trim();
            }
            return Result<Dictionary<string, string>>.Ok(map);
        }
    }
}
