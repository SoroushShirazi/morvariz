// M05: shared read models for CRM screens (service-owned shapes, not HTTP contracts).

namespace DentalLab.Application.Crm;

public sealed record ClinicDetails(
    Guid ClinicId, string Name, string? ContactName, string? Email, string? Phone,
    string? Address, string? Preferences, bool ContactConsent, string? PreferredChannel,
    bool IsActive, DateTimeOffset CreatedAtUtc, int DentistCount,
    // Base64 rowversion token (see RowVersionCodec) — echo as expectedRowVersion on updates.
    string? RowVersion = null);

public sealed record DentistDetails(
    Guid DentistId, Guid ClinicId, string FullName, string? Email, string? Phone,
    string? Specialty, bool IsActive);

// G38: clinic relationship intelligence (read-only aggregation over real records).
// Every figure traces to persisted rows; warnings fire only on counted records.
// Financial is present only for callers with finance.read; deliveries only with
// shipping.read. No scores, probabilities, or sentiment — only counted facts.
public sealed record ClinicCaseSummary(
    int Total, int Open, int Completed, int CancelledOrRejected, int OverdueOpen);

public sealed record ClinicDeliverySummary(
    int Delivered, int OnTime, int Failed, int Returned, int OutForDelivery);

public sealed record ClinicFeedbackSummary(
    int Count, double? AverageScore, int UnhappyCount);

public sealed record ClinicBalance(
    string Currency, decimal Outstanding, decimal Overdue);

public sealed record ClinicRecentCase(
    Guid CaseId, string CaseNumber, string Status, DateTimeOffset CreatedAtUtc);

public sealed record ClinicRecentFeedback(
    Guid CaseId, string CaseNumber, int Score, string? Comment, DateTimeOffset CreatedAtUtc);

public sealed record ClinicTicketItem(
    Guid TicketId, string Title, string Status, Guid CaseId, DateTimeOffset CreatedAtUtc);

public sealed record ClinicWarning(
    string Key, int Count);

public sealed record ClinicIntelligence(
    Guid ClinicId, string ClinicName, DateTimeOffset AsOfUtc,
    ClinicCaseSummary Cases, ClinicDeliverySummary? Deliveries,
    ClinicFeedbackSummary Feedback, IReadOnlyList<ClinicBalance>? Financial,
    IReadOnlyList<ClinicRecentCase> RecentCases,
    IReadOnlyList<ClinicRecentFeedback> RecentFeedback,
    IReadOnlyList<ClinicWarning> Warnings, IReadOnlyList<ClinicTicketItem>? Tickets, bool Truncated);

// G39: clinic onboarding journey (read-only progress over persisted records).
// Step keys are stable codes; the API never returns localized strings. All five
// steps are required (P2413 lists every one with no optional marking). A gated
// step (missing permission) keeps the clinic incomplete — completeness is never
// claimed without seeing every step.
public sealed record OnboardingStep(
    string Key, bool Complete, bool Gated, IReadOnlyList<string> Missing);

public sealed record ClinicOnboarding(
    Guid ClinicId, string ClinicName, bool Complete,
    int CompletedCount, int RequiredCount,
    IReadOnlyList<OnboardingStep> Steps, DateTimeOffset AsOfUtc);

public sealed record OnboardingOverviewItem(
    Guid ClinicId, string ClinicName, bool Complete,
    int CompletedCount, int RequiredCount, IReadOnlyList<string> IncompleteSteps);

public sealed record OnboardingOverview(
    IReadOnlyList<OnboardingOverviewItem> Items, int Total, bool Truncated);
