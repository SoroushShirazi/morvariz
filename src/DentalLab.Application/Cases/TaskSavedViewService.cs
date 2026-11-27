// M38: per-member saved task-queue views (Task Center). Views are private:
// list/create/update/delete are all owner-scoped with blind 404s (no oracle,
// no cross-member or cross-org visibility). The filter shape mirrors the task
// search contract exactly (assignedTo/status/overdueOnly) and is validated
// here — the store persists only canonical JSON.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

/// <summary>Validated task-list filter preset (mirrors the Queue tasks tab).</summary>
public sealed record TaskViewFilters(string AssignedTo, string Status, bool OverdueOnly);

public sealed record TaskViewDetails(
    Guid ViewId, string Name, string AssignedTo, string Status, bool OverdueOnly,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record TaskViewInput(
    string Name, string AssignedTo, string Status, bool OverdueOnly);

public sealed class TaskSavedViewService(
    ITaskSavedViewStore views,
    IUnitOfWork uow,
    IClock clock,
    IAuditWriter audit,
    IOrganizationStore orgs)
{
    private const int MaxViewsPerMember = 20;
    private const int MaxNameLength = 80;

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<TaskViewDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<TaskViewDetails>>.Fail(Errors.Forbidden());
        var rows = await views.ListByOwnerAsync(ctx.OrgId, ctx.MembershipId, ct);
        return Result<IReadOnlyList<TaskViewDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<TaskViewDetails>> CreateAsync(
        MembershipContext ctx, TaskViewInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<TaskViewDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskViewDetails>.Fail(writable.Error);
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length < 1 || name.Length > MaxNameLength)
            return Result<TaskViewDetails>.Fail(Errors.Validation(
                "View name is required (1-80 characters)."));
        var filters = ValidateFilters(input.AssignedTo, input.Status, input.OverdueOnly);
        if (filters.IsFailure) return Result<TaskViewDetails>.Fail(filters.Error);

        if (await views.CountByOwnerAsync(ctx.OrgId, ctx.MembershipId, ct) >= MaxViewsPerMember)
            return Result<TaskViewDetails>.Fail(Errors.Validation(
                "Saved view limit reached (20 per member). Delete an unused view first."));

        var now = clock.UtcNow;
        var view = new TaskSavedView
        {
            ViewId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            OwnerMembershipId = ctx.MembershipId,
            Name = name,
            FiltersJson = CanonicalJson(filters.Value!),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        await views.AddAsync(view, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.view-created",
            "task-view", view.ViewId.ToString(), "success", detail: name, ct: ct);
        return Result<TaskViewDetails>.Ok(ToDetails(view));
    }

    public async Task<Result<TaskViewDetails>> UpdateAsync(
        MembershipContext ctx, Guid viewId, TaskViewInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<TaskViewDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TaskViewDetails>.Fail(writable.Error);
        var view = await LoadOwnedAsync(ctx, viewId, ct);
        if (view is null) return Result<TaskViewDetails>.Fail(Errors.NotFound("task-view", viewId.ToString()));
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length < 1 || name.Length > MaxNameLength)
            return Result<TaskViewDetails>.Fail(Errors.Validation(
                "View name is required (1-80 characters)."));
        var filters = ValidateFilters(input.AssignedTo, input.Status, input.OverdueOnly);
        if (filters.IsFailure) return Result<TaskViewDetails>.Fail(filters.Error);

        view.Name = name;
        view.FiltersJson = CanonicalJson(filters.Value!);
        view.UpdatedAtUtc = clock.UtcNow;
        await views.UpdateAsync(view, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.view-updated",
            "task-view", view.ViewId.ToString(), "success", detail: name, ct: ct);
        return Result<TaskViewDetails>.Ok(ToDetails(view));
    }

    public async Task<Result> DeleteAsync(
        MembershipContext ctx, Guid viewId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result.Fail(writable.Error);
        var view = await LoadOwnedAsync(ctx, viewId, ct);
        if (view is null) return Result.Fail(Errors.NotFound("task-view", viewId.ToString()));
        await views.RemoveAsync(view, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "task.view-deleted",
            "task-view", view.ViewId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    private async Task<TaskSavedView?> LoadOwnedAsync(
        MembershipContext ctx, Guid viewId, CancellationToken ct)
    {
        var view = await views.GetAsync(viewId, ct);
        return view is null || view.OrgId != ctx.OrgId || view.OwnerMembershipId != ctx.MembershipId
            ? null
            : view;
    }

    private static Result<TaskViewFilters> ValidateFilters(string? assignedTo, string? status, bool overdueOnly)
    {
        var assignee = (assignedTo ?? string.Empty).Trim();
        if (assignee is not ("me" or "unassigned" or ""))
            return Result<TaskViewFilters>.Fail(Errors.Validation(
                "Unknown assignee filter. Use me, unassigned or empty."));
        var st = (status ?? string.Empty).Trim();
        if (st is not ("Open" or "InProgress" or "Blocked" or "Completed" or ""))
            return Result<TaskViewFilters>.Fail(Errors.Validation("Unknown task status filter."));
        return Result<TaskViewFilters>.Ok(new TaskViewFilters(assignee, st, overdueOnly));
    }

    private static string CanonicalJson(TaskViewFilters f) =>
        JsonSerializer.Serialize(new { assignedTo = f.AssignedTo, status = f.Status, overdueOnly = f.OverdueOnly });

    private static TaskViewDetails ToDetails(TaskSavedView v)
    {
        string assignedTo = string.Empty, status = string.Empty;
        var overdueOnly = false;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(v.FiltersJson) ? "{}" : v.FiltersJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("assignedTo", out var a) && a.ValueKind == JsonValueKind.String)
                assignedTo = a.GetString() ?? string.Empty;
            if (root.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String)
                status = s.GetString() ?? string.Empty;
            if (root.TryGetProperty("overdueOnly", out var o) &&
                (o.ValueKind == JsonValueKind.True || o.ValueKind == JsonValueKind.False))
                overdueOnly = o.GetBoolean();
        }
        catch (JsonException) { /* corrupt row degrades to empty filters, never 500s */ }
        return new TaskViewDetails(v.ViewId, v.Name, assignedTo, status, overdueOnly, v.CreatedAtUtc, v.UpdatedAtUtc);
    }
}
