// Licensing: the access-mode table from the master brief, expressed once as a pure
// function so every surface (guard, middleware, banner) reads the same answer.
// Fail closed on writes, open on reads: expiry/revocation/device-mismatch/clock
// tampering never block sign-in, reads or export.

namespace DentalLab.Domain.Licensing;

/// <summary>Effective mode + stable code for one evaluation. <see cref="AllowsWrites"/>
/// is deliberately a function of the mode, never of the code.</summary>
public sealed record LicenseEvaluation(string Mode, string Code)
{
    public bool AllowsWrites => string.Equals(Mode, LicenseMode.Active, StringComparison.Ordinal);
}

public static class LicensePolicy
{
    /// <summary>Within 72 hours of expiry the app shows a warning but stays fully usable.</summary>
    public static readonly TimeSpan ExpiringSoonWindow = TimeSpan.FromHours(72);

    /// <summary>A backwards clock jump larger than this is treated as tampering.</summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromHours(1);

    /// <summary>An organization with no license row at all is unmanaged: licensing
    /// is enforced the moment the operator issues the first row for that org.</summary>
    public static readonly LicenseEvaluation Unlicensed = new(LicenseMode.Active, LicenseCodes.NotRequired);

    /// <summary>
    /// Evaluates the access mode. Precedence is deliberate: revocation (permanent
    /// operator decision) outranks device binding, which outranks clock tampering,
    /// which outranks expiry — a revoked license must read as revoked everywhere.
    /// </summary>
    public static LicenseEvaluation Evaluate(
        License? license, DateTimeOffset nowUtc, string? deviceId, DateTimeOffset? lastSeenAtUtc)
    {
        if (license is null) return Unlicensed;

        if (string.Equals(license.Status, LicenseStatus.Revoked, StringComparison.Ordinal))
            return new LicenseEvaluation(LicenseMode.Blocked, LicenseCodes.Revoked);

        if (!DeviceMatches(license.DeviceId, deviceId))
            return new LicenseEvaluation(LicenseMode.ReadOnly, LicenseCodes.DeviceMismatch);

        if (lastSeenAtUtc is { } lastSeen && nowUtc < lastSeen - ClockTolerance)
            return new LicenseEvaluation(LicenseMode.ReadOnly, LicenseCodes.ClockTampered);

        if (nowUtc >= license.ExpiresAtUtc)
            return new LicenseEvaluation(LicenseMode.ReadOnly, LicenseCodes.ReadOnly);

        if (license.ExpiresAtUtc - nowUtc <= ExpiringSoonWindow)
            return new LicenseEvaluation(LicenseMode.Active, LicenseCodes.ExpiringSoon);

        return new LicenseEvaluation(LicenseMode.Active, LicenseCodes.Active);
    }

    /// <summary>Display label for one row (the brief's seven states).</summary>
    public static string DisplayStatus(
        License? license, DateTimeOffset nowUtc, string? deviceId, DateTimeOffset? lastSeenAtUtc)
    {
        if (license is null) return LicenseStates.Active;
        if (string.Equals(license.Status, LicenseStatus.Revoked, StringComparison.Ordinal))
            return LicenseStates.Revoked;
        if (!DeviceMatches(license.DeviceId, deviceId)) return LicenseStates.DeviceMismatch;
        if (lastSeenAtUtc is { } lastSeen && nowUtc < lastSeen - ClockTolerance) return LicenseStates.Tampered;
        if (nowUtc >= license.ExpiresAtUtc) return LicenseStates.Expired;
        if (license.ExpiresAtUtc - nowUtc <= ExpiringSoonWindow) return LicenseStates.ExpiringSoon;
        return LicenseStates.Active;
    }

    /// <summary>A null bound device means "any device". Comparison trims and ignores case,
    /// because device ids are operator-typed, never a secret.</summary>
    public static bool DeviceMatches(string? boundDeviceId, string? currentDeviceId)
    {
        if (string.IsNullOrWhiteSpace(boundDeviceId)) return true;
        if (string.IsNullOrWhiteSpace(currentDeviceId)) return false;
        return string.Equals(boundDeviceId.Trim(), currentDeviceId.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static long RemainingSeconds(License? license, DateTimeOffset nowUtc)
    {
        if (license is null || license.ExpiresAtUtc <= nowUtc) return 0;
        return (long)Math.Floor((license.ExpiresAtUtc - nowUtc).TotalSeconds);
    }
}
