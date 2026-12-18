// Module 08: CAPA settings, configurable classification catalog and versioned
// risk models. Default catalog entries are real persisted configuration; risk
// models stay explicit about scales, calculation, thresholds and limitations.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed class CapaCatalogService(
    ICapaStore store,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<CapaSettingsView>> GetSettingsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read") && !ctx.Has("capa.manage")) return Result<CapaSettingsView>.Fail(Errors.Forbidden());
        var row = await store.GetSettingsAsync(ctx.OrgId, ct);
        return Result<CapaSettingsView>.Ok(row is null ? DefaultSettingsView() : ToView(row));
    }

    public async Task<Result<CapaSettingsView>> UpdateSettingsAsync(
        MembershipContext ctx, CapaSettingsInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaSettingsView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaSettingsView>.Fail(writable.Error);
        var row = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (row is null) return await CreateSettingsAsync(ctx, input, ct);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaSettingsView>.Fail(Errors.Conflict("CAPA settings changed concurrently; refresh and retry."));
        if (input.ContainmentReviewIntervalDays is < 1 or > 365)
            return Result<CapaSettingsView>.Fail(Errors.Validation("Containment review interval must be 1-365 days."));
        if (input.Enabled.HasValue) row.Enabled = input.Enabled.Value;
        if (input.AdvancedRcaEnabled.HasValue) row.AdvancedRcaEnabled = input.AdvancedRcaEnabled.Value;
        if (input.MandatoryRootCauseReview.HasValue) row.MandatoryRootCauseReview = input.MandatoryRootCauseReview.Value;
        if (input.RequireActionApproval.HasValue) row.RequireActionApproval = input.RequireActionApproval.Value;
        if (input.RequireEffectivenessVerification.HasValue) row.RequireEffectivenessVerification = input.RequireEffectivenessVerification.Value;
        if (input.RecurrenceMonitoringEnabled.HasValue) row.RecurrenceMonitoringEnabled = input.RecurrenceMonitoringEnabled.Value;
        if (input.AnalyticsEnabled.HasValue) row.AnalyticsEnabled = input.AnalyticsEnabled.Value;
        if (input.RequireIndependentRootCauseReview.HasValue) row.RequireIndependentRootCauseReview = input.RequireIndependentRootCauseReview.Value;
        if (input.RequireIndependentEffectivenessVerification.HasValue) row.RequireIndependentEffectivenessVerification = input.RequireIndependentEffectivenessVerification.Value;
        if (input.ContainmentReviewIntervalDays.HasValue) row.ContainmentReviewIntervalDays = input.ContainmentReviewIntervalDays.Value;
        row.UpdatedAtUtc = clock.UtcNow;
        row.UpdatedByMembershipId = ctx.MembershipId;
        await store.UpdateSettingsAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CapaSettingsView>.Fail(Errors.Conflict("CAPA settings changed concurrently; refresh and retry.")); }
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.settings.updated", "capa-settings", ctx.OrgId, null, ct);
        return Result<CapaSettingsView>.Ok(ToView(row));
    }

    private async Task<Result<CapaSettingsView>> CreateSettingsAsync(
        MembershipContext ctx, CapaSettingsInput input, CancellationToken ct)
    {
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, null))
            return Result<CapaSettingsView>.Fail(Errors.Conflict("CAPA settings row version does not match; refresh and retry."));
        if (input.ContainmentReviewIntervalDays is < 1 or > 365)
            return Result<CapaSettingsView>.Fail(Errors.Validation("Containment review interval must be 1-365 days."));
        var now = clock.UtcNow;
        var row = new CapaSettings
        {
            OrgId = ctx.OrgId, Enabled = input.Enabled ?? true,
            AdvancedRcaEnabled = input.AdvancedRcaEnabled ?? true,
            MandatoryRootCauseReview = input.MandatoryRootCauseReview ?? true,
            RequireActionApproval = input.RequireActionApproval ?? true,
            RequireEffectivenessVerification = input.RequireEffectivenessVerification ?? true,
            RecurrenceMonitoringEnabled = input.RecurrenceMonitoringEnabled ?? true,
            AnalyticsEnabled = input.AnalyticsEnabled ?? true,
            RequireIndependentRootCauseReview = input.RequireIndependentRootCauseReview ?? true,
            RequireIndependentEffectivenessVerification = input.RequireIndependentEffectivenessVerification ?? true,
            ContainmentReviewIntervalDays = input.ContainmentReviewIntervalDays ?? 30,
            UpdatedAtUtc = now, UpdatedByMembershipId = ctx.MembershipId
        };
        await store.AddSettingsAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.settings.created", "capa-settings", ctx.OrgId, null, ct);
        return Result<CapaSettingsView>.Ok(ToView(row));
    }

    public async Task<Result<IReadOnlyList<CapaClassificationView>>> ListClassificationsAsync(
        MembershipContext ctx, bool activeOnly = false, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read") && !ctx.Has("capa.manage")) return Result<IReadOnlyList<CapaClassificationView>>.Fail(Errors.Forbidden());
        var rows = await EnsureDefaultsAsync(ctx, ct);
        if (activeOnly) rows = rows.Where(r => r.IsActive).ToList();
        return Result<IReadOnlyList<CapaClassificationView>>.Ok(rows.Select(ToView).ToList());
    }

    private async Task<List<CapaClassification>> EnsureDefaultsAsync(MembershipContext ctx, CancellationToken ct)
    {
        var rows = await store.ListClassificationsAsync(ctx.OrgId, false, ct);
        if (rows.Count > 0) return rows;
        var now = clock.UtcNow;
        foreach (var d in CapaDefaults.Classifications)
        {
            rows.Add(new CapaClassification
            {
                ClassificationId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = d.Code, Name = d.Name,
                Description = d.Description, DefaultPriority = d.DefaultPriority, IsActive = true,
                SortOrder = d.SortOrder, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        foreach (var row in rows) await store.AddClassificationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.classifications.defaults-created",
            "capa-classification", ctx.OrgId, $"{rows.Count} defaults", ct);
        return rows;
    }

    private async Task<List<CapaClassification>> EnsureDefaultsReadOnlyAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (ctx.Has("capa.settings.manage")) return await EnsureDefaultsAsync(ctx, ct);
        var rows = await store.ListClassificationsAsync(ctx.OrgId, false, ct);
        return rows;
    }

    public async Task<Result<CapaClassificationView>> CreateClassificationAsync(
        MembershipContext ctx, CapaClassificationInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaClassificationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaClassificationView>.Fail(writable.Error);
        var code = NormalizeCode(input.Code);
        if (code.Length is < 2 or > 64 || !code.All(c => char.IsLetterOrDigit(c) || c is '-' or '_'))
            return Result<CapaClassificationView>.Fail(Errors.Validation("Classification code must be 2-64 letters, digits, hyphen or underscore."));
        var name = CapaSupport.Trim(input.Name);
        if (name.Length is < 2 or > 120) return Result<CapaClassificationView>.Fail(Errors.Validation("Classification name is required (2-120 characters)."));
        if (await store.GetClassificationByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<CapaClassificationView>.Fail(Errors.Conflict("A classification with this code already exists."));
        var priority = CapaSupport.NormalizePriorityOrNull(input.DefaultPriority);
        if (CapaSupport.BlankToNull(input.DefaultPriority) is not null && priority is null)
            return Result<CapaClassificationView>.Fail(Errors.Validation("Default priority must be Low, Medium, High or Urgent."));
        var now = clock.UtcNow;
        var row = new CapaClassification
        {
            ClassificationId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = CapaSupport.BlankToNull(input.Description), DefaultPriority = priority,
            IsActive = input.IsActive ?? true, SortOrder = input.SortOrder ?? 100,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddClassificationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.classification.created", "capa-classification", row.ClassificationId, code, ct);
        return Result<CapaClassificationView>.Ok(ToView(row));
    }

    public async Task<Result<CapaClassificationView>> UpdateClassificationAsync(
        MembershipContext ctx, Guid classificationId, CapaClassificationInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaClassificationView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaClassificationView>.Fail(writable.Error);
        var row = await store.GetClassificationAsync(ctx.OrgId, classificationId, ct);
        if (row is null) return Result<CapaClassificationView>.Fail(Errors.NotFound("capa-classification", classificationId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaClassificationView>.Fail(Errors.Conflict("Classification changed concurrently; refresh and retry."));
        var code = NormalizeCode(input.Code);
        if (code.Length is < 2 or > 64) return Result<CapaClassificationView>.Fail(Errors.Validation("Classification code must be 2-64 characters."));
        if (!string.Equals(code, row.Code, StringComparison.OrdinalIgnoreCase)
            && await store.GetClassificationByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<CapaClassificationView>.Fail(Errors.Conflict("A classification with this code already exists."));
        var name = CapaSupport.Trim(input.Name);
        if (name.Length is < 2 or > 120) return Result<CapaClassificationView>.Fail(Errors.Validation("Classification name is required (2-120 characters)."));
        var priority = CapaSupport.NormalizePriorityOrNull(input.DefaultPriority);
        if (CapaSupport.BlankToNull(input.DefaultPriority) is not null && priority is null)
            return Result<CapaClassificationView>.Fail(Errors.Validation("Default priority must be Low, Medium, High or Urgent."));
        row.Code = code; row.Name = name; row.Description = CapaSupport.BlankToNull(input.Description);
        row.DefaultPriority = priority; row.IsActive = input.IsActive ?? row.IsActive;
        row.SortOrder = input.SortOrder ?? row.SortOrder; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateClassificationAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CapaClassificationView>.Fail(Errors.Conflict("Classification changed concurrently; refresh and retry.")); }
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.classification.updated", "capa-classification", row.ClassificationId, code, ct);
        return Result<CapaClassificationView>.Ok(ToView(row));
    }

    // ---- Risk models ----
    public async Task<Result<IReadOnlyList<CapaRiskModelView>>> ListRiskModelsAsync(
        MembershipContext ctx, bool activeOnly = false, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read") && !ctx.Has("capa.manage")) return Result<IReadOnlyList<CapaRiskModelView>>.Fail(Errors.Forbidden());
        var rows = await store.ListRiskModelsAsync(ctx.OrgId, activeOnly, ct);
        if (rows.Count == 0) rows = await EnsureDefaultRiskModelsAsync(ctx, ct);
        if (activeOnly) rows = rows.Where(r => r.IsActive).ToList();
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Where(r => r.ApprovedByMembershipId.HasValue)
            .Select(r => r.ApprovedByMembershipId!.Value).ToList(), ct);
        return Result<IReadOnlyList<CapaRiskModelView>>.Ok(rows.Select(r => ToView(r, names)).ToList());
    }

    private async Task<List<CapaRiskModel>> EnsureDefaultRiskModelsAsync(MembershipContext ctx, CancellationToken ct)
    {
        var rows = await store.ListRiskModelsAsync(ctx.OrgId, false, ct);
        if (rows.Count > 0) return rows;
        var now = clock.UtcNow;
        var qualitative = new CapaRiskModel
        {
            RiskModelId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = "qualitative-default",
            Name = "Qualitative risk classification", Description = "Organization-defined qualitative risk category.",
            Method = CapaRiskMethods.Qualitative,
            ConfigurationJson = CapaSupport.Serialize(new CapaRiskModelConfigurationView(
                [new RiskDimensionView("category", "Risk classification",
                    [new("Low", "Low", 1), new("Moderate", "Moderate", 2), new("High", "High", 3), new("Critical", "Critical", 4)])],
                [])),
            Limitations = "Qualitative classification only; no arithmetic score is calculated.",
            Version = 1, IsActive = false, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var matrix = new CapaRiskModel
        {
            RiskModelId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = "severity-likelihood-default",
            Name = "Severity x likelihood risk matrix", Description = "Four-level ordinal matrix with configurable thresholds.",
            Method = CapaRiskMethods.RiskMatrix,
            ConfigurationJson = CapaSupport.Serialize(new CapaRiskModelConfigurationView(
                [
                    new RiskDimensionView("severity", "Severity", [new("Minor", "Minor", 1), new("Moderate", "Moderate", 2), new("Major", "Major", 3), new("Critical", "Critical", 4)]),
                    new RiskDimensionView("likelihood", "Likelihood", [new("Rare", "Rare", 1), new("Unlikely", "Unlikely", 2), new("Possible", "Possible", 3), new("Likely", "Likely", 4)])
                ],
                [new("Low", 1m, 4m), new("Moderate", 5m, 8m), new("High", 9m, 12m), new("Critical", 13m, 16m)])),
            Limitations = "Ordinal severity x likelihood product (1-16), organization-configured thresholds; not a probability or industry-standard score.",
            Version = 1, IsActive = false, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddRiskModelAsync(qualitative, ct);
        await store.AddRiskModelAsync(matrix, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-models.defaults-created", "capa-risk-model", ctx.OrgId, "2 defaults", ct);
        rows.Add(qualitative); rows.Add(matrix);
        return rows;
    }

    public async Task<Result<CapaRiskModelView>> CreateRiskModelAsync(
        MembershipContext ctx, CapaRiskModelInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaRiskModelView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskModelView>.Fail(writable.Error);
        var code = NormalizeCode(input.Code);
        if (code.Length is < 2 or > 64) return Result<CapaRiskModelView>.Fail(Errors.Validation("Risk model code is required (2-64 characters)."));
        if (await store.GetRiskModelByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<CapaRiskModelView>.Fail(Errors.Conflict("A risk model with this code already exists."));
        var (normalized, configError) = NormalizeRiskConfig(input);
        if (configError is not null) return Result<CapaRiskModelView>.Fail(configError);
        var now = clock.UtcNow;
        var row = new CapaRiskModel
        {
            RiskModelId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code,
            Name = CapaSupport.Trim(input.Name), Description = CapaSupport.BlankToNull(input.Description),
            Method = normalized.Method, ConfigurationJson = CapaSupport.Serialize(normalized.Configuration),
            Limitations = CapaSupport.BlankToNull(input.Limitations), Version = 1, IsActive = false,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddRiskModelAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-model.created", "capa-risk-model", row.RiskModelId, row.Code, ct);
        return Result<CapaRiskModelView>.Ok(ToView(row, new Dictionary<Guid, string>()));
    }

    public async Task<Result<CapaRiskModelView>> UpdateRiskModelAsync(
        MembershipContext ctx, Guid riskModelId, CapaRiskModelInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaRiskModelView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskModelView>.Fail(writable.Error);
        var existing = await store.GetRiskModelAsync(ctx.OrgId, riskModelId, ct);
        if (existing is null) return Result<CapaRiskModelView>.Fail(Errors.NotFound("capa-risk-model", riskModelId.ToString()));
        var code = NormalizeCode(input.Code);
        if (!string.Equals(code, existing.Code, StringComparison.OrdinalIgnoreCase))
            return Result<CapaRiskModelView>.Fail(Errors.Validation("A risk model version keeps its stable code; create a new model for a new code."));
        var (normalized, configError) = NormalizeRiskConfig(input);
        if (configError is not null) return Result<CapaRiskModelView>.Fail(configError);
        var all = await store.ListRiskModelsAsync(ctx.OrgId, false, ct);
        var nextVersion = all.Where(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Version).DefaultIfEmpty(0).Max() + 1;
        var now = clock.UtcNow;
        var row = new CapaRiskModel
        {
            RiskModelId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = existing.Code,
            Name = CapaSupport.Trim(input.Name), Description = CapaSupport.BlankToNull(input.Description),
            Method = normalized.Method, ConfigurationJson = CapaSupport.Serialize(normalized.Configuration),
            Limitations = CapaSupport.BlankToNull(input.Limitations), Version = nextVersion, IsActive = false,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddRiskModelAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-model.version-created", "capa-risk-model", row.RiskModelId, $"{row.Code}:v{row.Version}", ct);
        return Result<CapaRiskModelView>.Ok(ToView(row, new Dictionary<Guid, string>()));
    }

    public async Task<Result<CapaRiskModelView>> ApproveRiskModelAsync(
        MembershipContext ctx, Guid riskModelId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.settings.manage")) return Result<CapaRiskModelView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRiskModelView>.Fail(writable.Error);
        var row = await store.GetRiskModelAsync(ctx.OrgId, riskModelId, ct);
        if (row is null) return Result<CapaRiskModelView>.Fail(Errors.NotFound("capa-risk-model", riskModelId.ToString()));
        if (row.ApprovedAtUtc.HasValue) return Result<CapaRiskModelView>.Ok(ToView(row, await store.GetMemberNamesAsync(ctx.OrgId, [row.ApprovedByMembershipId ?? Guid.Empty], ct)));
        var config = CapaSupport.Deserialize<CapaRiskModelConfigurationView>(row.ConfigurationJson);
        if (config is null) return Result<CapaRiskModelView>.Fail(Errors.Validation("Risk model configuration is missing or malformed."));
        var validation = CapaRiskEngine.ValidateConfiguration(row.Method, config);
        if (validation.IsFailure) return Result<CapaRiskModelView>.Fail(validation.Error);
        if (row.Method != CapaRiskMethods.Qualitative && string.IsNullOrWhiteSpace(row.Limitations))
            return Result<CapaRiskModelView>.Fail(Errors.Validation("Numeric risk models require documented limitations before approval."));
        var all = await store.ListRiskModelsAsync(ctx.OrgId, false, ct);
        foreach (var old in all.Where(m => m.RiskModelId != row.RiskModelId
                     && string.Equals(m.Code, row.Code, StringComparison.OrdinalIgnoreCase) && m.IsActive))
        {
            old.IsActive = false; old.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateRiskModelAsync(old, ct);
        }
        row.IsActive = true; row.ApprovedByMembershipId = ctx.MembershipId; row.ApprovedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRiskModelAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.risk-model.approved", "capa-risk-model", row.RiskModelId, $"{row.Code}:v{row.Version}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaRiskModelView>.Ok(ToView(row, names));
    }

    private static (CapaRiskModelInput Normalized, Error? Error) NormalizeRiskConfig(CapaRiskModelInput input)
    {
        var method = CapaRiskMethods.All.FirstOrDefault(m => string.Equals(m, input.Method?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (method is null) return (input, Errors.Validation("Unknown risk model method (Qualitative, RiskMatrix, ThreeFactor)."));
        var name = CapaSupport.Trim(input.Name);
        if (name.Length is < 2 or > 160) return (input, Errors.Validation("Risk model name is required (2-160 characters)."));
        if (input.Configuration is null) return (input, Errors.Validation("Risk model configuration is required."));
        var config = new CapaRiskModelConfigurationView(input.Configuration.Dimensions ?? [], input.Configuration.Thresholds ?? []);
        var validation = CapaRiskEngine.ValidateConfiguration(method, config);
        if (validation.IsFailure) return (input, validation.Error);
        if (CapaSupport.BlankToNull(input.Limitations) is { Length: > 1000 })
            return (input, Errors.Validation("Limitations are limited to 1000 characters."));
        return (input with { Method = method, Configuration = config }, null);
    }

    private static string NormalizeCode(string? code) => (code ?? string.Empty).Trim();

    private static CapaSettingsView DefaultSettingsView() => new(
        true, true, true, true, true, true, true, true, true, 30, DateTimeOffset.UnixEpoch, string.Empty);

    private static CapaSettingsView ToView(CapaSettings s) => new(
        s.Enabled, s.AdvancedRcaEnabled, s.MandatoryRootCauseReview, s.RequireActionApproval,
        s.RequireEffectivenessVerification, s.RecurrenceMonitoringEnabled, s.AnalyticsEnabled,
        s.RequireIndependentRootCauseReview, s.RequireIndependentEffectivenessVerification,
        s.ContainmentReviewIntervalDays, s.UpdatedAtUtc, RowVersionCodec.ToToken(s.RowVersion) ?? string.Empty);

    private static CapaClassificationView ToView(CapaClassification c) => new(
        c.ClassificationId, c.Code, c.Name, c.Description, c.DefaultPriority, c.IsActive,
        c.SortOrder, c.UpdatedAtUtc, RowVersionCodec.ToToken(c.RowVersion) ?? string.Empty);

    private static CapaRiskModelView ToView(CapaRiskModel m, IReadOnlyDictionary<Guid, string> names) => new(
        m.RiskModelId, m.Code, m.Name, m.Description, m.Method,
        CapaSupport.Deserialize<CapaRiskModelConfigurationView>(m.ConfigurationJson)
            ?? new CapaRiskModelConfigurationView([], []),
        m.Limitations, m.Version, m.IsActive, m.ApprovedByMembershipId,
        m.ApprovedByMembershipId.HasValue ? names.GetValueOrDefault(m.ApprovedByMembershipId.Value) : null,
        m.ApprovedAtUtc, m.CreatedByMembershipId, m.CreatedAtUtc, m.UpdatedAtUtc,
        RowVersionCodec.ToToken(m.RowVersion) ?? string.Empty);
}
