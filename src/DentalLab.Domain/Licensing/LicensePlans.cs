// Licensing: operator-facing plan presets. A preset only supplies a duration and a
// seat default; the issued row always stores concrete values so later preset edits
// never rewrite history. Custom plans are allowed (expiry + seats supplied explicitly).

namespace DentalLab.Domain.Licensing;

public sealed record LicensePlan(string Code, TimeSpan Duration, int? Seats, IReadOnlyList<string> Features)
{
    /// <summary>Seat limit for display: null renders as "unlimited".</summary>
    public bool Unlimited => Seats is null;
}

public static class LicensePlans
{
    public const string Demo24h = "Demo24h";
    public const string Demo7d = "Demo7d";
    public const string Trial30d = "Trial30d";
    public const string Lab1y = "Lab1y";
    public const string Enterprise = "Enterprise";

    /// <summary>Single-organization evaluation license: one day, three seats.</summary>
    public static readonly LicensePlan Demo24hPlan =
        new(Demo24h, TimeSpan.FromHours(24), 3, ["core"]);

    public static readonly LicensePlan Demo7dPlan =
        new(Demo7d, TimeSpan.FromDays(7), 3, ["core"]);

    public static readonly LicensePlan Trial30dPlan =
        new(Trial30d, TimeSpan.FromDays(30), 10, ["core"]);

    public static readonly LicensePlan Lab1yPlan =
        new(Lab1y, TimeSpan.FromDays(365), 25, ["core"]);

    /// <summary>Unlimited seats; the operator still chooses the expiry (default one year).</summary>
    public static readonly LicensePlan EnterprisePlan =
        new(Enterprise, TimeSpan.FromDays(365), null, ["core"]);

    public static IReadOnlyList<LicensePlan> All { get; } =
        [Demo24hPlan, Demo7dPlan, Trial30dPlan, Lab1yPlan, EnterprisePlan];

    public static LicensePlan? Find(string? code) =>
        code is null
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
}
