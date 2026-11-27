// Licensing: one row per issued license. A license binds an organization (tenant)
// and, optionally but preferably, a device/installation. Rows are never deleted:
// expiry and revocation stay visible in history, and the most recently issued row
// governs the organization (see LicenseService). Effective display states such as
// ExpiringSoon/ReadOnly/Tampered are derived by LicensePolicy, never stored — the
// stored Status is only Active or Revoked.

using System.Text.Json;

namespace DentalLab.Domain.Licensing;

/// <summary>Stored row status. The remaining states in <see cref="LicenseStates"/>
/// are derived (display/effective), so a row can never claim them.</summary>
public static class LicenseStatus
{
    public const string Active = "Active";
    public const string Revoked = "Revoked";

    public static readonly string[] All = [Active, Revoked];

    public static bool IsSupported(string? value) =>
        value is not null && All.Contains(value, StringComparer.Ordinal);
}

/// <summary>Every state the app can display or enforce, matching the master brief.</summary>
public static class LicenseStates
{
    public const string Active = "Active";
    public const string ExpiringSoon = "ExpiringSoon";
    public const string ReadOnly = "ReadOnly";
    public const string Expired = "Expired";
    public const string Revoked = "Revoked";
    public const string Tampered = "Tampered";
    public const string DeviceMismatch = "DeviceMismatch";

    public static readonly string[] All =
    [
        Active, ExpiringSoon, ReadOnly, Expired, Revoked, Tampered, DeviceMismatch
    ];
}

/// <summary>How much the license allows. Reads and export are never gated by mode.</summary>
public static class LicenseMode
{
    public const string Active = "Active";
    public const string ReadOnly = "ReadOnly";
    public const string Blocked = "Blocked";

    public static readonly string[] All = [Active, ReadOnly, Blocked];
}

/// <summary>Where the row came from. An offline file never overrides an online issue.</summary>
public static class LicenseSource
{
    public const string Online = "online";
    public const string File = "file";

    public static readonly string[] All = [Online, File];
}

/// <summary>Stable machine-readable codes. The write guard and the API contract use these.</summary>
public static class LicenseCodes
{
    /// <summary>No license row exists for the organization: licensing is not enforced yet.</summary>
    public const string NotRequired = "license-not-required";
    public const string Active = "license-active";
    public const string ExpiringSoon = "license-expiring-soon";
    public const string ReadOnly = "license-read-only";
    public const string Revoked = "license-revoked";
    public const string DeviceMismatch = "license-device-mismatch";
    public const string ClockTampered = "license-clock-tampered";
}

public sealed class License
{
    public Guid LicenseId { get; set; }
    public Guid OrgId { get; set; }

    /// <summary>Installation binding. Null means "any device" (allowed for demos only).</summary>
    public string? DeviceId { get; set; }

    public string PlanCode { get; set; } = string.Empty;

    /// <summary>Member limit. Null means unlimited (Enterprise).</summary>
    public int? Seats { get; set; }

    public string FeaturesJson { get; set; } = "[]";

    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public string Status { get; set; } = LicenseStatus.Active;
    public string Source { get; set; } = LicenseSource.Online;
    public string? Notes { get; set; }

    /// <summary>Operator id/label that issued or last renewed the row.</summary>
    public string? IssuedBy { get; set; }

    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokeReason { get; set; }

    /// <summary>Highest clock value observed while the license was in use. Used to
    /// detect a backwards clock jump (clock-tamper detection), never to extend expiry.</summary>
    public DateTimeOffset? LastSeenAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public IReadOnlyList<string> Features => LicenseFeatures.Deserialize(FeaturesJson);

    public License SetFeatures(IReadOnlyList<string> features)
    {
        FeaturesJson = LicenseFeatures.Serialize(features);
        return this;
    }
}

/// <summary>Entitlement keys are stored as a JSON array with a stable order.</summary>
public static class LicenseFeatures
{
    public static string Serialize(IEnumerable<string> features)
    {
        var clean = features
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return JsonSerializer.Serialize(clean);
    }

    public static IReadOnlyList<string> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }
}
