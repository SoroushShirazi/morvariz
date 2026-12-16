// Feature 44: report execution, bounded run history, recurring schedules and
// server-side export. Execution always delegates to ReportExecutionService
// (the same analytics services the dashboards use); this service only owns the
// artifact lifecycle, scheduling and delivery. Scheduled jobs rebuild the
// actor context from live membership state — permissions are never trusted
// from the queued payload.

using System.Text.Json;
using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Queue;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record ReportRunDetails(
    Guid RunId, Guid ReportId, string Status, bool ScheduledRun,
    bool HasResult, string? Error, DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed record ReportScheduleDetails(
    Guid ScheduleId, Guid ReportId, string Frequency, bool Enabled,
    DateTimeOffset NextRunAtUtc, DateTimeOffset CreatedAtUtc);

public sealed record ReportExecutionOutcome(Guid RunId, ExecutedReport Report);

public sealed record ReportRunArtifact(
    Guid RunId, Guid ReportId, string Status, bool ScheduledRun, string? Error,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc, string? ResultJson);

public sealed class ReportRunService(
    ISavedReportStore reports,
    IReportRunStore runs,
    IReportScheduleStore schedules,
    ReportExecutionService execution,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    NotificationService notifications,
    IJobQueue jobs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    /// <summary>Bounded per-report history. Runs beyond this cap are pruned on
    /// write so the store never grows without limit.</summary>
    public const int HistoryCap = 50;

    public const string JobType = "report.run";

    // ---------------------------------------------------------------- execute

    public async Task<Result<ReportExecutionOutcome>> ExecuteNowAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.manage")) return Result<ReportExecutionOutcome>.Fail(Errors.Forbidden());
        return await ExecuteCoreAsync(ctx, reportId, ct);
    }

    /// <summary>Execution core without the mutation-permission gate. The explicit
    /// execute route requires <c>reports.manage</c> (H3); CSV export keeps its
    /// established <c>reports.export</c> contract, because "does export imply
    /// execute?" is an open product decision and silently 403ing existing
    /// exports would be a regression. Scheduled runs keep their own liveness
    /// gates in <see cref="RunScheduledAsync"/>.</summary>
    private async Task<Result<ReportExecutionOutcome>> ExecuteCoreAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<ReportExecutionOutcome>.Fail(access.Error);
        var (report, filters) = access.Value;

        var run = new ReportRun
        {
            RunId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ReportId = report.ReportId,
            TriggeredByMembershipId = ctx.MembershipId,
            ScheduledRun = false,
            Status = ReportRunStatuses.Running,
            CreatedAtUtc = clock.UtcNow
        };
        await runs.AddAsync(run, ct);
        await uow.SaveChangesAsync(ct);

        var outcome = await ExecuteSafelyAsync(ctx, report, filters, ct);
        await CompleteRunAsync(run, outcome, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "analytics.report.executed", "report", report.ReportId.ToString(),
            outcome.IsSuccess ? "success" : "failure", ct: ct);
        return outcome.IsSuccess
            ? Result<ReportExecutionOutcome>.Ok(new ReportExecutionOutcome(run.RunId, outcome.Value))
            : Result<ReportExecutionOutcome>.Fail(outcome.Error);
    }

    public async Task<Result<IReadOnlyList<ReportRunDetails>>> ListRunsAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.view")) return Result<IReadOnlyList<ReportRunDetails>>.Fail(Errors.Forbidden());
        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<ReportRunDetails>>.Fail(access.Error);
        var rows = await runs.ListForReportAsync(ctx.OrgId, reportId, HistoryCap, ct);
        return Result<IReadOnlyList<ReportRunDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ReportRunArtifact>> GetRunAsync(
        MembershipContext ctx, Guid reportId, Guid runId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.view")) return Result<ReportRunArtifact>.Fail(Errors.Forbidden());
        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<ReportRunArtifact>.Fail(access.Error);
        var run = await runs.GetAsync(runId, ct);
        if (run is null || run.OrgId != ctx.OrgId || run.ReportId != reportId)
            return Result<ReportRunArtifact>.Fail(Errors.NotFound("run", runId.ToString()));
        return Result<ReportRunArtifact>.Ok(new ReportRunArtifact(
            run.RunId, run.ReportId, run.Status, run.ScheduledRun, run.Error,
            run.CreatedAtUtc, run.CompletedAtUtc, run.ResultJson));
    }

    // ---------------------------------------------------------------- export

    public async Task<Result<ReportExport>> ExportCsvAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.export")) return Result<ReportExport>.Fail(Errors.Forbidden());
        var executed = await ExecuteCoreAsync(ctx, reportId, ct);
        if (executed.IsFailure) return Result<ReportExport>.Fail(executed.Error);
        var export = ReportCsvExporter.ToCsv(executed.Value.Report, clock.UtcNow);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "analytics.report.exported", "report", reportId.ToString(), "success", ct: ct);
        return Result<ReportExport>.Ok(export);
    }

    // -------------------------------------------------------------- schedules

    /// <summary>Daily → next 06:00 UTC; weekly → next Monday 06:00 UTC. The
    /// schedule window is fixed UTC so DST never shifts a reported day.</summary>
    public static DateTimeOffset NextOccurrence(string frequency, DateTimeOffset now)
    {
        var baseDay = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(6);
        if (frequency == ReportScheduleFrequencies.Weekly)
        {
            var days = ((int)DayOfWeek.Monday - (int)baseDay.DayOfWeek + 7) % 7;
            var next = baseDay.AddDays(days);
            return next <= now ? next.AddDays(7) : next;
        }
        return baseDay <= now ? baseDay.AddDays(1) : baseDay;
    }

    public async Task<Result<ReportScheduleDetails>> ScheduleAsync(
        MembershipContext ctx, Guid reportId, string frequency, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.schedule")) return Result<ReportScheduleDetails>.Fail(Errors.Forbidden());
        frequency = (frequency ?? string.Empty).Trim();
        if (!ReportScheduleFrequencies.All.Contains(frequency, StringComparer.Ordinal))
            return Result<ReportScheduleDetails>.Fail(Errors.Validation("Frequency must be Daily or Weekly."));
        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<ReportScheduleDetails>.Fail(access.Error);
        var report = access.Value.Report;
        if (report.OwnerMembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result<ReportScheduleDetails>.Fail(
                Errors.Forbidden("Only the owner or a manager may schedule this report."));

        var existing = (await schedules.ListForReportAsync(ctx.OrgId, reportId, ct))
            .FirstOrDefault(s => s.OwnerMembershipId == ctx.MembershipId);
        var now = clock.UtcNow;
        if (existing is null)
        {
            existing = new ReportSchedule
            {
                ScheduleId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                ReportId = reportId,
                OwnerMembershipId = ctx.MembershipId,
                Frequency = frequency,
                Enabled = true,
                NextRunAtUtc = NextOccurrence(frequency, now),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await schedules.AddAsync(existing, ct);
            try
            {
                await uow.SaveChangesAsync(ct);
            }
            catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_ReportSchedule_Report_Owner")
            {
                // Single-flight: a concurrent POST won the (report, owner)
                // insert first. Drop the staged loser, re-read the winner and
                // apply this caller's cadence to it.
                await schedules.DetachAsync(existing, ct);
                var winner = (await schedules.ListForReportAsync(ctx.OrgId, reportId, ct))
                    .FirstOrDefault(s => s.OwnerMembershipId == ctx.MembershipId);
                if (winner is null)
                    return Result<ReportScheduleDetails>.Fail(Errors.Conflict(
                        "Schedule changed concurrently; refresh and retry."));
                winner.Frequency = frequency;
                winner.Enabled = true;
                winner.NextRunAtUtc = NextOccurrence(frequency, clock.UtcNow);
                winner.UpdatedAtUtc = clock.UtcNow;
                await schedules.UpdateAsync(winner, ct);
                try { await uow.SaveChangesAsync(ct); }
                catch (ConcurrencyConflictException)
                { return Result<ReportScheduleDetails>.Fail(Errors.Conflict("Schedule changed concurrently; refresh and retry.")); }
                existing = winner;
            }
        }
        else
        {
            existing.Frequency = frequency;
            existing.Enabled = true;
            existing.NextRunAtUtc = NextOccurrence(frequency, now);
            existing.UpdatedAtUtc = now;
            await schedules.UpdateAsync(existing, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<ReportScheduleDetails>.Fail(Errors.Conflict("Schedule changed concurrently; refresh and retry.")); }
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "analytics.report.scheduled", "report", reportId.ToString(), "success", ct: ct);
        return Result<ReportScheduleDetails>.Ok(ToDetails(existing));
    }

    public async Task<Result<IReadOnlyList<ReportScheduleDetails>>> ListSchedulesAsync(
        MembershipContext ctx, Guid reportId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.view")) return Result<IReadOnlyList<ReportScheduleDetails>>.Fail(Errors.Forbidden());
        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result<IReadOnlyList<ReportScheduleDetails>>.Fail(access.Error);
        var rows = await schedules.ListForReportAsync(ctx.OrgId, reportId, ct);
        return Result<IReadOnlyList<ReportScheduleDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result> SetScheduleEnabledAsync(
        MembershipContext ctx, Guid scheduleId, bool enabled, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.schedule")) return Result.Fail(Errors.Forbidden());
        var row = await schedules.GetAsync(scheduleId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("schedule", scheduleId.ToString()));
        if (row.OwnerMembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result.Fail(Errors.Forbidden("Only the owner or a manager may change this schedule."));
        row.Enabled = enabled;
        row.UpdatedAtUtc = clock.UtcNow;
        if (enabled) row.NextRunAtUtc = NextOccurrence(row.Frequency, clock.UtcNow);
        await schedules.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            enabled ? "analytics.schedule.enabled" : "analytics.schedule.disabled",
            "report", row.ReportId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RemoveScheduleAsync(
        MembershipContext ctx, Guid scheduleId, CancellationToken ct = default)
    {
        if (!ctx.Has("reports.schedule")) return Result.Fail(Errors.Forbidden());
        var row = await schedules.GetAsync(scheduleId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("schedule", scheduleId.ToString()));
        if (row.OwnerMembershipId != ctx.MembershipId && !ctx.Has("users.manage"))
            return Result.Fail(Errors.Forbidden("Only the owner or a manager may remove this schedule."));
        await schedules.RemoveAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "analytics.schedule.removed", "report", row.ReportId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    // ------------------------------------------------------------- scheduler

    /// <summary>Called by the schedule monitor. Advances each due schedule and
    /// enqueues one idempotent job per (schedule, due instant). Single-flight:
    /// each due row is re-read before enqueue so a concurrent monitor that
    /// already advanced the cycle is never double-enqueued.</summary>
    public async Task<int> EnqueueDueAsync(int cap = 100, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var due = await schedules.ListDueAsync(now, cap, ct);
        var enqueued = 0;
        foreach (var schedule in due)
        {
            // Re-read: a concurrent monitor may have advanced (or disabled /
            // removed) this schedule after the due snapshot was taken.
            var fresh = await schedules.GetAsync(schedule.ScheduleId, ct);
            if (fresh is null || !fresh.Enabled || fresh.NextRunAtUtc > now)
                continue;
            var dueAt = fresh.NextRunAtUtc;
            var payload = JsonSerializer.Serialize(new ScheduledRunPayload(
                fresh.ReportId, fresh.ScheduleId, fresh.OwnerMembershipId, dueAt));
            var request = new JobRequest(
                JobType, payload, fresh.OrgId,
                $"report-schedule:{fresh.ScheduleId:N}:{dueAt:O}");
            var queued = await jobs.EnqueueAsync(request, ct);
            if (queued.IsFailure) continue;
            fresh.NextRunAtUtc = NextOccurrence(fresh.Frequency, now);
            fresh.UpdatedAtUtc = now;
            try
            {
                await schedules.UpdateAsync(fresh, ct);
                await uow.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                // Lost the race: the concurrent monitor owns the cycle now.
                continue;
            }
            enqueued++;
        }
        return enqueued;
    }

    /// <summary>A Running run whose worker never completed it (crash between
    /// insert and completion) is reclaimed after this long so the cycle can
    /// complete instead of blocking forever.</summary>
    private static readonly TimeSpan StaleRunningAfter = TimeSpan.FromMinutes(30);

    /// <summary>Executes one scheduled run. Liveness is re-checked against the
    /// live schedule row: a removed schedule swallows the in-flight job (the
    /// definition may still be used manually), while a disabled or mismatched
    /// schedule fails it. Idempotent for a given due instant; the actor
    /// context is rebuilt from live membership state.</summary>
    public async Task<Result> RunScheduledAsync(
        Guid orgId, Guid reportId, Guid scheduleId, Guid membershipId, DateTimeOffset dueAtUtc,
        CancellationToken ct = default)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != orgId || member.Status != MembershipStatus.Active)
            return Result.Fail(Errors.Conflict("The scheduling member is no longer active."));
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result.Fail(Errors.Conflict("The organization is not active; scheduled runs are blocked."));
        var ctx = new MembershipContext(
            member.UserId, member.MembershipId, member.OrgId, member.BranchId,
            await memberships.IsOwnerAsync(member.MembershipId),
            await memberships.GetPermissionsAsync(member.MembershipId), member.TokenVersion);
        if (!ctx.Has("reports.view"))
            return Result.Fail(Errors.Forbidden("The scheduling member may no longer view reports."));

        // Liveness: the schedule may have been removed, disabled, or pointed
        // at another report after this job was enqueued.
        var schedule = await schedules.GetAsync(scheduleId, ct);
        if (schedule is null || schedule.OrgId != orgId)
            return Result.Ok();
        if (schedule.ReportId != reportId)
            return Result.Fail(Errors.Conflict("The scheduled report no longer matches its schedule."));
        if (!schedule.Enabled)
            return Result.Fail(Errors.Conflict("The schedule is disabled; scheduled runs are blocked."));
        if (schedule.OwnerMembershipId != membershipId)
            return Result.Fail(Errors.Conflict("The schedule owner no longer matches."));

        var access = await execution.LoadReadableAsync(ctx, reportId, ct);
        if (access.IsFailure) return Result.Fail(access.Error);
        var (report, filters) = access.Value;

        // Idempotency: at-least-once job delivery must not duplicate artifacts
        // for the same schedule cycle. A live Running or Succeeded run for
        // this exact due instant is adopted; a stale Running run is swept so
        // a crashed worker cannot block the cycle forever.
        var recent = await runs.ListForReportAsync(orgId, reportId, HistoryCap, ct);
        var sameCycle = recent
            .Where(r => r.ScheduledRun && r.TriggeredByMembershipId == membershipId
                && r.ScheduledDueAtUtc == dueAtUtc)
            .ToList();
        var swept = false;
        var staleCutoff = clock.UtcNow.Subtract(StaleRunningAfter);
        foreach (var stale in sameCycle.Where(r =>
            r.Status == ReportRunStatuses.Running && r.CreatedAtUtc < staleCutoff))
        {
            stale.Status = ReportRunStatuses.Failed;
            stale.Error = "conflict: The scheduled run worker did not complete; reclaimed for retry.";
            stale.CompletedAtUtc = clock.UtcNow;
            await runs.UpdateAsync(stale, ct);
            swept = true;
        }
        if (swept) await uow.SaveChangesAsync(ct);
        if (sameCycle.Any(r =>
            r.Status == ReportRunStatuses.Succeeded || r.Status == ReportRunStatuses.Running))
            return Result.Ok();

        var run = new ReportRun
        {
            RunId = Guid.NewGuid(),
            OrgId = orgId,
            ReportId = reportId,
            TriggeredByMembershipId = membershipId,
            ScheduledRun = true,
            ScheduledDueAtUtc = dueAtUtc,
            Status = ReportRunStatuses.Running,
            CreatedAtUtc = clock.UtcNow
        };
        await runs.AddAsync(run, ct);
        await uow.SaveChangesAsync(ct);

        var outcome = await ExecuteSafelyAsync(ctx, report, filters, ct);
        await CompleteRunAsync(run, outcome, ct);
        if (outcome.IsFailure)
        {
            await audit.WriteAsync(orgId, "membership", membershipId.ToString(),
                "analytics.report.scheduled-failed", "report", reportId.ToString(), "failure", ct: ct);
            return Result.Fail(outcome.Error);
        }

        var notified = await notifications.CreateAsync(
            orgId, member.UserId, NotificationEvents.ReportReady, "analytics",
            "report", reportId, null, membershipId, ct,
            dedupeKey: $"{NotificationEvents.ReportReady}:report:{run.RunId:N}:{member.UserId:N}");
        if (notified.IsSuccess) await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(orgId, "membership", membershipId.ToString(),
            "analytics.report.scheduled-run", "report", reportId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Never leaves an artifact in `Running` when an analytics service
    /// throws unexpectedly; the caller sees a generic failure (no internals).</summary>
    private async Task<Result<ExecutedReport>> ExecuteSafelyAsync(
        MembershipContext ctx, SavedReport report, ReportFilters filters, CancellationToken ct)
    {
        try
        {
            return await execution.ExecuteDefinitionAsync(ctx, report, filters, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Result<ExecutedReport>.Fail(Errors.Unexpected("The report could not be executed."));
        }
    }

    private async Task CompleteRunAsync(
        ReportRun run, Result<ExecutedReport> outcome, CancellationToken ct)
    {
        run.CompletedAtUtc = clock.UtcNow;
        if (outcome.IsSuccess)
        {
            run.Status = ReportRunStatuses.Succeeded;
            run.ResultJson = JsonSerializer.Serialize(outcome.Value,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            run.Error = null;
        }
        else
        {
            run.Status = ReportRunStatuses.Failed;
            run.Error = $"{outcome.Error.Code}: {outcome.Error.Message}";
        }
        await runs.UpdateAsync(run, ct);
        await uow.SaveChangesAsync(ct);

        var history = await runs.ListForReportAsync(run.OrgId, run.ReportId, HistoryCap + 25, ct);
        foreach (var stale in history.Skip(HistoryCap))
            await runs.RemoveAsync(stale, ct);
        await uow.SaveChangesAsync(ct);
    }

    private static ReportRunDetails ToDetails(ReportRun r) => new(
        r.RunId, r.ReportId, r.Status, r.ScheduledRun, r.ResultJson is not null,
        r.Error, r.CreatedAtUtc, r.CompletedAtUtc);

    private static ReportScheduleDetails ToDetails(ReportSchedule s) => new(
        s.ScheduleId, s.ReportId, s.Frequency, s.Enabled, s.NextRunAtUtc, s.CreatedAtUtc);

    private sealed record ScheduledRunPayload(
        Guid ReportId, Guid ScheduleId, Guid MembershipId, DateTimeOffset DueAtUtc);
}
