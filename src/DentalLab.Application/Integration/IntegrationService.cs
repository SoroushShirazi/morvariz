// Batch86: external-system registry. Registration is curation, not
// connectivity — LastSuccess/LastFailure derive ONLY from actual job
// executions. Disabling never erases history. Blind 404s cross-org.

using DentalLab.Application.Audit;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Connectors;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Integration;

public sealed record ExternalSystemDetails(
    Guid ConnectorId, string Name, string? Vendor, string Category,
    string ConnectorKind, string ConnectorVersion, IReadOnlyList<string> Capabilities,
    string? ConfigJson, int ConfigVersion, string AuthMethod, string? CredentialRef,
    Guid? EquipmentId, string Status,
    DateTimeOffset? LastSuccessAtUtc, DateTimeOffset? LastFailureAtUtc, string? LastError,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class IntegrationService(
    IExternalSystemStore systems,
    IIntegrationJobStore jobs,
    IEquipmentStore equipment,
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

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<ExternalSystemDetails>>> SearchAsync(
        MembershipContext ctx, string? query, string? category, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<IReadOnlyList<ExternalSystemDetails>>.Fail(Errors.Forbidden());
        query = BlankToNull(query);
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<ExternalSystemDetails>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        ExternalSystemCategory? c = null;
        if (BlankToNull(category) is not null)
        {
            if (!Enum.TryParse<ExternalSystemCategory>(category, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                return Result<IReadOnlyList<ExternalSystemDetails>>.Fail(Errors.Validation("Unknown system category."));
            c = parsed;
        }
        ConnectorStatus? s = null;
        if (BlankToNull(status) is not null)
        {
            if (!Enum.TryParse<ConnectorStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                return Result<IReadOnlyList<ExternalSystemDetails>>.Fail(Errors.Validation("Unknown connector status."));
            s = parsed;
        }
        var rows = await systems.SearchAsync(ctx.OrgId, query, c, s, 50, ct);
        return Result<IReadOnlyList<ExternalSystemDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ExternalSystemDetails>> GetAsync(
        MembershipContext ctx, Guid connectorId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<ExternalSystemDetails>.Fail(Errors.Forbidden());
        var row = await systems.GetAsync(connectorId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExternalSystemDetails>.Fail(Errors.NotFound("connector", connectorId.ToString()));
        return Result<ExternalSystemDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ExternalSystemDetails>> RegisterAsync(
        MembershipContext ctx, string name, string? vendor, string category, string kind,
        string? configJson, string? authMethod, string? credentialRef, Guid? equipmentId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage")) return Result<ExternalSystemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ExternalSystemDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Name is required (2-200 characters)."));
        vendor = BlankToNull(vendor);
        if (vendor is not null && vendor.Length > 200)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Vendor is limited to 200 characters."));
        if (!Enum.TryParse<ExternalSystemCategory>(category, ignoreCase: true, out var cat) || !Enum.IsDefined(cat))
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Unknown system category."));
        var connector = IntegrationConnectors.Resolve((kind ?? string.Empty).Trim());
        if (connector.IsFailure) return Result<ExternalSystemDetails>.Fail(connector.Error);
        var parsed = IntegrationConfigValidator.Validate(configJson);
        if (parsed.IsFailure) return Result<ExternalSystemDetails>.Fail(parsed.Error);
        authMethod = BlankToNull(authMethod) ?? "None";
        if (authMethod is not ("None" or "CredentialReference"))
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Auth method must be None or CredentialReference."));
        credentialRef = BlankToNull(credentialRef);
        if (authMethod == "CredentialReference")
        {
            if (credentialRef is null || !System.Text.RegularExpressions.Regex.IsMatch(credentialRef, @"^[A-Za-z0-9_.\-]{1,200}$"))
                return Result<ExternalSystemDetails>.Fail(Errors.Validation(
                    "Credential reference is required with CredentialReference auth (a reference name, 1-200 chars: letters, digits, _ . -). It must never be a secret value."));
        }
        else if (credentialRef is not null)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Credential reference requires CredentialReference auth."));
        if (equipmentId.HasValue)
        {
            var eq = await equipment.GetAsync(equipmentId.Value, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result<ExternalSystemDetails>.Fail(Errors.NotFound("equipment", equipmentId.Value.ToString()));
        }
        if (await systems.GetByNameAsync(ctx.OrgId, name, ct) is not null)
            return Result<ExternalSystemDetails>.Fail(Errors.Conflict($"A connector named '{name}' already exists."));
        var row = new ExternalSystem
        {
            ConnectorId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Name = name,
            Vendor = vendor,
            Category = cat,
            ConnectorKind = Enum.Parse<ConnectorKind>(connector.Value.Kind),
            ConnectorVersion = connector.Value.Version,
            Capabilities = string.Join(",", connector.Value.Capabilities.OrderBy(c => c)),
            ConfigJson = BlankToNull(configJson),
            ConfigVersion = 1,
            AuthMethod = authMethod,
            CredentialRef = credentialRef,
            EquipmentId = equipmentId,
            Status = ConnectorStatus.Enabled,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await systems.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExternalSystemDetails>.Fail(Errors.Conflict($"A connector named '{name}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.connector.registered",
            "connector", row.ConnectorId.ToString(), "success", detail: $"{row.ConnectorKind} {row.ConnectorVersion}", ct: ct);
        return Result<ExternalSystemDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ExternalSystemDetails>> UpdateAsync(
        MembershipContext ctx, Guid connectorId, string name, string? vendor, string category,
        string? configJson, string authMethod, string? credentialRef, Guid? equipmentId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage")) return Result<ExternalSystemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ExternalSystemDetails>.Fail(writable.Error);
        var row = await systems.GetAsync(connectorId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExternalSystemDetails>.Fail(Errors.NotFound("connector", connectorId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Name is required (2-200 characters)."));
        vendor = BlankToNull(vendor);
        if (vendor is not null && vendor.Length > 200)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Vendor is limited to 200 characters."));
        if (!Enum.TryParse<ExternalSystemCategory>(category, ignoreCase: true, out var cat) || !Enum.IsDefined(cat))
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Unknown system category."));
        var parsed = IntegrationConfigValidator.Validate(configJson);
        if (parsed.IsFailure) return Result<ExternalSystemDetails>.Fail(parsed.Error);
        authMethod = BlankToNull(authMethod) ?? "None";
        if (authMethod is not ("None" or "CredentialReference"))
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Auth method must be None or CredentialReference."));
        credentialRef = BlankToNull(credentialRef);
        if (authMethod == "CredentialReference")
        {
            if (credentialRef is null || !System.Text.RegularExpressions.Regex.IsMatch(credentialRef, @"^[A-Za-z0-9_.\-]{1,200}$"))
                return Result<ExternalSystemDetails>.Fail(Errors.Validation(
                    "Credential reference is required with CredentialReference auth (a reference name, never a secret value)."));
        }
        else if (credentialRef is not null)
            return Result<ExternalSystemDetails>.Fail(Errors.Validation("Credential reference requires CredentialReference auth."));
        if (equipmentId.HasValue)
        {
            var eq = await equipment.GetAsync(equipmentId.Value, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result<ExternalSystemDetails>.Fail(Errors.NotFound("equipment", equipmentId.Value.ToString()));
        }
        if (!string.Equals(row.Name, name, StringComparison.Ordinal)
            && await systems.GetByNameAsync(ctx.OrgId, name, ct) is not null)
            return Result<ExternalSystemDetails>.Fail(Errors.Conflict($"A connector named '{name}' already exists."));
        row.Name = name;
        row.Vendor = vendor;
        row.Category = cat;
        var newConfig = BlankToNull(configJson);
        if (!string.Equals(row.ConfigJson, newConfig, StringComparison.Ordinal)) row.ConfigVersion++;
        row.ConfigJson = newConfig;
        row.AuthMethod = authMethod;
        row.CredentialRef = credentialRef;
        row.EquipmentId = equipmentId;
        await systems.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExternalSystemDetails>.Fail(Errors.Conflict("Connector changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.connector.updated",
            "connector", row.ConnectorId.ToString(), "success", detail: $"config v{row.ConfigVersion}", ct: ct);
        return Result<ExternalSystemDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ExternalSystemDetails>> SetStatusAsync(
        MembershipContext ctx, Guid connectorId, bool enable, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.revoke")) return Result<ExternalSystemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ExternalSystemDetails>.Fail(writable.Error);
        var row = await systems.GetAsync(connectorId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExternalSystemDetails>.Fail(Errors.NotFound("connector", connectorId.ToString()));
        row.Status = enable ? ConnectorStatus.Enabled : ConnectorStatus.Disabled;
        await systems.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExternalSystemDetails>.Fail(Errors.Conflict("Connector changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            enable ? "integration.connector.enabled" : "integration.connector.disabled",
            "connector", row.ConnectorId.ToString(), "success", ct: ct);
        return Result<ExternalSystemDetails>.Ok(ToDetails(row));
    }

    /// <summary>Safe connection verification (no actuation, no external calls
    /// for the shipped connectors). Records a job row and stamps the
    /// connector's last-exchange evidence.</summary>
    public async Task<Result<IntegrationJobDetails>> TestConnectionAsync(
        MembershipContext ctx, Guid connectorId, string? idempotencyKey = null, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage")) return Result<IntegrationJobDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IntegrationJobDetails>.Fail(writable.Error);
        var row = await systems.GetAsync(connectorId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<IntegrationJobDetails>.Fail(Errors.NotFound("connector", connectorId.ToString()));
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? $"test-{Guid.NewGuid():N}" : idempotencyKey.Trim();
        if (key.Length > 100)
            return Result<IntegrationJobDetails>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
        var existing = await jobs.GetByKeyAsync(ctx.OrgId, key, ct);
        if (existing is not null) return Result<IntegrationJobDetails>.Ok(await ToJobDetailsAsync(existing, ct));
        if (row.Status == ConnectorStatus.Disabled)
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict("The connector is disabled; enable it before testing."));
        var connector = IntegrationConnectors.Resolve(row.ConnectorKind.ToString());
        if (connector.IsFailure) return Result<IntegrationJobDetails>.Fail(connector.Error);
        if (!IntegrationConnectors.Supports(connector.Value, IntegrationJobOperation.TestConnection))
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict("This connector does not declare connection testing."));
        var job = NewJob(ctx, row, IntegrationJobOperation.TestConnection, key);
        await jobs.AddAsync(job, ct);
        var outcome = await connector.Value.CheckAsync(row, ct);
        Finalize(job, outcome.IsSuccess, outcome.IsSuccess
            ? (connector.Value.Simulated ? "SIMULATED: " : "") + outcome.Value.Detail
            : outcome.Error.Message);
        Stamp(row, outcome.IsSuccess, outcome.IsSuccess ? null : outcome.Error.Message);
        await systems.UpdateAsync(row, ct);
        await jobs.UpdateAsync(job, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            var replay = await jobs.GetByKeyAsync(ctx.OrgId, key, ct);
            if (replay is not null) return Result<IntegrationJobDetails>.Ok(await ToJobDetailsAsync(replay, ct));
            return Result<IntegrationJobDetails>.Fail(Errors.Conflict("Test changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.connector.tested",
            "connector", row.ConnectorId.ToString(), outcome.IsSuccess ? "success" : "failure", ct: ct);
        return Result<IntegrationJobDetails>.Ok(await ToJobDetailsAsync(job, ct));
    }

    internal static IntegrationJob NewJob(MembershipContext ctx, ExternalSystem row,
        IntegrationJobOperation operation, string key) => new()
    {
        JobId = Guid.NewGuid(),
        OrgId = ctx.OrgId,
        ConnectorId = row.ConnectorId,
        ConnectorVersion = row.ConnectorVersion,
        Operation = operation,
        IdempotencyKey = key,
        Status = IntegrationJobStatus.Queued,
        AttemptCount = 0,
        CreatedByMembershipId = ctx.MembershipId,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    internal static void Finalize(IntegrationJob job, bool ok, string summary)
    {
        var now = DateTimeOffset.UtcNow;
        job.StartedAtUtc ??= now;
        job.AttemptCount++;
        job.Status = ok ? IntegrationJobStatus.Succeeded : IntegrationJobStatus.Failed;
        job.ResultSummary = ok ? summary : null;
        job.LastError = ok ? null : Truncate(summary);
        job.CompletedAtUtc = now;
    }

    internal static void Stamp(ExternalSystem row, bool ok, string? error)
    {
        var now = DateTimeOffset.UtcNow;
        if (ok) row.LastSuccessAtUtc = now;
        else
        {
            row.LastFailureAtUtc = now;
            row.LastError = error is null ? null : Truncate(error);
        }
    }

    internal static string Truncate(string v) => v.Length > 500 ? v[..500] : v;

    internal async Task<IntegrationJobDetails> ToJobDetailsAsync(IntegrationJob j, CancellationToken ct)
    {
        var sys = await systems.GetAsync(j.ConnectorId, ct);
        return new IntegrationJobDetails(
            j.JobId, j.ConnectorId, sys is not null && sys.OrgId == j.OrgId ? sys.Name : "?",
            sys?.ConnectorKind.ToString() ?? "?", j.Operation.ToString(), j.Status.ToString(),
            j.AttemptCount, j.LastError, j.ExternalJobId, j.ResultSummary,
            j.CaseId, j.PackageId, j.AssetId, j.HandoffId,
            j.CreatedByMembershipId, j.CreatedAtUtc, j.StartedAtUtc, j.CompletedAtUtc);
    }

    internal static ExternalSystemDetails ToDetails(ExternalSystem s) => new(
        s.ConnectorId, s.Name, s.Vendor, s.Category.ToString(), s.ConnectorKind.ToString(),
        s.ConnectorVersion, s.Capabilities.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
        s.ConfigJson, s.ConfigVersion, s.AuthMethod, s.CredentialRef, s.EquipmentId,
        s.Status.ToString(), s.LastSuccessAtUtc, s.LastFailureAtUtc, s.LastError,
        s.CreatedByMembershipId, s.CreatedAtUtc);
}
