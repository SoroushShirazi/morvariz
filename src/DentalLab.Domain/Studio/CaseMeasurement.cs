// Studio: persisted surface measurements taken on a case's 3D asset.
// Coordinates are stored in the *model* coordinate space of the asset (the geometry as parsed),
// never in screen/world space, so re-opening the same asset restores the exact points.
// STL/PLY/OBJ carry no physical unit; ScaleIsMillimetres records an explicit operator assertion
// ("this model is in mm") and nothing more — it is never inferred from the file.
// Rows are append/delete only (no silent edits): a measurement is evidence, not a draft.

namespace DentalLab.Domain.Studio;

public sealed class CaseMeasurement
{
    public Guid CaseMeasurementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    public string Label { get; set; } = string.Empty;
    public double AX { get; set; }
    public double AY { get; set; }
    public double AZ { get; set; }
    public double BX { get; set; }
    public double BY { get; set; }
    public double BZ { get; set; }
    /// <summary>Euclidean distance in model units, recomputed by the server from A/B.</summary>
    public double DistanceModelUnits { get; set; }
    /// <summary>True only when the operator explicitly asserted the model is in millimetres.</summary>
    public bool ScaleIsMillimetres { get; set; }
    /// <summary>MP15: exact measurement type (distance/angle/bounds). Legacy rows default to distance.</summary>
    public string Type { get; set; } = MeasurementTypes.Distance;
    /// <summary>MP15: mathematical method. Never derived from display strings.</summary>
    public string Method { get; set; } = MeasurementMethods.Euclidean3D;
    /// <summary>MP15: asset version at the time of measurement; null for pre-MP15 rows.</summary>
    public int? AssetVersion { get; set; }
    /// <summary>MP15: SHA-256 of the exact source bytes.</summary>
    public string? SourceSha256 { get; set; }
    /// <summary>MP15: coordinate space of all stored anchors.</summary>
    public string CoordinateSpace { get; set; } = MeasurementScopes.MeshLocal;
    /// <summary>MP15: unit interpretation state; never inferred from a filename.</summary>
    public string UnitState { get; set; } = MeasurementUnitStates.Unknown;
    public string UnitLabel { get; set; } = MeasurementAlgorithm.UnverifiedUnitLabel;
    /// <summary>MP15: JSON array of reference anchors (x/y/z and optional face index).</summary>
    public string? AnchorsJson { get; set; }
    /// <summary>MP15: type-specific result detail (e.g. bounds X/Y/Z).</summary>
    public string? ResultDetailJson { get; set; }
    /// <summary>MP15: decimated surface-path points for the mesh-edge method.</summary>
    public string? PathJson { get; set; }
    /// <summary>MP15: algorithm version used for the stored result.</summary>
    public string? AlgorithmVersion { get; set; }
    /// <summary>MP15: optional user-declared correspondence across compatible records.
    /// Comparison never assumes two records describe the same feature without it.</summary>
    public string? FeatureKey { get; set; }
    public string? Note { get; set; }
    public double? ResultValue { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    /// <summary>Batch84: FDI tooth code the operator associates with this
    /// measurement, if any. Validated when present; never inferred from geometry.</summary>
    public string? Tooth { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
