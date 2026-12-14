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
}

public sealed class JobQueueOptions
{
    public const string SectionName = "Jobs";

    [Range(1, 60)] public int PollIntervalSeconds { get; set; } = 5;
    [Range(1, 500)] public int BatchSize { get; set; } = 50;
    [Range(1, 50)] public int MaxAttempts { get; set; } = 10;
    [Range(1, 120)] public int MaxDelayMinutes { get; set; } = 15;
}
