// M03: health-check thresholds (validated at startup). Lives in Infrastructure because the
// probes that consume it live here too — Api must never touch EF (dependency-rules.md).

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Infrastructure.Health;

public sealed class HealthOptions
{
    public const string SectionName = "Health";

    [Range(1, 1440)] public int OutboxOverdueMinutes { get; set; } = 30;
    [Range(0, 100000)] public int MaxOverdueOutboxMessages { get; set; } = 100;
}
