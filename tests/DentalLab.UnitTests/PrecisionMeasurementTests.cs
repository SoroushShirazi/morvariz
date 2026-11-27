// MP15: mathematically known measurement fixtures. Synthetic coordinates only.
// These tests validate the pure geometry engine independently of HTTP or UI.

using DentalLab.Application.Mesh;
using DentalLab.Application.Studio;

namespace DentalLab.UnitTests;

public sealed class PrecisionMeasurementTests
{
    private static MeasurementAnchor P(double x, double y, double z) => new(x, y, z);

    [Fact]
    public void Distance_uses_euclidean_3d_and_handles_signs_and_scale()
    {
        Assert.Equal(5d, MeasurementGeometry.Distance(P(0, 0, 0), P(3, 4, 0)), 12);
        Assert.Equal(Math.Sqrt(41), MeasurementGeometry.Distance(P(-1, -2, -3), P(2, 2, 1)), 12);
        Assert.Equal(1_000_000d, MeasurementGeometry.Distance(P(0, 0, 0), P(1_000_000, 0, 0)), 9);
        Assert.Equal(1e-9, MeasurementGeometry.Distance(P(0, 0, 0), P(1e-9, 0, 0)), 15);
        Assert.Equal(0d, MeasurementGeometry.Distance(P(1, 2, 3), P(1, 2, 3)), 12);
    }

    [Theory]
    [InlineData(1, 0, 0, 0, 1, 0, 90)]
    [InlineData(1, 0, 0, 1, 1, 0, 45)]
    [InlineData(1, 0, 0, -1, 1, 0, 135)]
    [InlineData(1, 0, 0, -1, 0, 0, 180)]
    [InlineData(0, 0, 1, 0, 1, 0, 90)]
    public void Angle_is_unsigned_degrees_at_the_middle_reference(
        double ax, double ay, double az, double cx, double cy, double cz, double expected)
    {
        var angle = MeasurementGeometry.AngleDegrees(
            P(ax, ay, az), P(0, 0, 0), P(cx, cy, cz));
        Assert.Equal(expected, angle, 9);
    }

    [Fact]
    public void Angle_rejects_degenerate_rays()
    {
        var vertex = P(5, 5, 5);
        var ex = Assert.Throws<MeasurementGeometryException>(() =>
            MeasurementGeometry.AngleDegrees(vertex, vertex, P(6, 5, 5)));
        Assert.Equal("degenerate-angle", ex.Code);

        ex = Assert.Throws<MeasurementGeometryException>(() =>
            MeasurementGeometry.AngleDegrees(P(4, 5, 5), vertex, vertex));
        Assert.Equal("degenerate-angle", ex.Code);
    }

    [Fact]
    public void Bounding_box_reports_local_axis_extents_and_diagonal()
    {
        var box = MeasurementGeometry.Aabb(
        [
            new MeshPoint(1, 2, 3), new MeshPoint(-1, 5, 3), new MeshPoint(4, -2, 9)
        ]);
        Assert.Equal(-1, box.MinX);
        Assert.Equal(-2, box.MinY);
        Assert.Equal(3, box.MinZ);
        Assert.Equal(4, box.MaxX);
        Assert.Equal(5, box.MaxY);
        Assert.Equal(9, box.MaxZ);
        Assert.Equal(5, box.SizeX, 12);
        Assert.Equal(7, box.SizeY, 12);
        Assert.Equal(6, box.SizeZ, 12);
        Assert.Equal(Math.Sqrt(25 + 49 + 36), box.Diagonal, 12);
    }

    [Fact]
    public void Bounding_box_rejects_empty_or_non_finite_geometry()
    {
        Assert.Throws<MeasurementGeometryException>(() => MeasurementGeometry.Aabb([]));
        Assert.Throws<MeasurementGeometryException>(() =>
            MeasurementGeometry.Aabb([new MeshPoint(double.NaN, 0, 0)]));
    }

    [Fact]
    public void Section_of_a_flat_quad_produces_adjacent_real_segments_with_known_length()
    {
        var mesh = Quad();
        var section = MeasurementGeometry.Section(mesh,
            new MeshPoint(0, 0.5, 0), new MeshPoint(0, 1, 0));

        Assert.Equal(2, section.Segments.Count);
        Assert.Equal(1d, section.TotalLength, 9);
        Assert.All(section.Segments, s => Assert.Equal(0.5, s.Ay, 9));
        Assert.NotNull(section.Bounds);
        Assert.Equal(0, section.Bounds!.SizeY, 9);
        Assert.Equal(1, section.Bounds.SizeX, 9);
    }

    [Fact]
    public void Section_removes_duplicate_triangle_intersections()
    {
        var mesh = Quad();
        var duplicated = new MeshData
        {
            Format = mesh.Format,
            Vertices = mesh.Vertices,
            Triangles = [mesh.Triangles[0], mesh.Triangles[0]],
            IndicesShared = true,
        };
        var section = MeasurementGeometry.Section(duplicated,
            new MeshPoint(0, 0.5, 0), new MeshPoint(0, 1, 0));
        Assert.Single(section.Segments);
    }

    [Fact]
    public void Section_parallel_to_the_mesh_and_coplanar_with_the_mesh_are_not_fabricated()
    {
        var mesh = Quad();
        Assert.Empty(MeasurementGeometry.Section(mesh,
            new MeshPoint(0, 0, 0.5), new MeshPoint(0, 0, 1)).Segments);
        Assert.Empty(MeasurementGeometry.Section(mesh,
            new MeshPoint(0, 0, 0), new MeshPoint(0, 0, 1)).Segments);
    }

    [Fact]
    public void Section_rejects_a_zero_normal()
    {
        var ex = Assert.Throws<MeasurementGeometryException>(() =>
            MeasurementGeometry.Section(Quad(), new MeshPoint(0, 0, 0), new MeshPoint(0, 0, 0)));
        Assert.Equal("invalid-plane", ex.Code);
    }

    [Fact]
    public void Surface_path_follows_mesh_edges_and_projects_to_nearest_vertices()
    {
        var mesh = Grid();
        var path = MeasurementGeometry.SurfaceShortestPath(mesh,
            new MeshPoint(0.05, 0.05, 0), new MeshPoint(1.95, 1.95, 0));
        Assert.NotNull(path);
        Assert.Equal(2 * Math.Sqrt(2), path!.Length, 9); // two real triangle-diagonal edges
        Assert.Equal(0, path.Start.X, 9);
        Assert.Equal(0, path.Start.Y, 9);
        Assert.Equal(2, path.End.X, 9);
        Assert.Equal(2, path.End.Y, 9);
        Assert.True(path.StartProjectedToNearestVertex);
        Assert.True(path.EndProjectedToNearestVertex);
        Assert.True(path.GraphVertexCount >= 9);
        Assert.True(path.Points.Count >= 2);
    }

    [Fact]
    public void Surface_path_is_absent_for_disconnected_components()
    {
        var mesh = new MeshData
        {
            Format = "STL (ASCII)",
            Vertices =
            [
                new MeshPoint(0, 0, 0), new MeshPoint(1, 0, 0), new MeshPoint(0, 1, 0),
                new MeshPoint(10, 0, 0), new MeshPoint(11, 0, 0), new MeshPoint(10, 1, 0),
            ],
            Triangles = [new[] { 0, 1, 2 }, new[] { 3, 4, 5 }],
            IndicesShared = true,
        };
        Assert.Null(MeasurementGeometry.SurfaceShortestPath(mesh,
            new MeshPoint(0, 0, 0), new MeshPoint(10, 0, 0)));
    }

    private static MeshData Grid()
    {
        var vertices = new List<MeshPoint>();
        for (var y = 0; y <= 2; y++)
            for (var x = 0; x <= 2; x++)
                vertices.Add(new MeshPoint(x, y, 0));
        var triangles = new List<int[]>();
        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 2; x++)
            {
                var a = y * 3 + x;
                var b = a + 1;
                var c = a + 3;
                var d = c + 1;
                triangles.Add([a, b, d]);
                triangles.Add([a, d, c]);
            }
        }
        return new MeshData
        {
            Format = "STL (ASCII)",
            Vertices = vertices,
            Triangles = triangles,
            IndicesShared = true,
        };
    }

    private static MeshData Quad() => new()
    {
        Format = "STL (ASCII)",
        Vertices =
        [
            new MeshPoint(0, 0, 0), new MeshPoint(1, 0, 0),
            new MeshPoint(1, 1, 0), new MeshPoint(0, 1, 0)
        ],
        Triangles = [new[] { 0, 1, 2 }, new[] { 0, 2, 3 }],
        IndicesShared = true,
    };
}
