// MP14: pure mesh analysis models. No EF, no HTTP, no clinical semantics.
// Coordinates are raw model coordinates; units are only claimed when the format
// declares them (none of STL/OBJ/ASCII-PLY do).

namespace DentalLab.Application.Mesh;

public sealed record MeshPoint(double X, double Y, double Z);

public sealed record MeshBounds(
    double MinX, double MinY, double MinZ,
    double MaxX, double MaxY, double MaxZ)
{
    public double SizeX => MaxX - MinX;
    public double SizeY => MaxY - MinY;
    public double SizeZ => MaxZ - MinZ;
    public MeshPoint Center => new((MinX + MaxX) / 2, (MinY + MaxY) / 2, (MinZ + MaxZ) / 2);
}

public sealed class MeshData
{
    public required string Format { get; init; }
    public required IReadOnlyList<MeshPoint> Vertices { get; init; }
    /// <summary>Triangle index triples. For STL these are 3*N sequential indices
    /// (no shared topology in the format); the inspector welds exact coordinates
    /// before topology checks.</summary>
    public required IReadOnlyList<int[]> Triangles { get; init; }
    public bool IndicesShared { get; init; }
    public IReadOnlyList<string> ObjectNames { get; init; } = [];
    public IReadOnlyList<string> MaterialNames { get; init; } = [];
    public IReadOnlyDictionary<string, string> Metadata { get; init; } =
        new Dictionary<string, string>();
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public string? DeclaredUnits { get; init; }
}

public sealed class MeshParseException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public static class MeshLimits
{
    public const long MaxFileBytes = 64L * 1024 * 1024;
    public const int MaxVertices = 4_000_000;
    public const int MaxTriangles = 2_000_000;
}
