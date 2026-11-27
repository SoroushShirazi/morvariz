// Phase 32 acceptance: availability and eligibility must be explainable and
// must never treat missing data as positive evidence or invent capacity.

using DentalLab.Application.Equipment;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Workforce;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.UnitTests;

public sealed class EquipmentAvailabilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 9, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 9);

    private static DomainEquipment Equipment(CalibrationApplicability calibration = CalibrationApplicability.NotRequired,
        EquipmentLifecycle lifecycle = EquipmentLifecycle.Commissioned, EquipmentStatus status = EquipmentStatus.Active,
        Guid? branchId = null) => new()
    {
        EquipmentId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        OrgId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        Name = "Milling Unit",
        Serial = "SN-1",
        BranchId = branchId ?? Guid.Parse("33333333-3333-3333-3333-333333333333"),
        CalibrationApplicability = calibration,
        Lifecycle = lifecycle,
        Status = status,
        CreatedAtUtc = Now
    };

    private static EquipmentCenterFacts Facts(
        DomainEquipment equipment,
        IEnumerable<MaintenanceOrder>? maintenance = null,
        IEnumerable<EquipmentIncident>? incidents = null,
        IEnumerable<EquipmentDowntimeInterval>? downtime = null,
        IEnumerable<EquipmentCalibrationRecord>? calibration = null,
        IEnumerable<EquipmentRestriction>? restrictions = null,
        IEnumerable<EquipmentCapability>? capabilities = null,
        bool activeWorkcell = true)
    {
        var cellId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var workcell = new Workcell
        {
            WorkcellId = cellId, OrgId = equipment.OrgId, Name = "Cell A",
            BranchId = equipment.BranchId, IsActive = activeWorkcell
        };
        var link = new WorkcellEquipmentLink
        {
            WorkcellEquipmentLinkId = Guid.NewGuid(), OrgId = equipment.OrgId,
            WorkcellId = cellId, EquipmentId = equipment.EquipmentId
        };
        return new EquipmentCenterFacts([workcell], [link], capabilities?.ToList() ?? [],
            incidents?.ToList() ?? [], downtime?.ToList() ?? [], calibration?.ToList() ?? [],
            restrictions?.ToList() ?? [], maintenance?.ToList() ?? [], []);
    }

    [Fact]
    public void Available_When_No_Blocking_Fact_Exists()
    {
        var e = Equipment();
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e), Today, Now);
        Assert.Equal(AvailabilityStates.Available, view.State);
        Assert.Equal("Complete", view.DataCompleteness);
    }

    [Fact]
    public void Missing_Branch_Is_Unknown_Not_Available()
    {
        var e = Equipment(branchId: Guid.Empty);
        e.BranchId = null;
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e), Today, Now);
        Assert.Equal(AvailabilityStates.RequiresReview, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "branch-unassigned");
    }

    [Fact]
    public void Registered_Lifecycle_Blocks_Until_Commissioned()
    {
        var e = Equipment(lifecycle: EquipmentLifecycle.Registered);
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e), Today, Now);
        Assert.Equal(AvailabilityStates.Unavailable, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "not-commissioned");
    }

    [Fact]
    public void Open_Downtime_And_Quality_Restriction_Are_Independent_Reasons()
    {
        var e = Equipment();
        var downtime = new EquipmentDowntimeInterval
        {
            DowntimeId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            StartedAtUtc = Now.AddHours(-2), Reason = "Spindle fault", StartSource = "Reported"
        };
        var restriction = new EquipmentRestriction
        {
            RestrictionId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            Kind = EquipmentRestrictionKind.Quality, Reason = "Quality review", IsActive = true,
            AppliedAtUtc = Now.AddHours(-1)
        };
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e, downtime: [downtime], restrictions: [restriction]),
            Today, Now);
        Assert.Equal(AvailabilityStates.Unavailable, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "downtime-open");
        Assert.Contains(view.Reasons, r => r.Code == "restriction-active");
    }

    [Fact]
    public void Required_Calibration_Without_Approved_Record_Is_Blocked()
    {
        var e = Equipment(CalibrationApplicability.Required);
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e), Today, Now);
        Assert.Equal(AvailabilityStates.Unavailable, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "calibration-missing");
    }

    [Fact]
    public void Approved_Passing_Calibration_With_Future_Due_Date_Is_Available()
    {
        var e = Equipment(CalibrationApplicability.Required);
        var record = new EquipmentCalibrationRecord
        {
            CalibrationId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            Result = CalibrationResult.Passed, ReviewStatus = CalibrationReviewStatus.Approved,
            PerformedAtUtc = Now.AddDays(-30), DueAt = Today.AddDays(300), PerformedBy = "Metrology"
        };
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e, calibration: [record]), Today, Now);
        Assert.Equal(AvailabilityStates.Available, view.State);
    }

    [Fact]
    public void Failed_Calibration_Blocks_Even_When_An_Older_Pass_Exists()
    {
        var e = Equipment(CalibrationApplicability.Required);
        var oldPass = new EquipmentCalibrationRecord
        {
            CalibrationId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            Result = CalibrationResult.Passed, ReviewStatus = CalibrationReviewStatus.Approved,
            PerformedAtUtc = Now.AddDays(-100), DueAt = Today.AddDays(30), PerformedBy = "Metrology"
        };
        var failed = new EquipmentCalibrationRecord
        {
            CalibrationId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            Result = CalibrationResult.OutOfTolerance, ReviewStatus = CalibrationReviewStatus.Approved,
            PerformedAtUtc = Now.AddDays(-1), DueAt = Today.AddDays(365), PerformedBy = "Metrology"
        };
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e, calibration: [oldPass, failed]), Today, Now);
        Assert.Equal(AvailabilityStates.Unavailable, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "calibration-failed");
    }

    [Fact]
    public void Inactive_Workcell_Blocks_Availability()
    {
        var e = Equipment();
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e, activeWorkcell: false), Today, Now);
        Assert.Equal(AvailabilityStates.Unavailable, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "workcell-inactive");
    }

    [Fact]
    public void Overdue_Maintenance_Restricts_But_Does_Not_Claim_Unavailable()
    {
        var e = Equipment();
        var order = new MaintenanceOrder
        {
            OrderId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            Title = "Annual service", DueDate = Today.AddDays(-1), Status = MaintenanceStatus.Open,
            Kind = MaintenanceKind.Preventive, CreatedAtUtc = Now.AddDays(-30)
        };
        var view = EquipmentAvailabilityCalculator.Evaluate(e, Facts(e, maintenance: [order]), Today, Now);
        Assert.Equal(AvailabilityStates.Restricted, view.State);
        Assert.Contains(view.Reasons, r => r.Code == "maintenance-overdue");
    }

    [Fact]
    public void Eligibility_Is_Eligible_With_Approved_Effective_Capability()
    {
        var e = Equipment();
        var capability = new EquipmentCapability
        {
            CapabilityId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            OperationCode = "Milling", Source = "Manufacturer manual", Approved = true,
            EffectiveFrom = Today.AddDays(-30)
        };
        var facts = Facts(e, capabilities: [capability]);
        var availability = EquipmentAvailabilityCalculator.Evaluate(e, facts, Today, Now);
        var result = EquipmentEligibilityEvaluator.Evaluate(e, "milling", facts, availability, [], false, null, Now);
        Assert.Equal(EligibilityDecisions.Eligible, result.Decision);
        Assert.Contains("Manufacturer manual", result.CapabilitySources);
    }

    [Fact]
    public void Eligibility_Is_Unknown_Without_Capability_Record()
    {
        var e = Equipment();
        var facts = Facts(e);
        var availability = EquipmentAvailabilityCalculator.Evaluate(e, facts, Today, Now);
        var result = EquipmentEligibilityEvaluator.Evaluate(e, "Milling", facts, availability, [], false, null, Now);
        Assert.Equal(EligibilityDecisions.Unknown, result.Decision);
        Assert.Contains(result.Reasons, r => r.Code == "capability-not-configured");
    }

    [Fact]
    public void Eligibility_Is_Ineligible_When_Qualification_Is_Missing_And_Required()
    {
        var e = Equipment();
        var capability = new EquipmentCapability
        {
            CapabilityId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            OperationCode = "Milling", Source = "Manufacturer manual", Approved = true,
            EffectiveFrom = Today.AddDays(-30)
        };
        var facts = Facts(e, capabilities: [capability]);
        var availability = EquipmentAvailabilityCalculator.Evaluate(e, facts, Today, Now);
        var result = EquipmentEligibilityEvaluator.Evaluate(e, "Milling", facts, availability, [],
            true, Guid.NewGuid(), Now);
        Assert.Equal(EligibilityDecisions.Ineligible, result.Decision);
        Assert.Contains(result.Reasons, r => r.Code == "qualification-missing");
    }

    [Fact]
    public void Eligibility_Is_Ineligible_When_Availability_Is_Blocked()
    {
        var e = Equipment(lifecycle: EquipmentLifecycle.Registered);
        var capability = new EquipmentCapability
        {
            CapabilityId = Guid.NewGuid(), OrgId = e.OrgId, EquipmentId = e.EquipmentId,
            OperationCode = "Milling", Source = "Manufacturer manual", Approved = true,
            EffectiveFrom = Today.AddDays(-30)
        };
        var facts = Facts(e, capabilities: [capability]);
        var availability = EquipmentAvailabilityCalculator.Evaluate(e, facts, Today, Now);
        var result = EquipmentEligibilityEvaluator.Evaluate(e, "Milling", facts, availability, [], false, null, Now);
        Assert.Equal(EligibilityDecisions.Ineligible, result.Decision);
        Assert.Contains(result.Reasons, r => r.Code == "not-commissioned");
    }
}
