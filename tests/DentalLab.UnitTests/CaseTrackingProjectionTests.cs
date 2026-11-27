// Feature 37: centralized customer status and milestone projection. Pure,
// deterministic tests — no database and no invented presentation rules.

using DentalLab.Application.Portal;
using DentalLab.Domain.Cases;

namespace DentalLab.UnitTests;

public sealed class CaseTrackingProjectionTests
{
    private static Case Kase(CaseStatus status) => new()
    {
        CaseId = Guid.NewGuid(),
        OrgId = Guid.NewGuid(),
        ClinicId = Guid.NewGuid(),
        CaseNumber = "C-2026-0001",
        Status = status,
        CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero),
        SubmittedAtUtc = status == CaseStatus.Draft ? null
            : new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        DecidedAtUtc = status is CaseStatus.Accepted or CaseStatus.Completed
            ? new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero) : null
    };

    private static CaseTrackingSourceTask Task(string status, string kind = "Standard",
        DateTimeOffset? started = null, DateTimeOffset? completed = null) => new(
        Guid.NewGuid(), status, kind,
        new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero), started, completed);

    private static CaseTrackingSourceInspection Inspection(string verdict, string review,
        DateTimeOffset? reviewed = null) => new(
        Guid.NewGuid(), verdict, review,
        new DateTimeOffset(2026, 1, 4, 10, 0, 0, TimeSpan.Zero), reviewed);

    private static CaseTrackingSourceShipment Shipment(string status,
        DateTimeOffset? handed = null, DateTimeOffset? delivered = null) => new(
        Guid.NewGuid(), "SHP-1", status,
        new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 1, 6, 10, 0, 0, TimeSpan.Zero), handed, delivered);

    private static CaseTrackingProjection Build(Case kase,
        IReadOnlyList<CaseTrackingSourceTask>? tasks = null,
        IReadOnlyList<CaseTrackingSourceInspection>? inspections = null,
        IReadOnlyList<CaseTrackingSourceShipment>? shipments = null,
        bool hold = false, bool scheduled = false) =>
        CaseTrackingProjectionBuilder.Build(kase, tasks ?? [], inspections ?? [], shipments ?? [],
            hold, scheduled);

    [Fact]
    public void Accepted_case_without_tasks_is_preparing_even_when_scheduled_flag_is_absent()
    {
        var p = Build(Kase(CaseStatus.Accepted));
        Assert.Equal(CaseTrackingStatuses.Preparing, p.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Upcoming,
            p.Milestones.Single(m => m.Code == "production").State);
    }

    [Fact]
    public void Open_tasks_without_start_are_scheduled_only_when_a_plan_is_published()
    {
        var tasks = new[] { Task("Open") };
        Assert.Equal(CaseTrackingStatuses.Scheduled,
            Build(Kase(CaseStatus.Accepted), tasks, scheduled: true).CustomerStatus);
        Assert.Equal(CaseTrackingStatuses.Preparing,
            Build(Kase(CaseStatus.Accepted), tasks, scheduled: false).CustomerStatus);
    }

    [Fact]
    public void In_progress_and_blocked_tasks_map_to_real_operational_states()
    {
        var started = new DateTimeOffset(2026, 1, 3, 8, 0, 0, TimeSpan.Zero);
        Assert.Equal(CaseTrackingStatuses.InProduction,
            Build(Kase(CaseStatus.Accepted), [Task("InProgress", started: started)]).CustomerStatus);
        Assert.Equal(CaseTrackingStatuses.Paused,
            Build(Kase(CaseStatus.Accepted), [Task("Blocked", started: started)]).CustomerStatus);
    }

    [Fact]
    public void Completed_tasks_do_not_claim_quality_or_ready_without_a_real_inspection()
    {
        var completed = new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
        var p = Build(Kase(CaseStatus.Accepted), [Task("Completed", completed: completed)]);
        Assert.Equal(CaseTrackingStatuses.Finishing, p.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "production").State);
        Assert.Equal(CaseTrackingMilestoneStates.Upcoming,
            p.Milestones.Single(m => m.Code == "quality").State);
        Assert.Equal(CaseTrackingMilestoneStates.Upcoming,
            p.Milestones.Single(m => m.Code == "ready").State);
    }

    [Fact]
    public void Pending_review_and_approved_review_use_their_own_states()
    {
        var completed = new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
        var pending = Build(Kase(CaseStatus.Accepted),
            [Task("Completed", completed: completed)], [Inspection("Pass", "PendingReview")]);
        Assert.Equal(CaseTrackingStatuses.QualityReview, pending.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Current,
            pending.Milestones.Single(m => m.Code == "quality").State);

        var reviewed = new DateTimeOffset(2026, 1, 6, 8, 0, 0, TimeSpan.Zero);
        var approved = Build(Kase(CaseStatus.Accepted),
            [Task("Completed", completed: completed)],
            [Inspection("Pass", "Approved", reviewed)]);
        Assert.Equal(CaseTrackingStatuses.ReadyForDispatch, approved.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            approved.Milestones.Single(m => m.Code == "quality").State);
        Assert.Equal(reviewed, approved.Milestones.Single(m => m.Code == "quality").CompletedAtUtc);
    }

    [Fact]
    public void Failed_inspection_and_open_rework_are_additional_work_never_success()
    {
        var completed = new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
        var failed = Build(Kase(CaseStatus.Accepted),
            [Task("Completed", completed: completed)],
            [Inspection("Fail", "Approved", completed)]);
        Assert.Equal(CaseTrackingStatuses.Rework, failed.CustomerStatus);

        var tasks = new[]
        {
            Task("Completed", completed: completed),
            Task("Open", kind: "Rework")
        };
        Assert.Equal(CaseTrackingStatuses.Rework,
            Build(Kase(CaseStatus.Accepted), tasks).CustomerStatus);
    }

    [Fact]
    public void Quality_hold_overrides_production_and_is_not_released_by_projection()
    {
        var p = Build(Kase(CaseStatus.Accepted),
            [Task("InProgress", started: DateTimeOffset.UtcNow)], hold: true);
        Assert.Equal(CaseTrackingStatuses.OnHold, p.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "accepted").State);
    }

    [Fact]
    public void Completed_case_without_delivery_is_ready_then_dispatched_then_delivered()
    {
        var ready = Build(Kase(CaseStatus.Completed));
        Assert.Equal(CaseTrackingStatuses.ReadyForDispatch, ready.CustomerStatus);

        var handed = new DateTimeOffset(2026, 1, 7, 8, 0, 0, TimeSpan.Zero);
        var dispatched = Build(Kase(CaseStatus.Completed),
            shipments: [Shipment("HandedOver", handed: handed)]);
        Assert.Equal(CaseTrackingStatuses.Dispatched, dispatched.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            dispatched.Milestones.Single(m => m.Code == "dispatched").State);

        var delivered = Build(Kase(CaseStatus.Completed),
            shipments: [Shipment("Delivered", handed: handed, delivered: handed.AddHours(2))]);
        Assert.Equal(CaseTrackingStatuses.Delivered, delivered.CustomerStatus);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            delivered.Milestones.Single(m => m.Code == "delivered").State);
    }

    [Fact]
    public void Unknown_case_status_is_never_mapped_to_a_success_state()
    {
        var kase = Kase(CaseStatus.Accepted);
        kase.Status = (CaseStatus)999;
        Assert.Equal(CaseTrackingStatuses.Unknown, Build(kase).CustomerStatus);
    }

    [Fact]
    public void Milestones_only_complete_when_their_sources_exist_and_counts_are_not_percentages()
    {
        var p = Build(Kase(CaseStatus.Accepted), [Task("Open")], scheduled: true);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "submitted").State);
        Assert.Equal(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "accepted").State);
        Assert.NotEqual(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "production").State);
        Assert.NotEqual(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "quality").State);
        Assert.NotEqual(CaseTrackingMilestoneStates.Completed,
            p.Milestones.Single(m => m.Code == "delivered").State);
    }
}
