// MP12: canonical tooth identity over FDI.
// FDI stays the stored clinical identity (`CaseLine.Tooth`); Universal and Palmer are
// display/export notations derived from that identity. Conversions are exhaustive over
// the 32 permanent and 20 deciduous positions and never rewrite case data.
//
// Scope: notation only. This type makes no claim about surfaces, restorations,
// abutment/pontic roles, occlusion, or tooth-to-3D segmentation — none of those
// are stored in the domain today.

using System.Diagnostics.CodeAnalysis;

namespace DentalLab.Domain.Cases;

using DentalLab.Domain.Common;

public enum ToothDentition
{
    Permanent = 0,
    Deciduous = 1
}

public enum ToothArch
{
    Maxilla = 0,
    Mandible = 1
}

public enum ToothKind
{
    Incisor = 0,
    Canine = 1,
    Premolar = 2,
    Molar = 3
}

/// <summary>
/// One canonical tooth position. <see cref="Code"/> is the FDI notation and is the
/// only identity persisted on a case line; the other notations are computed.
/// </summary>
public sealed record ToothPosition(
    string Code,
    ToothDentition Dentition,
    ToothArch Arch,
    int Quadrant,
    int Position,
    ToothKind Kind)
{
    /// <summary>Wire key used by the chart projection (lowercase, stable).</summary>
    public string DentitionKey => Dentition == ToothDentition.Permanent ? "permanent" : "deciduous";

    /// <summary>Wire key used by the chart projection (lowercase, stable).</summary>
    public string ArchKey => Arch == ToothArch.Maxilla ? "maxilla" : "mandible";

    /// <summary>Wire key used by the chart projection (lowercase, stable).</summary>
    public string KindKey => Kind switch
    {
        ToothKind.Incisor => "incisor",
        ToothKind.Canine => "canine",
        ToothKind.Premolar => "premolar",
        _ => "molar"
    };

    /// <summary>Universal notation: 1-32 permanent, A-T deciduous.</summary>
    public string Universal => ToothNumbering.ToUniversal(this);

    /// <summary>Palmer notation: quadrant bracket plus position (1-8) or letter (A-E).</summary>
    public string Palmer => ToothNumbering.ToPalmer(this);
}

public static class ToothNumbering
{
    private static readonly ToothPosition[] Catalog = BuildCatalog();

    private static readonly Dictionary<string, ToothPosition> ByFdi =
        Catalog.ToDictionary(t => t.Code, StringComparer.Ordinal);

    /// <summary>All 52 supported positions in FDI order (permanent 11-48, deciduous 51-85).</summary>
    public static IReadOnlyList<ToothPosition> All => Catalog;

    /// <summary>Format-only FDI check shared by intake, preflight, Studio and the API.
    /// Surrounding whitespace is trimmed; anything outside the 52-position catalog is rejected.</summary>
    public static bool IsValidFdi(string? value) => TryParseFdi(value, out _);

    /// <summary>Result-based FDI parse for business flows: success carries the
    /// canonical <see cref="ToothPosition"/>; failure carries a validation Error
    /// instead of throwing (no exceptions for business failures).</summary>
    public static Result<ToothPosition> ParseFdi(string? value)
    {
        if (TryParseFdi(value, out var position) && position is not null)
            return Result<ToothPosition>.Ok(position);
        return Result<ToothPosition>.Fail(
            Errors.Validation("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));
    }

    public static bool TryParseFdi(string? value, [NotNullWhen(true)] out ToothPosition? position)
    {
        position = null;
        if (string.IsNullOrWhiteSpace(value)) return false;
        return ByFdi.TryGetValue(value.Trim(), out position);
    }

    /// <summary>Universal notation for a canonical position.
    /// Permanent: 1-32 clockwise from upper-right third molar. Deciduous: A-T.</summary>
    public static string ToUniversal(ToothPosition position)
    {
        if (position.Dentition == ToothDentition.Deciduous)
        {
            var index = position.Quadrant switch
            {
                5 => 5 - position.Position,
                6 => 4 + position.Position,
                7 => 15 - position.Position,
                8 => 14 + position.Position,
                _ => throw new ArgumentOutOfRangeException(nameof(position), "Unknown deciduous quadrant.")
            };
            return ((char)('A' + index)).ToString();
        }

        var number = position.Quadrant switch
        {
            1 => 9 - position.Position,
            2 => 8 + position.Position,
            3 => 25 - position.Position,
            4 => 33 - position.Position,
            _ => throw new ArgumentOutOfRangeException(nameof(position), "Unknown permanent quadrant.")
        };
        return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Palmer notation for a canonical position. The bracket marks the quadrant:
    /// UR `8┘`, UL `└1`, LL `┌1`, LR `8┐`; deciduous uses A-E instead of 1-5.</summary>
    public static string ToPalmer(ToothPosition position)
    {
        var mark = position.Dentition == ToothDentition.Deciduous
            ? ((char)('A' + position.Position - 1)).ToString()
            : position.Position.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return position.Quadrant switch
        {
            1 or 5 => $"{mark}┘",
            2 or 6 => $"└{mark}",
            3 or 7 => $"┌{mark}",
            4 or 8 => $"{mark}┐",
            _ => throw new ArgumentOutOfRangeException(nameof(position), "Unknown quadrant.")
        };
    }

    /// <summary>Parses a Universal notation back to the canonical FDI position.
    /// Permanent accepts 1-32; deciduous accepts A-T (case-insensitive).</summary>
    public static bool TryParseUniversal(string? value, [NotNullWhen(true)] out ToothPosition? position)
    {
        position = null;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var token = value.Trim();

        if (token.Length == 1 && char.IsAsciiLetter(token[0]))
        {
            var index = char.ToUpperInvariant(token[0]) - 'A';
            if (index is < 0 or > 19) return false;
            var quadrant = index / 5 + 5;
            var offset = index % 5;
            var primaryPosition = quadrant switch
            {
                5 or 7 => 5 - offset,
                _ => offset + 1
            };
            return ByFdi.TryGetValue($"{quadrant}{primaryPosition}", out position);
        }

        if (!int.TryParse(token, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var number) || number is < 1 or > 32)
            return false;
        if (!string.Equals(token, number.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal))
            return false;

        var permanentQuadrant = number switch
        {
            <= 8 => 1,
            <= 16 => 2,
            <= 24 => 3,
            _ => 4
        };
        var permanentPosition = permanentQuadrant switch
        {
            1 => 9 - number,
            2 => number - 8,
            3 => 25 - number,
            _ => 33 - number
        };
        return ByFdi.TryGetValue($"{permanentQuadrant}{permanentPosition}", out position);
    }

    private static ToothPosition[] BuildCatalog()
    {
        var catalog = new List<ToothPosition>(52);
        foreach (var quadrant in new[] { 1, 2, 3, 4 })
        {
            var arch = quadrant <= 2 ? ToothArch.Maxilla : ToothArch.Mandible;
            for (var position = 1; position <= 8; position++)
                catalog.Add(new($"{quadrant}{position}", ToothDentition.Permanent, arch,
                    quadrant, position, KindOf(position, permanent: true)));
        }
        foreach (var quadrant in new[] { 5, 6, 7, 8 })
        {
            var arch = quadrant <= 6 ? ToothArch.Maxilla : ToothArch.Mandible;
            for (var position = 1; position <= 5; position++)
                catalog.Add(new($"{quadrant}{position}", ToothDentition.Deciduous, arch,
                    quadrant, position, KindOf(position, permanent: false)));
        }
        return [.. catalog];
    }

    private static ToothKind KindOf(int position, bool permanent) => position switch
    {
        1 or 2 => ToothKind.Incisor,
        3 => ToothKind.Canine,
        4 or 5 => permanent ? ToothKind.Premolar : ToothKind.Molar,
        _ => ToothKind.Molar
    };
}
