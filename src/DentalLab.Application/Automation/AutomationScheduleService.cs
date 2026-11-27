// Phase 28: schedule calculation. Uses the organization-selected timezone and
// explicit DST policy: nonexistent local times advance by one hour; ambiguous
// times use the standard offset.

using DentalLab.Application.Automation.Ports;
using DentalLab.Domain.Automation;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Automation;

public static class AutomationScheduleMath
{
    public static DateTimeOffset Next(
        DateTimeOffset fromUtc, string recurrence, string timeOfDay, string timeZoneId, string? weekday)
    {
        var tz = Resolve(timeZoneId);
        var local = TimeZoneInfo.ConvertTime(fromUtc, tz);
        var parts = (timeOfDay ?? "09:00").Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var hour) || !int.TryParse(parts[1], out var minute)
            || hour is < 0 or > 23 || minute is < 0 or > 59)
            throw new ArgumentException("Schedule time must be HH:mm.", nameof(timeOfDay));
        var date = local.Date;
        var target = date.AddHours(hour).AddMinutes(minute);
        if (target <= local.DateTime) target = target.AddDays(1);
        if (recurrence == "Weekly" && int.TryParse(weekday, out var day))
        {
            var wanted = (DayOfWeek)Math.Clamp(day, 0, 6);
            while (target.DayOfWeek != wanted) target = target.AddDays(1);
        }
        return ToUtc(target, tz).Add(TimeSpan.Zero);
    }

    public static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo tz)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (tz.IsInvalidTime(local)) local = local.AddHours(1);
        var offset = tz.IsAmbiguousTime(local) ? tz.GetAmbiguousTimeOffsets(local).Max() : tz.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static TimeZoneInfo Resolve(string? id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(id) ? "UTC" : id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}

public sealed class AutomationScheduleService(
    IAutomationStore store,
    IClock clock)
{
    public async Task EnsureAsync(
        Guid orgId, Guid automationId, AutomationVersion version, bool enabled, CancellationToken ct = default)
    {
        var graph = AutomationGraphEngine.Deserialize(version.GraphJson);
        var trigger = graph?.Nodes.FirstOrDefault(n => n.Type == "trigger");
        var key = version.TriggerKey;
        if (key is not ("schedule.daily" or "schedule.weekly"))
        {
            var rows = await store.ListSchedulesAsync(orgId, automationId, ct);
            foreach (var row in rows.Where(r => r.Enabled))
            {
                row.Enabled = false;
                await store.UpdateScheduleAsync(row, ct);
            }
            await store.SaveChangesAsync(ct);
            return;
        }
        var time = AutomationGraphEngine.Field(trigger!, "time") is { Length: > 0 } t ? t : "09:00";
        var zone = AutomationGraphEngine.Field(trigger!, "timezone") is { Length: > 0 } z ? z : "UTC";
        var weekday = AutomationGraphEngine.Field(trigger!, "weekday");
        var recurrence = key == "schedule.weekly" ? "Weekly" : "Daily";
        var existing = (await store.ListSchedulesAsync(orgId, automationId, ct)).FirstOrDefault();
        var next = AutomationScheduleMath.Next(clock.UtcNow, recurrence, time, zone, weekday);
        if (existing is null)
        {
            existing = new AutomationSchedule
            {
                ScheduleId = Guid.NewGuid(), OrgId = orgId, AutomationId = automationId,
                VersionId = version.VersionId, Recurrence = recurrence, TimeOfDay = time,
                Weekday = weekday, TimeZoneId = zone, Enabled = enabled, NextRunUtc = next,
                CreatedAtUtc = clock.UtcNow
            };
            await store.AddScheduleAsync(existing, ct);
        }
        else
        {
            existing.VersionId = version.VersionId;
            existing.Recurrence = recurrence;
            existing.TimeOfDay = time;
            existing.Weekday = weekday;
            existing.TimeZoneId = zone;
            existing.Enabled = enabled;
            if (enabled) existing.NextRunUtc = next;
            await store.UpdateScheduleAsync(existing, ct);
        }
        await store.SaveChangesAsync(ct);
        return;
    }

    public async Task<Result<AutomationSchedule?>> AdvanceAsync(
        AutomationSchedule schedule, CancellationToken ct = default)
    {
        schedule.LastRunUtc = clock.UtcNow;
        schedule.NextRunUtc = AutomationScheduleMath.Next(
            schedule.NextRunUtc.AddMinutes(1), schedule.Recurrence, schedule.TimeOfDay,
            schedule.TimeZoneId, schedule.Weekday);
        await store.UpdateScheduleAsync(schedule, ct);
        await store.SaveChangesAsync(ct);
        return Result<AutomationSchedule?>.Ok(schedule);
    }
}
