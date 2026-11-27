// M03 foundation: outbox mechanics (ADR-0010). Options validated at startup (ValidateOnStart).

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    [Range(1, 60)] public int PollIntervalSeconds { get; set; } = 5;
    [Range(1, 500)] public int BatchSize { get; set; } = 50;
    [Range(1, 50)] public int MaxAttempts { get; set; } = 10;
    [Range(1, 120)] public int MaxDelayMinutes { get; set; } = 15;
    /// <summary>Single-flight lease held by a relay from claim until the dispatch
    /// outcome is saved. A crash between claim and dispatch only delays redelivery
    /// until the lease expires — never loss, never concurrent duplicate.</summary>
    [Range(5, 3600)] public int ClaimLeaseSeconds { get; set; } = 300;
}

public sealed class JobQueueOptions
{
    public const string SectionName = "Jobs";

    [Range(1, 60)] public int PollIntervalSeconds { get; set; } = 5;
    [Range(1, 500)] public int BatchSize { get; set; } = 50;
    [Range(1, 50)] public int MaxAttempts { get; set; } = 10;
    [Range(1, 120)] public int MaxDelayMinutes { get; set; } = 15;
}
