// Phase 29: Control Tower use cases. Authorization and scope resolution live
// here; aggregation lives in the infrastructure port. Metrics are read live
// from source tables (no projection), so freshness is reported as such.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using System.Text;

namespace DentalLab.Application.ProductionControl;

public sealed class ProductionControlService(
    IProductionControlQueries queries,
    IOrganizationStore orgs,
    IClock clock)
{
    public const string DefinitionVersion = "ct-metrics-v1";
    public const string DataSource = "live-source-tables";
    public const string RefreshMode = "on-request";
    public const int DefaultDueSoonDays = 3;
    public const int DefaultPeriodDays = 30;

    public async Task<Result<ProductionControlOverview>> GetOverviewAsync(
        MembershipContext ctx, Guid? branchId, int dueSoonDays, int days,
        CancellationToken ct = default)
    {
        var scope = await ResolveAsync(ctx, branchId, dueSoonDays, days, ct);
        if (scope.IsFailure) return Result<ProductionControlOverview>.Fail(scope.Error);
        var overview = await queries.GetOverviewAsync(scope.Value, ct);
        return Result<ProductionControlOverview>.Ok(overview);
    }

    public async Task<Result<ControlWorkItemPage>> ListWorkItemsAsync(
        MembershipContext ctx, string? state, string? search, Guid? branchId,
        int dueSoonDays, int days, int page, int pageSize, CancellationToken ct = default)
    {
        var scope = await ResolveAsync(ctx, branchId, dueSoonDays, days, ct);
        if (scope.IsFailure) return Result<ControlWorkItemPage>.Fail(scope.Error);
        var normalized = (state ?? "waiting").Trim().ToLowerInvariant();
        if (!States.Contains(normalized, StringComparer.Ordinal))
            return Result<ControlWorkItemPage>.Fail(Errors.Validation(
                "State must be open, waiting, active, blocked, overdue, dueSoon, unassigned, rework or completed."));
        var result = await queries.ListWorkItemsAsync(
            scope.Value, normalized, string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Math.Clamp(page, 1, 10_000), Math.Clamp(pageSize, 1, 100), ct);
        return Result<ControlWorkItemPage>.Ok(result);
    }

    public async Task<Result<ControlCasePage>> ListCasesAsync(
        MembershipContext ctx, string? state, string? search, Guid? branchId,
        int page, int pageSize, CancellationToken ct = default)
    {
        var scope = await ResolveAsync(ctx, branchId, DefaultDueSoonDays, DefaultPeriodDays, ct);
        if (scope.IsFailure) return Result<ControlCasePage>.Fail(scope.Error);
        var normalized = (state ?? "active").Trim();
        if (!normalized.Equals("active", StringComparison.OrdinalIgnoreCase)
            && !normalized.Equals("overdue", StringComparison.OrdinalIgnoreCase))
            return Result<ControlCasePage>.Fail(Errors.Validation("Case state must be active or overdue."));
        var result = await queries.ListCasesAsync(
            scope.Value, normalized.ToLowerInvariant(),
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Math.Clamp(page, 1, 10_000), Math.Clamp(pageSize, 1, 100), ct);
        return Result<ControlCasePage>.Ok(result);
    }

    public static readonly string[] States =
        ["open", "waiting", "active", "blocked", "overdue", "dueSoon", "unassigned", "rework", "completed"];

    public async Task<Result<ControlExport>> ExportAsync(
        MembershipContext ctx, string? grain, string? state, string? search, Guid? branchId,
        int dueSoonDays, int days, CancellationToken ct = default)
    {
        if (!ctx.Has("production.export"))
            return Result<ControlExport>.Fail(Errors.Forbidden());
        if (!ctx.Has("tasks.read") || !ctx.Has("cases.read"))
            return Result<ControlExport>.Fail(Errors.Forbidden());

        var scopeResult = await ResolveAsync(ctx, branchId, dueSoonDays, days, ct);
        if (scopeResult.IsFailure) return Result<ControlExport>.Fail(scopeResult.Error);
        var scope = scopeResult.Value;
        var normalizedGrain = (grain ?? "work").Trim().ToLowerInvariant();
        var normalizedState = (state ?? (normalizedGrain == "case" ? "active" : "open")).Trim().ToLowerInvariant();
        var writer = new StringBuilder();
        writer.Append('\uFEFF');
        var generated = clock.UtcNow;
        var rows = 0;

        writer.AppendLine("# Morvariz — Production Control Tower export");
        writer.AppendLine($"# GeneratedAtUtc,{Csv(generated.ToString("O"))}");
        writer.AppendLine($"# Organization,{Csv(scope.OrgId.ToString())}");
        writer.AppendLine($"# Branch,{Csv(scope.BranchId?.ToString() ?? "all-authorized")}");
        writer.AppendLine($"# Grain,{Csv(normalizedGrain)}");
        writer.AppendLine($"# State,{Csv(normalizedState)}");
        writer.AppendLine($"# PeriodDays,{Csv(Math.Round((scope.PeriodToUtc - scope.PeriodFromUtc).TotalDays).ToString())}");
        writer.AppendLine($"# DueSoonDays,{Csv(scope.DueSoonDays.ToString())}");
        writer.AppendLine($"# BusinessDate,{Csv(scope.BusinessDate.ToString("yyyy-MM-dd"))}");
        writer.AppendLine($"# DefinitionVersion,{Csv(DefinitionVersion)}");
        writer.AppendLine($"# DataSource,{Csv(DataSource)}");
        writer.AppendLine($"# Search,{Csv(string.IsNullOrWhiteSpace(search) ? "" : search.Trim())}");

        if (normalizedGrain == "case")
        {
            if (normalizedState is not ("active" or "overdue"))
                return Result<ControlExport>.Fail(Errors.Validation("Case state must be active or overdue."));
            var page = await queries.ListCasesAsync(scope, normalizedState,
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(), 1, 5000, ct);
            rows = page.Items.Count;
            writer.AppendLine("# Rows," + rows);
            writer.AppendLine("caseNumber,status,priority,dueDate,branchId,openTasks,totalTasks,ageDays");
            foreach (var row in page.Items)
                writer.AppendLine(string.Join(',',
                    Csv(row.CaseNumber), Csv(row.Status), Csv(row.Priority), Csv(row.DueDate?.ToString("yyyy-MM-dd")),
                    Csv(row.BranchId?.ToString()), row.OpenTaskCount.ToString(), row.TotalTaskCount.ToString(),
                    row.AgeDays.ToString()));
            return Result<ControlExport>.Ok(new ControlExport(
                $"production-control-cases-{normalizedState}-{generated:yyyyMMdd-HHmm}.csv",
                "text/csv; charset=utf-8", Encoding.UTF8.GetBytes(writer.ToString()), rows,
                normalizedGrain, normalizedState));
        }

        if (!States.Contains(normalizedState, StringComparer.Ordinal))
            return Result<ControlExport>.Fail(Errors.Validation(
                "State must be open, waiting, active, blocked, overdue, dueSoon, unassigned, rework or completed."));
        var work = await queries.ListWorkItemsAsync(scope, normalizedState,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), 1, 5000, ct);
        rows = work.Items.Count;
        writer.AppendLine("# Rows," + rows);
        writer.AppendLine("caseNumber,caseStatus,taskId,title,kind,status,priority,assigneeMembershipId,dueDate,createdAtUtc,ageDays,reasons");
        foreach (var row in work.Items)
            writer.AppendLine(string.Join(',',
                Csv(row.CaseNumber), Csv(row.CaseStatus), Csv(row.TaskId.ToString()), Csv(row.TaskTitle),
                Csv(row.Kind), Csv(row.Status), Csv(row.Priority),
                Csv(row.AssignedMembershipId?.ToString()), Csv(row.DueDate?.ToString("yyyy-MM-dd")),
                Csv(row.CreatedAtUtc.ToString("O")), row.AgeDays.ToString(),
                Csv(string.Join('|', row.Reasons))));
        return Result<ControlExport>.Ok(new ControlExport(
            $"production-control-work-{normalizedState}-{generated:yyyyMMdd-HHmm}.csv",
            "text/csv; charset=utf-8", Encoding.UTF8.GetBytes(writer.ToString()), rows,
            normalizedGrain, normalizedState));
    }

    private static string Csv(string? value)
    {
        var text = value ?? string.Empty;
        if (text.IndexOfAny([',', '"', '\n', '\r']) < 0) return text;
        return '"' + text.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    private async Task<Result<ControlScope>> ResolveAsync(
        MembershipContext ctx, Guid? branchId, int dueSoonDays, int days, CancellationToken ct)
    {
        if (!ctx.Has("tasks.read") || !ctx.Has("cases.read"))
            return Result<ControlScope>.Fail(Errors.Forbidden());

        var resolvedBranch = ctx.BranchId;
        if (resolvedBranch is null && branchId is not null)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<ControlScope>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            resolvedBranch = branch.BranchId;
        }
        else if (resolvedBranch is not null && branchId is not null && branchId != resolvedBranch)
        {
            return Result<ControlScope>.Fail(Errors.Forbidden());
        }

        var now = clock.UtcNow;
        var businessDate = DateOnly.FromDateTime(now.UtcDateTime);
        var periodDays = Math.Clamp(days <= 0 ? DefaultPeriodDays : days, 1, 90);
        var dueSoon = Math.Clamp(dueSoonDays <= 0 ? DefaultDueSoonDays : dueSoonDays, 1, 30);
        return Result<ControlScope>.Ok(new ControlScope(
            ctx.OrgId, resolvedBranch, businessDate,
            now.AddDays(-periodDays), now, dueSoon));
    }
}
