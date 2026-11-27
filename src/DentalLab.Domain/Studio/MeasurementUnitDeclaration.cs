// MP15.2: traceable operator unit declaration for one exact asset version.
// This never rewrites the source file or historical measurements; it only applies to
// measurements created after the declaration. "Declared" is deliberately not labelled
// "verified": the operator asserts that the model coordinates are millimetres.

namespace DentalLab.Domain.Studio;

public sealed class MeasurementUnitDeclaration
{
    public Guid DeclarationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; }
    public string SourceSha256 { get; set; } = string.Empty;
    public string Unit { get; set; } = "mm";
    public string UnitState { get; set; } = MeasurementUnitStates.Declared;
    public string? Note { get; set; }
    public Guid DeclaredByMembershipId { get; set; }
    public DateTimeOffset DeclaredAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class MeasurementUnitCatalog
{
    public const string Millimetres = "mm";
    public static readonly string[] All = [Millimetres];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}
