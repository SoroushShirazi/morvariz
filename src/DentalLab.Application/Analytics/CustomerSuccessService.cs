// Feature 41: customer-success analytics — the ONE authoritative calculation
// for all twelve components. Dashboard, clinic list, drill-down, segments and
// data-quality all consume the same single evaluation pass so numbers can
// never diverge between surfaces. Every window/cap/exclusion is disclosed.
// Times are UTC; date grouping is UTC calendar dates (documented rule).

using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record TrendPoint(
    DateOnly PeriodStart, int Submitted, int Completed, int Complaints, int Feedback);

public sealed record OrderTrendSummary(
    int Submitted, int Accepted, int Completed, int Delivered, int Rejected,
    int Cancelled, int AwaitingAcceptance, int Revised);

public sealed record InteractionSummary(
    int ClinicMessages, int LabMessages, int ClinicTickets,
    int OpenTickets, double? MedianFirstResponseHours, int FirstResponseSamples,
    int MissingResponseStampsExcluded);

public sealed record SatisfactionSummary(
    int FeedbackCount, double? AverageScore, int LowScoreCount,
    string? Note, bool Insufficient);

public sealed record ComplaintSummary(
    int Total, int Open, int Resolved, int ComplaintCategory,
    double? ResolutionRatePercent, int MissingResolvedStamps);

public sealed record QualitySummary(
    int ReworkTasks, int CompletedCasesInWindow,
    double? OnTimeCompletionPercent, int OnTimeCompletionSamples,
    double? OnTimeDeliveryPercent, int OnTimeDeliverySamples,
    int MissingDueDateExcluded, string? Note);

public sealed record DelaySummary(
    int CurrentlyOverdue, int CompletedLate, int DeliveredLate,
    double? AverageLatenessDays, int LatenessSamples, int ActiveDelayClinics);

public sealed record RetentionSummary(
    int Active, int New, int Inactive, int Reactivated, int AtRisk, int InsufficientData);

public sealed record SegmentCount(string Segment, int Count);

public sealed record FollowUpItem(
    Guid ClinicId, string ClinicName, string Segment, int Rank,
    IReadOnlyList<string> Reasons);

public sealed record DataQualityStatus(
    DateTimeOffset? LastSourceEventAtUtc, DateTimeOffset ComputedAtUtc,
    int MetricVersion, int ClinicCapHit, int CaseCapHit, int EventCapHit,
    int NoteCapHit, int TicketCapHit, int FeedbackCapHit, int ShipmentCapHit,
    int ExcludedMissingStamps, string ClockNote);

public sealed record CustomerSuccessOverview(
    DateOnly From, DateOnly To, int WindowDays,
    OrderTrendSummary Orders, InteractionSummary Interactions,
    SatisfactionSummary Satisfaction, ComplaintSummary Complaints,
    QualitySummary Quality, DelaySummary Delays, RetentionSummary Retention,
    IReadOnlyList<SegmentCount> Segments, IReadOnlyList<TrendPoint> Trend,
    IReadOnlyList<FollowUpItem> FollowUps, DataQualityStatus DataQuality);

public sealed record CustomerSuccessClinicRow(
    Guid ClinicId, string ClinicName, string? AccountStatus, string Segment,
    int SubmittedInWindow, int OpenComplaints, int OpenTickets, int LowFeedback,
    int CurrentlyOverdue, int? DaysSinceLastSubmission, int FollowUpRank,
    IReadOnlyList<string> Reasons);

public sealed record CustomerSuccessClinicDetail(
    CustomerSuccessClinicRow Summary,
    IReadOnlyList<TrendPoint> Trend,
    IReadOnlyList<SegmentHistoryPoint> SegmentHistory,
    IReadOnlyList<string> ContributingRecords);

public sealed record SegmentHistoryPoint(string Segment, DateOnly EvaluatedOn, string ReasonFlags);

public sealed class CustomerSuccessService(
    ICustomerSuccessStore store,
    IDentistPortalScopeStore portalScopes,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IUnitOfWork uow,
    IClock clock)
{
    public const int DefaultWindowDays = 90;
    public const int MaxWindowDays = 366;
    public const int ClinicCap = 500;
    public const int PointCap = 20000;

    private sealed record ClinicEval(
        CustomerClinicPoint Clinic, int SubmittedInWindow, int SubmittedEver,
        int? DaysSinceLastSubmission, bool FirstEverInWindow,
        bool OpenComplaint, bool LowRecentFeedback, bool ActiveDelay,
        int OpenTickets, int ClinicMessages, int LabMessages, int FeedbackCount,
        double FeedbackScoreSum, int FeedbackLow, int CurrentlyOverdue,
        IReadOnlyList<string> Reasons, string Segment);

    private sealed record RawAggregates(
        List<CustomerCasePoint> Cases, List<CustomerTicketPoint> Tickets,
        List<CustomerFeedbackPoint> Feedback, List<CustomerShipmentPoint> Shipments,
        CustomerReworkCounts Rework, int OpenComplaintsTotal, int ClinicTicketsTotal,
        IReadOnlyList<ClinicEval> Evals, QualitySummary Quality,
        OrderTrendSummary Orders, InteractionSummary Interactions,
        SatisfactionSummary Satisfaction, ComplaintSummary Complaints,
        DelaySummary Delays, DataQualityStatus DataQuality,
        Caps Caps);

    private sealed record Caps(
        bool Clinics, bool Cases, bool Events, bool Notes, bool Tickets, bool Feedback, bool Shipments);

    private async Task<Result> RequireAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("customer-success.read")) return Result.Fail(Errors.Forbidden());
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result.Fail(Errors.AuthenticationFailed());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        return Result.Ok();
    }

    private static DateOnly UtcDate(DateTimeOffset value) =>
        DateOnly.FromDateTime(value.UtcDateTime.Date);

    private static DateOnly WeekStart(DateOnly day)
    {
        var offset = ((int)day.DayOfWeek + 6) % 7; // Monday start
        return day.AddDays(-offset);
    }

    public async Task<Result<CustomerSuccessOverview>> GetOverviewAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, ct);
        if (gate.IsFailure) return Result<CustomerSuccessOverview>.Fail(gate.Error);
        var window = ResolveWindow(from, to);
        if (window.IsFailure) return Result<CustomerSuccessOverview>.Fail(window.Error);
        var (startDate, endDate, windowDays) = window.Value;

        var raw = await EvaluateAsync(ctx, startDate, endDate, ct);
        var trend = BuildTrend(raw.Cases, raw.Tickets, raw.Feedback, startDate, endDate);
        var segments = raw.Evals.GroupBy(e => e.Segment)
            .Select(g => new SegmentCount(g.Key, g.Count()))
            .OrderByDescending(s => s.Count).ToList();
        var followUps = raw.Evals
            .Select(e => (Eval: e, Rank: FollowUpRank(e)))
            .Where(x => x.Rank > 0)
            .OrderByDescending(x => x.Rank)
            .ThenBy(x => x.Eval.Clinic.Name)
            .Take(50)
            .Select(x => new FollowUpItem(x.Eval.Clinic.ClinicId, x.Eval.Clinic.Name,
                x.Eval.Segment, x.Rank, x.Eval.Reasons))
            .ToList();
        var retention = new RetentionSummary(
            raw.Evals.Count(e => e.Segment is "highly-active" or "regular" or "low-activity" or "reactivated"),
            raw.Evals.Count(e => e.Segment == "new"),
            raw.Evals.Count(e => e.Segment == "inactive"),
            raw.Evals.Count(e => e.Segment == "reactivated"),
            raw.Evals.Count(e => e.Segment == "at-risk"),
            raw.Evals.Count(e => e.Segment == "insufficient-data"));

        var overview = new CustomerSuccessOverview(
            startDate, endDate, windowDays, raw.Orders, raw.Interactions,
            raw.Satisfaction, raw.Complaints, raw.Quality, raw.Delays, retention,
            segments, trend, followUps, raw.DataQuality);
        // Segment history is today's classification only: persisting a historical
        // window under today's date would poison the recorded history.
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.Date);
        if (endDate == today)
            await PersistSegmentsAsync(ctx, raw.Evals, today, ct);
        return Result<CustomerSuccessOverview>.Ok(overview);
    }

    public async Task<Result<IReadOnlyList<CustomerSuccessClinicRow>>> ListClinicsAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, string? segment, int page, int pageSize,
        CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<CustomerSuccessClinicRow>>.Fail(gate.Error);
        var window = ResolveWindow(from, to);
        if (window.IsFailure) return Result<IReadOnlyList<CustomerSuccessClinicRow>>.Fail(window.Error);
        var (startDate, endDate, _) = window.Value;
        var raw = await EvaluateAsync(ctx, startDate, endDate, ct);

        IEnumerable<ClinicEval> filtered = raw.Evals;
        if (!string.IsNullOrWhiteSpace(segment))
        {
            var normalized = segment.Trim();
            if (CustomerSuccessRules.FindSegment(normalized) is null)
                return Result<IReadOnlyList<CustomerSuccessClinicRow>>.Fail(Errors.Validation("Unknown segment."));
            filtered = filtered.Where(e => e.Segment == normalized);
        }
        var rows = filtered
            .OrderByDescending(FollowUpRank)
            .ThenBy(e => e.Clinic.Name)
            .Skip(Math.Max(0, page - 1) * Math.Clamp(pageSize, 1, 200))
            .Take(Math.Clamp(pageSize, 1, 200))
            .Select(ToRow).ToList();
        return Result<IReadOnlyList<CustomerSuccessClinicRow>>.Ok(rows);
    }

    public async Task<Result<CustomerSuccessClinicDetail>> GetClinicAsync(
        MembershipContext ctx, Guid clinicId, DateOnly? from, DateOnly? to,
        CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, ct);
        if (gate.IsFailure) return Result<CustomerSuccessClinicDetail>.Fail(gate.Error);
        var window = ResolveWindow(from, to);
        if (window.IsFailure) return Result<CustomerSuccessClinicDetail>.Fail(window.Error);
        var (startDate, endDate, _) = window.Value;
        var raw = await EvaluateAsync(ctx, startDate, endDate, ct);
        var eval = raw.Evals.FirstOrDefault(e => e.Clinic.ClinicId == clinicId);
        if (eval is null)
            return Result<CustomerSuccessClinicDetail>.Fail(Errors.NotFound("clinic", clinicId.ToString()));

        var clinicCases = raw.Cases.Where(c => c.ClinicId == clinicId).ToList();
        var trend = BuildTrend(clinicCases,
            raw.Tickets.Where(t => t.ClinicId == clinicId),
            raw.Feedback.Where(f => f.ClinicId == clinicId), startDate, endDate);
        var history = (await store.ListAssignmentsSinceAsync(ctx.OrgId,
            startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-366), 200, ct))
            .Where(a => a.ClinicId == clinicId)
            .OrderBy(a => a.EvaluationDateUtc)
            .Select(a => new SegmentHistoryPoint(a.Segment,
                DateOnly.FromDateTime(a.EvaluationDateUtc.UtcDateTime), a.ReasonFlags))
            .ToList();
        return Result<CustomerSuccessClinicDetail>.Ok(
            new CustomerSuccessClinicDetail(ToRow(eval), trend, history, eval.Reasons.ToList()));
    }

    public async Task<Result<IReadOnlyList<SegmentCount>>> GetSegmentsAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<SegmentCount>>.Fail(gate.Error);
        var window = ResolveWindow(from, to);
        if (window.IsFailure) return Result<IReadOnlyList<SegmentCount>>.Fail(window.Error);
        var (startDate, endDate, _) = window.Value;
        var raw = await EvaluateAsync(ctx, startDate, endDate, ct);
        var counts = raw.Evals.GroupBy(e => e.Segment)
            .Select(g => new SegmentCount(g.Key, g.Count()))
            .OrderByDescending(s => s.Count).ToList();
        return Result<IReadOnlyList<SegmentCount>>.Ok(counts);
    }

    public async Task<Result<DataQualityStatus>> GetDataQualityAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, ct);
        if (gate.IsFailure) return Result<DataQualityStatus>.Fail(gate.Error);
        var window = ResolveWindow(from, to);
        if (window.IsFailure) return Result<DataQualityStatus>.Fail(window.Error);
        var (startDate, endDate, _) = window.Value;
        var raw = await EvaluateAsync(ctx, startDate, endDate, ct);
        return Result<DataQualityStatus>.Ok(raw.DataQuality);
    }

    // ---------------- internals ----------------

    private Result<(DateOnly Start, DateOnly End, int Days)> ResolveWindow(DateOnly? from, DateOnly? to)
    {
        var end = to ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.Date);
        var start = from ?? end.AddDays(-(DefaultWindowDays - 1));
        if (start > end) return Result<(DateOnly, DateOnly, int)>.Fail(Errors.Validation(
            "The start date must not be after the end date."));
        var days = end.DayNumber - start.DayNumber + 1;
        if (days > MaxWindowDays) return Result<(DateOnly, DateOnly, int)>.Fail(Errors.Validation(
            $"The date range must not exceed {MaxWindowDays} days."));
        return Result<(DateOnly, DateOnly, int)>.Ok((start, end, days));
    }

    private async Task<RawAggregates> EvaluateAsync(
        MembershipContext ctx, DateOnly startDate, DateOnly endDate, CancellationToken ct)
    {
        var since = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var until = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.Date);
        var clinics = await store.ListClinicsAsync(ctx.OrgId, ClinicCap, ct);
        var cases = await store.ListCasePointsAsync(ctx.OrgId, since, PointCap, ct);
        var events = await store.ListCaseEventPointsAsync(ctx.OrgId, since, until, PointCap, ct);
        var notes = await store.ListNotePointsAsync(ctx.OrgId, since, until, PointCap, ct);
        var tickets = await store.ListTicketPointsAsync(ctx.OrgId, since, until, PointCap, ct);
        var feedback = await store.ListFeedbackPointsAsync(ctx.OrgId, since, until, PointCap, ct);
        var shipments = await store.ListShipmentPointsAsync(ctx.OrgId, since, until, PointCap, ct);
        var rework = await store.CountReworkAsync(ctx.OrgId, since, until, ct);

        var portalScoped = new HashSet<Guid>();
        var authors = notes.Select(n => n.AuthorMembershipId)
            .Concat(tickets.Select(t => t.CreatedByMembershipId)).Distinct().Take(5000);
        foreach (var author in authors)
            if (await portalScopes.GetByMembershipAsync(author, ct) is not null)
                portalScoped.Add(author);

        var casesByClinic = cases.GroupBy(c => c.ClinicId).ToDictionary(g => g.Key, g => g.ToList());
        var ticketsByClinic = tickets.GroupBy(t => t.ClinicId).ToDictionary(g => g.Key, g => g.ToList());
        var feedbackByClinic = feedback.GroupBy(f => f.ClinicId).ToDictionary(g => g.Key, g => g.ToList());
        var notesByClinic = notes.GroupBy(n => n.ClinicId).ToDictionary(g => g.Key, g => g.ToList());

        var evals = new List<ClinicEval>();
        foreach (var clinic in clinics)
        {
            var clinicCases = casesByClinic.GetValueOrDefault(clinic.ClinicId) ?? [];
            var loopTickets = ticketsByClinic.GetValueOrDefault(clinic.ClinicId) ?? [];
            var clinicFeedback = feedbackByClinic.GetValueOrDefault(clinic.ClinicId) ?? [];
            var clinicNotes = notesByClinic.GetValueOrDefault(clinic.ClinicId) ?? [];

            var submitted = clinicCases
                .Where(c => c.SubmittedAtUtc.HasValue
                    && UtcDate(c.SubmittedAtUtc.Value) >= startDate
                    && UtcDate(c.SubmittedAtUtc.Value) <= endDate).ToList();
            var submittedEver = clinicCases.Count(c => c.SubmittedAtUtc.HasValue);
            DateOnly? lastSubmission = null;
            var earliest = DateTimeOffset.MaxValue;
            foreach (var c in clinicCases.Where(c => c.SubmittedAtUtc.HasValue))
            {
                var d = UtcDate(c.SubmittedAtUtc!.Value);
                if (lastSubmission is null || d > lastSubmission) lastSubmission = d;
                if (c.SubmittedAtUtc.Value < earliest) earliest = c.SubmittedAtUtc.Value;
            }
            int? daysSince = lastSubmission is { } l ? today.DayNumber - l.DayNumber : null;
            var firstEverInWindow = submittedEver > 0
                && submitted.Count > 0
                && submitted.Any(s => s.SubmittedAtUtc!.Value == earliest);

            var openComplaints = loopTickets.Count(t => t.Category == "Complaint"
                && t.Status is "Open" or "InProgress" or "WaitingOnClinic");
            var lowFeedback = clinicFeedback
                .Count(f => f.Score <= CustomerSuccessRules.LowFeedbackMaxScore);
            var openCases = clinicCases
                .Where(c => c.Status is "Draft" or "Submitted" or "Accepted").ToList();
            var overdue = openCases.Count(c => c.DueDate.HasValue && c.DueDate.Value < today);

            var messages = clinicNotes.Where(n => n.Kind == "Message").ToList();
            var clinicMessages = messages.Count(n => portalScoped.Contains(n.AuthorMembershipId));
            var labMessages = messages.Count - clinicMessages;
            var openTickets = loopTickets.Count(t => t.Status is "Open" or "InProgress" or "WaitingOnClinic");

            var segment = CustomerSuccessRules.ResolveSegment(
                submitted.Count, submittedEver, daysSince, firstEverInWindow,
                openComplaints > 0, lowFeedback > 0);

            var reasons = new List<string>();
            if (openComplaints > 0) reasons.Add("open-complaint");
            if (overdue > 0) reasons.Add("active-delay");
            if (lowFeedback > 0) reasons.Add("low-feedback");
            if (segment is "inactive" or "at-risk") reasons.Add("inactive");

            evals.Add(new ClinicEval(clinic, submitted.Count, submittedEver, daysSince,
                firstEverInWindow, openComplaints > 0, lowFeedback > 0, overdue > 0,
                openTickets, clinicMessages, labMessages,
                clinicFeedback.Count, clinicFeedback.Sum(f => (double)f.Score),
                lowFeedback, overdue, reasons, segment));
        }

        // ---- org-level aggregates from the SAME point lists ----
        var orderSubmitted = cases.Count(c => c.SubmittedAtUtc.HasValue
            && UtcDate(c.SubmittedAtUtc.Value) >= startDate && UtcDate(c.SubmittedAtUtc.Value) <= endDate);
        var orderAccepted = cases.Count(c => c.Status == "Accepted" && c.DecidedAtUtc.HasValue
            && UtcDate(c.DecidedAtUtc.Value) >= startDate && UtcDate(c.DecidedAtUtc.Value) <= endDate);
        var orderCompleted = cases.Count(c => c.Status == "Completed" && c.DecidedAtUtc.HasValue
            && UtcDate(c.DecidedAtUtc.Value) >= startDate && UtcDate(c.DecidedAtUtc.Value) <= endDate);
        var orderRejected = cases.Count(c => c.Status == "Rejected" && c.DecidedAtUtc.HasValue
            && UtcDate(c.DecidedAtUtc.Value) >= startDate && UtcDate(c.DecidedAtUtc.Value) <= endDate);
        var orderCancelled = cases.Count(c => c.Status == "Cancelled" && c.DecidedAtUtc.HasValue
            && UtcDate(c.DecidedAtUtc.Value) >= startDate && UtcDate(c.DecidedAtUtc.Value) <= endDate);
        var awaiting = cases.Count(c => c.Status == "Submitted");
        var delivered = shipments.Count(s => s.DeliveredAtUtc.HasValue
            && UtcDate(s.DeliveredAtUtc.Value) >= startDate && UtcDate(s.DeliveredAtUtc.Value) <= endDate);
        var revised = events.Count(e => e.Action is "case.revised" or "case.design-revision-created");
        var orders = new OrderTrendSummary(orderSubmitted, orderAccepted, orderCompleted,
            delivered, orderRejected, orderCancelled, awaiting, revised);

        var clinicMessagesTotal = evals.Sum(e => e.ClinicMessages);
        var labMessagesTotal = evals.Sum(e => e.LabMessages);
        var portalTickets = tickets.Where(t => portalScoped.Contains(t.CreatedByMembershipId)).ToList();
        var responseHours = new List<double>();
        var missingResponse = 0;
        foreach (var t in portalTickets)
        {
            if (t.FirstResponseAtUtc is { } r)
                responseHours.Add((r - t.CreatedAtUtc).TotalHours);
            else missingResponse++;
        }
        double? medianHours = responseHours.Count > 0
            ? Median(responseHours.OrderBy(h => h).ToList()) : null;
        var openTicketsTotal = tickets.Count(t => t.Status is "Open" or "InProgress" or "WaitingOnClinic");
        var interactions = new InteractionSummary(
            clinicMessagesTotal, labMessagesTotal, portalTickets.Count,
            openTicketsTotal, medianHours, responseHours.Count, missingResponse);

        var feedbackCount = evals.Sum(e => e.FeedbackCount);
        var feedbackSum = evals.Sum(e => e.FeedbackScoreSum);
        var feedbackLow = evals.Sum(e => e.FeedbackLow);
        var satisfaction = new SatisfactionSummary(
            feedbackCount, feedbackCount > 0 ? feedbackSum / feedbackCount : null,
            feedbackLow,
            feedbackCount is > 0 and < 3 ? "Small sample: treat the average as indicative only." : null,
            feedbackCount == 0);

        var complaintTickets = tickets.Where(t => t.Category == "Complaint").ToList();
        var complaintsOpen = complaintTickets.Count(t => t.Status is "Open" or "InProgress" or "WaitingOnClinic");
        var complaintsResolved = complaintTickets.Count(t => t.Status is "Resolved" or "Closed");
        var complaintsMissing = complaintTickets.Count(t => t.ResolvedAtUtc is null
            && t.Status is "Resolved" or "Closed");
        var complaints = new ComplaintSummary(
            complaintTickets.Count, complaintsOpen, complaintsResolved,
            complaintTickets.Count, // category: total complaint-category tickets
            complaintTickets.Count > 0
                ? 100.0 * complaintsResolved / complaintTickets.Count : null,
            complaintsMissing);

        // ---- delays ----
        var overdueNow = cases.Count(c => c.Status is "Draft" or "Submitted" or "Accepted"
            && c.DueDate.HasValue && c.DueDate.Value < today);
        var completedLateRows = cases.Where(c => c.Status == "Completed"
            && c.DecidedAtUtc.HasValue && c.DueDate.HasValue
            && UtcDate(c.DecidedAtUtc.Value) > c.DueDate.Value).ToList();
        var caseDueByCase = cases.Where(c => c.DueDate.HasValue)
            .ToDictionary(c => c.CaseId, c => c.DueDate!.Value);
        var deliveredLateRows = shipments.Where(s => s.DeliveredAtUtc.HasValue
            && caseDueByCase.ContainsKey(s.CaseId)
            && UtcDate(s.DeliveredAtUtc.Value) > caseDueByCase[s.CaseId]).ToList();
        var latenessDays = completedLateRows
            .Select(c => (double)(UtcDate(c.DecidedAtUtc!.Value).DayNumber - c.DueDate!.Value.DayNumber))
            .ToList();
        var delays = new DelaySummary(
            overdueNow, completedLateRows.Count, deliveredLateRows.Count,
            latenessDays.Count > 0 ? latenessDays.Average() : null,
            latenessDays.Count, evals.Count(e => e.CurrentlyOverdue > 0));

        // ---- quality ----
        var completedInWindow = cases.Where(c => c.Status == "Completed"
            && c.DecidedAtUtc.HasValue
            && UtcDate(c.DecidedAtUtc.Value) >= startDate
            && UtcDate(c.DecidedAtUtc.Value) <= endDate).ToList();
        var withDue = completedInWindow.Where(c => c.DueDate.HasValue).ToList();
        var onTime = withDue.Count(c => UtcDate(c.DecidedAtUtc!.Value) <= c.DueDate!.Value);
        var deliveredWithDue = shipments.Where(s => s.DeliveredAtUtc.HasValue
            && caseDueByCase.ContainsKey(s.CaseId)
            && UtcDate(s.DeliveredAtUtc.Value) >= startDate
            && UtcDate(s.DeliveredAtUtc.Value) <= endDate).ToList();
        var onTimeDelivery = deliveredWithDue.Count(s =>
            UtcDate(s.DeliveredAtUtc!.Value) <= caseDueByCase[s.CaseId]);
        var quality = new QualitySummary(
            rework.ReworkTasks, rework.CompletedCases,
            withDue.Count > 0 ? 100.0 * onTime / withDue.Count : null, withDue.Count,
            deliveredWithDue.Count > 0 ? 100.0 * onTimeDelivery / deliveredWithDue.Count : null,
            deliveredWithDue.Count,
            completedInWindow.Count - withDue.Count,
            "On-time compares actual completion/delivery UTC dates to the case DueDate; calendar days.");

        var lastSource = new[]
        {
            cases.Select(c => c.CreatedAtUtc).DefaultIfEmpty().Max(),
            events.Select(e => e.CreatedAtUtc).DefaultIfEmpty().Max(),
            notes.Select(n => n.CreatedAtUtc).DefaultIfEmpty().Max(),
            tickets.Select(t => t.CreatedAtUtc).DefaultIfEmpty().Max(),
            feedback.Select(f => f.CreatedAtUtc).DefaultIfEmpty().Max(),
        }.Max();
        var excluded = cases.Count(c => c.Status == "Completed" && c.DecidedAtUtc is null);
        var dataQuality = new DataQualityStatus(
            lastSource, clock.UtcNow, MetricVersions.Current,
            clinics.Count >= ClinicCap ? 1 : 0, cases.Count >= PointCap ? 1 : 0,
            events.Count >= PointCap ? 1 : 0, notes.Count >= PointCap ? 1 : 0,
            tickets.Count >= PointCap ? 1 : 0, feedback.Count >= PointCap ? 1 : 0,
            shipments.Count >= PointCap ? 1 : 0, excluded,
            "All times UTC; calendar elapsed time (no business-hours/SLA policy exists).");

        return new RawAggregates(cases, tickets, feedback, shipments, rework,
            complaintsOpen, portalTickets.Count, evals, quality, orders, interactions,
            satisfaction, complaints, delays, dataQuality,
            new Caps(clinics.Count >= ClinicCap, cases.Count >= PointCap,
                events.Count >= PointCap, notes.Count >= PointCap,
                tickets.Count >= PointCap, feedback.Count >= PointCap,
                shipments.Count >= PointCap));
    }

    private static double Median(List<double> sorted)
    {
        var n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2.0;
    }

    private static int FollowUpRank(ClinicEval e) =>
        CustomerSuccessRules.FollowUpRank(e.OpenComplaint, e.LowRecentFeedback,
            e.ActiveDelay, e.Segment is "inactive" or "at-risk");

    private CustomerSuccessClinicRow ToRow(ClinicEval e) => new(
        e.Clinic.ClinicId, e.Clinic.Name, e.Clinic.AccountStatus, e.Segment,
        e.SubmittedInWindow, e.OpenComplaint ? 1 : 0, e.OpenTickets, e.FeedbackLow,
        e.CurrentlyOverdue, e.DaysSinceLastSubmission, FollowUpRank(e), e.Reasons);

    private static List<TrendPoint> BuildTrend(
        List<CustomerCasePoint> cases, IEnumerable<CustomerTicketPoint> tickets,
        IEnumerable<CustomerFeedbackPoint> feedback, DateOnly start, DateOnly end)
    {
        var weeks = new Dictionary<DateOnly, TrendPoint>();
        for (var day = WeekStart(start); day <= end; day = day.AddDays(7))
            weeks[day] = new TrendPoint(day, 0, 0, 0, 0);
        foreach (var c in cases)
        {
            if (c.SubmittedAtUtc is { } s)
            {
                var key = WeekStart(UtcDate(s));
                if (weeks.TryGetValue(key, out var p)) weeks[key] = p with { Submitted = p.Submitted + 1 };
            }
            if (c.Status == "Completed" && c.DecidedAtUtc is { } d)
            {
                var key = WeekStart(UtcDate(d));
                if (weeks.TryGetValue(key, out var p)) weeks[key] = p with { Completed = p.Completed + 1 };
            }
        }
        foreach (var t in tickets)
        {
            if (t.Category != "Complaint") continue;
            var key = WeekStart(UtcDate(t.CreatedAtUtc));
            if (weeks.TryGetValue(key, out var p)) weeks[key] = p with { Complaints = p.Complaints + 1 };
        }
        foreach (var f in feedback)
        {
            var key = WeekStart(UtcDate(f.CreatedAtUtc));
            if (weeks.TryGetValue(key, out var p)) weeks[key] = p with { Feedback = p.Feedback + 1 };
        }
        return weeks.OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList();
    }

    private async Task PersistSegmentsAsync(
        MembershipContext ctx, IReadOnlyList<ClinicEval> evals, DateOnly evaluationDate, CancellationToken ct)
    {
        var dateUtc = evaluationDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        foreach (var eval in evals)
        {
            try
            {
                if (await store.GetAssignmentAsync(ctx.OrgId, eval.Clinic.ClinicId, dateUtc, ct) is not null)
                    continue;
                await store.AddAssignmentAsync(new CustomerSegmentAssignment
                {
                    AssignmentId = Guid.NewGuid(), OrgId = ctx.OrgId,
                    ClinicId = eval.Clinic.ClinicId, Segment = eval.Segment,
                    RulesVersion = MetricVersions.Current,
                    ReasonFlags = string.Join(";", eval.Reasons),
                    EvaluationDateUtc = dateUtc, EvaluatedAtUtc = clock.UtcNow
                }, ct);
            }
            catch (ConcurrencyConflictException)
            {
                // Another run recorded this clinic/date first — skip.
            }
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { /* idempotent best-effort history */ }
    }
}
