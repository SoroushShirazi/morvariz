// MP15: closed catalogs for precision measurement records.
// A record stores one of these exact values; unknown strings are rejected by the
// application service. Methods are intentionally narrow so the UI never implies a
// capability that is not implemented.

namespace DentalLab.Domain.Studio;

public static class MeasurementTypes
{
    public const string Distance = "distance";
    public const string Angle = "angle";
    public const string Bounds = "bounds";
    public const string SurfaceDistance = "surface-distance";
    public static readonly string[] All = [Distance, Angle, Bounds, SurfaceDistance];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class MeasurementMethods
{
    public const string Euclidean3D = "euclidean-3d";
    public const string ThreePointAngle = "three-point-angle";
    public const string LocalAabb = "local-aabb";
    public const string SurfaceEdgeDijkstra = "surface-edge-dijkstra";
    public static readonly string[] All = [Euclidean3D, ThreePointAngle, LocalAabb, SurfaceEdgeDijkstra];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);

    public static string ForType(string type) => type switch
    {
        MeasurementTypes.Distance => Euclidean3D,
        MeasurementTypes.Angle => ThreePointAngle,
        MeasurementTypes.SurfaceDistance => SurfaceEdgeDijkstra,
        _ => LocalAabb
    };
}

public static class MeasurementUnitStates
{
    /// <summary>Server-supported STL/OBJ/PLY-ASCII carry no verified physical unit.</summary>
    public const string Unknown = "unknown";
    /// <summary>MP15.2: an authorized user declared that the exact version coordinates are millimetres.
    /// This is a traceable operator assertion, not independent physical verification.</summary>
    public const string Declared = "declared";
    public static readonly string[] All = [Unknown, Declared];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class MeasurementScopes
{
    /// <summary>Coordinates are the parsed mesh coordinates, before any viewer transform.</summary>
    public const string MeshLocal = "mesh-local";
    public static readonly string[] All = [MeshLocal];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class MeasurementAlgorithm
{
    public const string Version = "mp15.2";
    public const string UnverifiedUnitLabel = "coordinate units";
    public const string DeclaredMillimetreLabel = "mm";
}
