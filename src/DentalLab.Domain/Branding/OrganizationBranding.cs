// Feature 40: organization branding. Tenant == OrgId (same as Organization);
// branding is org-wide (branches are never isolation boundaries, M01 C2).
// Draft lives on OrganizationBranding; publication is an immutable snapshot
// row (atomic publish = one insert). Domains have their own lifecycle.

namespace DentalLab.Domain.Branding;

public static class BrandingThemeModes
{
    public const string Light = "Light";
    public const string System = "System";
    public static readonly string[] All = [Light, System];
}

/// <summary>Editable draft. Exactly one row per org (unique index).
/// Published state is derived from OrganizationBrandingPublication rows.</summary>
public sealed class OrganizationBranding
{
    public Guid BrandingId { get; set; }
    public Guid OrgId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? WelcomeText { get; set; }
    public Guid? PrimaryLogoAssetId { get; set; }
    public Guid? DarkLogoAssetId { get; set; }
    public Guid? CompactLogoAssetId { get; set; }
    public Guid? FaviconAssetId { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? AccentColor { get; set; }
    public string ThemeMode { get; set; } = BrandingThemeModes.System;
    public string? EmailDisplayName { get; set; }
    public string? EmailFooterText { get; set; }
    public bool EmailUseBrandAccent { get; set; } = true;
    public int DraftVersion { get; set; } = 1;
    public int PublishedVersion { get; set; }
    public Guid? PublishedId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable published snapshot. The published configuration is the
/// latest version row; history is preserved by never updating rows.</summary>
public sealed class OrganizationBrandingPublication
{
    public Guid PublicationId { get; set; }
    public Guid OrgId { get; set; }
    public int Version { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? WelcomeText { get; set; }
    public Guid? PrimaryLogoAssetId { get; set; }
    public Guid? DarkLogoAssetId { get; set; }
    public Guid? CompactLogoAssetId { get; set; }
    public Guid? FaviconAssetId { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? AccentColor { get; set; }
    public string ThemeMode { get; set; } = BrandingThemeModes.System;
    public string? EmailDisplayName { get; set; }
    public string? EmailFooterText { get; set; }
    public bool EmailUseBrandAccent { get; set; } = true;
    public DateTimeOffset PublishedAtUtc { get; set; }
    public Guid PublishedByMembershipId { get; set; }
}

public static class OrganizationDomainStatuses
{
    public const string Draft = "Draft";
    public const string Pending = "Pending";
    public const string Verified = "Verified";
    public const string Active = "Active";
    public const string Failed = "Failed";
    public const string Disabled = "Disabled";
    public const string Removed = "Removed";
    public static readonly string[] All =
        [Draft, Pending, Verified, Active, Failed, Disabled, Removed];
}

public sealed class OrganizationDomain
{
    public Guid DomainId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Normalized hostname: lowercase, no trailing dot, punycode.
    /// Globally unique (unique index) — one owner per domain.</summary>
    public string HostLower { get; set; } = string.Empty;
    public string Status { get; set; } = OrganizationDomainStatuses.Draft;
    /// <summary>Required TXT record value (_brandverify.HostLower). Public by
    /// design (published in DNS); never returned by public endpoints.</summary>
    public string ChallengeToken { get; set; } = string.Empty;
    public DateTimeOffset ChallengeExpiresAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? LastAttemptAtUtc { get; set; }
    public string? LastAttemptResult { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public DateTimeOffset? DisabledAtUtc { get; set; }
    public string? DisabledReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Pure branding validation helpers (no I/O; unit-testable).</summary>
public static class BrandingRules
{
    public const int DisplayNameMax = 120;
    public const int ShortNameMax = 24;
    public const int WelcomeTextMax = 500;
    public const int EmailFooterMax = 500;
    public const int ChallengeTokenBytes = 32;
    public const int ChallengeTtlHours = 48;
    public const int MaxVerificationAttempts = 5;

    private static readonly System.Text.RegularExpressions.Regex HexColor =
        new("^#[0-9a-fA-F]{6}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static bool IsHexColor(string? value) =>
        value is not null && HexColor.IsMatch(value);

    public static string NormalizeHexColor(string value) => value.ToLowerInvariant();

    private static double Linearize(double channel)
    {
        channel /= 255.0;
        return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    public static double Luminance(string hexColor)
    {
        var r = Convert.ToInt32(hexColor.Substring(1, 2), 16);
        var g = Convert.ToInt32(hexColor.Substring(3, 2), 16);
        var b = Convert.ToInt32(hexColor.Substring(5, 2), 16);
        return 0.2126 * Linearize(r) + 0.7152 * Linearize(g) + 0.0722 * Linearize(b);
    }

    /// <summary>WCAG contrast ratio between two hex colors (1–21).</summary>
    public static double ContrastRatio(string hexA, string hexB)
    {
        var l1 = Luminance(hexA);
        var l2 = Luminance(hexB);
        if (l1 < l2) (l1, l2) = (l2, l1);
        return (l1 + 0.05) / (l2 + 0.05);
    }

    /// <summary>Suggest a usable foreground for a brand background: whichever
    /// of white/black meets AA normal-text contrast (4.5), else the better one.</summary>
    public static string SuggestForeground(string backgroundHex)
    {
        const string white = "#ffffff";
        const string black = "#000000";
        var onWhite = ContrastRatio(backgroundHex, white);
        if (onWhite >= 4.5) return white;
        var onBlack = ContrastRatio(backgroundHex, black);
        if (onBlack >= 4.5) return black;
        return onWhite >= onBlack ? white : black;
    }
}
