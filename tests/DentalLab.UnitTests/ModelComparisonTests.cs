// MP16: independent geometry fixtures for sampled nearest-surface comparison.
// Synthetic coordinates only.

using DentalLab.Application.Comparison;
using DentalLab.Application.Mesh;

namespace DentalLab.UnitTests;

public sealed class ModelComparisonTests
{
    private static MeshData Triangle(double z = 0) => new()
    {
        Format = "STL (ASCII)",
        Vertices =
        [
            new MeshPoint(0, 0, z), new MeshPoint(10, 0, z), new MeshPoint(0, 10, z)
        ],
        Triangles = [new[] { 0, 1, 2 }],
        IndicesShared = true,
    };

    [Fact]
    public void Same_binary_reports_exact_identity_without_geometry_metrics()
    {
        var result = ModelComparisonGeometry.Compare(
            Triangle(), Triangle(), exactBinary: true, "coordinate units", true, null);
        Assert.True(result.Available);
        Assert.True(result.ExactBinary);
        Assert.Equal(0, result.SymmetricMax);
        Assert.Empty(result.Heatmap);
    }

    [Fact]
    public void Identical_geometry_without_binary_identity_has_zero_distance()
    {
        var result = ModelComparisonGeometry.Compare(
            Triangle(), Triangle(), exactBinary: false, "coordinate units", true, null);
        Assert.True(result.Available);
        Assert.False(result.ExactBinary);
        Assert.Equal(0, result.SourceToTarget!.Max, 9);
        Assert.Equal(0, result.TargetToSource!.Max, 9);
        Assert.Equal(0, result.SymmetricMax!.Value, 9);
    }

    [Fact]
    public void Plane_offset_produces_known_unsigned_distances()
    {
        var result = ModelComparisonGeometry.Compare(
            Triangle(0), Triangle(5), exactBinary: false, "coordinate units", true, null);
        Assert.True(result.Available);
        Assert.Equal(5, result.SourceToTarget!.Max, 6);
        Assert.Equal(5, result.TargetToSource!.Max, 6);
        Assert.Equal(5, result.SymmetricMax!.Value, 6);
        Assert.Equal(5, result.HeatmapMax!.Value, 6);
        Assert.All(result.Heatmap, p => Assert.Equal(5, p.Distance, 6));
    }

    [Fact]
    public void Unit_mismatch_keeps_structure_but_reports_geometry_unavailable()
    {
        var result = ModelComparisonGeometry.Compare(
            Triangle(), Triangle(), false, "coordinate units", false,
            "Different unit contexts.");
        Assert.False(result.Available);
        Assert.Equal("Different unit contexts.", result.UnavailableReason);
        Assert.Null(result.SourceToTarget);
        Assert.Empty(result.Heatmap);
    }

    [Fact]
    public void Heatmap_is_deterministic_and_bounded()
    {
        var a = ModelComparisonGeometry.Compare(Triangle(), Triangle(2), false, "u", true, null);
        var b = ModelComparisonGeometry.Compare(Triangle(), Triangle(2), false, "u", true, null);
        Assert.Equal(a.Heatmap.Count, b.Heatmap.Count);
        Assert.Equal(a.Heatmap.Select(p => p.Distance), b.Heatmap.Select(p => p.Distance));
        Assert.True(a.Heatmap.Count > 0);
        Assert.True(a.HeatmapSampleCount <= ModelComparisonGeometry.MaxHeatmapSamples);
    }

    [Fact]
    public void Degenerate_collinear_triangle_uses_edge_distance_and_stays_finite()
    {
        var degenerate = new MeshData
        {
            Format = "STL (ASCII)",
            Vertices = [new MeshPoint(0, 0, 5), new MeshPoint(10, 0, 5), new MeshPoint(20, 0, 5)],
            Triangles = [new[] { 0, 1, 2 }],
            IndicesShared = true,
        };
        var result = ModelComparisonGeometry.Compare(
            Triangle(), degenerate, exactBinary: false, "coordinate units", true, null);
        Assert.True(result.Available);
        Assert.NotNull(result.SourceToTarget);
        Assert.NotNull(result.TargetToSource);
        Assert.True(double.IsFinite(result.SourceToTarget!.Mean));
        Assert.True(double.IsFinite(result.TargetToSource!.Max));
        Assert.True(double.IsFinite(result.SymmetricMax!.Value));
        Assert.All(result.Heatmap, p => Assert.True(double.IsFinite(p.Distance)));
    }

    [Fact]
    public void Non_finite_coordinates_are_reported_unavailable_without_metrics()
    {
        var invalid = new MeshData
        {
            Format = "STL (ASCII)",
            Vertices = [new MeshPoint(double.NaN, 0, 0), new MeshPoint(10, 0, 0), new MeshPoint(0, 10, 0)],
            Triangles = [new[] { 0, 1, 2 }],
            IndicesShared = true,
        };
        var result = ModelComparisonGeometry.Compare(
            invalid, Triangle(), exactBinary: false, "coordinate units", true, null);
        Assert.False(result.Available);
        Assert.Null(result.SourceToTarget);
        Assert.Null(result.TargetToSource);
        Assert.Null(result.SymmetricMax);
        Assert.Empty(result.Heatmap);
        Assert.Contains("finite", result.UnavailableReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Sample_budgets_are_enforced_for_dense_meshes()
    {
        var vertices = new List<MeshPoint>();
        for (var i = 0; i < 2400; i++) vertices.Add(new MeshPoint(i, 0, 0));
        var mesh = new MeshData
        {
            Format = "STL (ASCII)",
            Vertices = vertices,
            Triangles = [new[] { 0, 1, 2 }],
            IndicesShared = true,
        };
        var result = ModelComparisonGeometry.Compare(mesh, mesh, false, "u", true, null);
        Assert.True(result.Available);
        Assert.True(result.SourceToTarget!.SampleCount <= ModelComparisonGeometry.MaxSamplesPerDirection);
        Assert.True(result.TargetToSource!.SampleCount <= ModelComparisonGeometry.MaxSamplesPerDirection);
        Assert.True(result.HeatmapSampleCount <= ModelComparisonGeometry.MaxHeatmapSamples);
    }
}
