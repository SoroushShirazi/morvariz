// MP14: parser + geometry algorithm fixtures with mathematically known results.
// Synthetic meshes only; no patient geometry.

using System.Text;
using DentalLab.Application.Mesh;
using DentalLab.Domain.Files;

namespace DentalLab.UnitTests;

public sealed class MeshAnalysisTests
{
    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    private static MeshData ParseObj(string text) =>
        MeshFormatParser.Parse(Ascii(text), "obj", "fixture.obj");

    private static MeshAnalysisOutcome Inspect(MeshData mesh, string name = "fixture.obj") =>
        MeshInspector.Inspect(mesh, name, "model/obj");

    [Fact]
    public void Binary_stl_parses_counts_and_open_boundary()
    {
        var bytes = BinaryStl(new (float, float, float)[]
        {
            (0, 0, 0), (1, 0, 0), (0, 1, 0),
        });
        var detected = MeshFormatParser.Detect(bytes, "tri.stl");
        Assert.True(detected.Supported);
        Assert.Equal("stl-binary", detected.Format);
        var mesh = MeshFormatParser.Parse(bytes, detected.Format, "tri.stl");
        var outcome = Inspect(mesh, "tri.stl");
        Assert.Equal(3, outcome.Metrics.VertexCount);
        Assert.Equal(1, outcome.Metrics.TriangleCount);
        Assert.Equal(1, outcome.Metrics.ComponentCount);
        Assert.Equal(3, outcome.Metrics.BoundaryEdgeCount);
        Assert.Equal(0, outcome.Metrics.NonManifoldEdgeCount);
        Assert.False(outcome.Metrics.UnitsKnown);
        Assert.Equal("coordinate units", outcome.Metrics.UnitLabel);
    }

    [Fact]
    public void Closed_tetrahedron_has_no_boundary_or_winding_inconsistency()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 0 0 1
            f 1 3 2
            f 1 2 4
            f 2 3 4
            f 3 1 4
            """);
        var outcome = Inspect(mesh);
        Assert.Equal(1, outcome.Metrics.ComponentCount);
        Assert.Equal(0, outcome.Metrics.BoundaryEdgeCount);
        Assert.Equal(0, outcome.Metrics.NonManifoldEdgeCount);
        Assert.Equal(0, outcome.Metrics.WindingInconsistentEdgeCount);
        Assert.Equal(6, outcome.Metrics.EdgeCount);
    }

    [Fact]
    public void Disconnected_components_are_reported_neutrally()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 5 0 0
            v 6 0 0
            v 5 1 0
            f 1 2 3
            f 4 5 6
            """);
        var outcome = Inspect(mesh);
        Assert.Equal(2, outcome.Metrics.ComponentCount);
        var finding = Assert.Single(outcome.Findings.Where(f => f.Code == "topology.components"));
        Assert.Equal("info", finding.Severity);
        Assert.Contains("not automatically a defect", finding.Detail);
    }

    [Fact]
    public void Component_sizes_are_exact_triangle_counts()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 1 1 0
            v 5 0 0
            v 6 0 0
            v 5 1 0
            f 1 2 3
            f 2 4 3
            f 5 6 7
            """);
        var outcome = Inspect(mesh);
        Assert.Equal(2, outcome.Metrics.ComponentCount);
        Assert.Equal(2, outcome.Metrics.LargestComponentTriangles);
        Assert.Equal(1, outcome.Metrics.SmallestComponentTriangles);
        var finding = Assert.Single(outcome.Findings.Where(f => f.Code == "topology.components"));
        Assert.Contains("largest 2 triangles, smallest 1", finding.Evidence);
    }

    [Fact]
    public void Surface_area_uses_double_precision_cross_product()
    {
        var mesh = ParseObj("""
            v 100000000 100000000 100000000
            v 100000001 100000000 100000000
            v 100000000 100000001 100000000
            f 1 2 3
            """);
        var outcome = Inspect(mesh);
        Assert.Equal(0.5, outcome.Metrics.SurfaceAreaRaw, 9);
    }

    [Fact]
    public void Duplicate_and_degenerate_faces_are_distinct_findings()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 2 0 0
            f 1 2 3
            f 1 2 3
            f 1 2 4
            """);
        var outcome = Inspect(mesh);
        Assert.Equal(1, outcome.Metrics.DuplicateFaceCount);
        Assert.Equal(1, outcome.Metrics.DegenerateTriangleCount);
        Assert.Contains(outcome.Findings, f => f.Code == "geometry.duplicate-faces");
        Assert.Contains(outcome.Findings, f => f.Code == "geometry.degenerate-faces");
        Assert.Contains(outcome.Checks, c => c.Code == "geometry.self-intersection" &&
            c.Status == MeshCheckStatus.Unsupported);
    }

    [Fact]
    public void Three_faces_sharing_an_edge_are_non_manifold()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 0 -1 0
            v 0 0 1
            f 1 2 3
            f 1 2 4
            f 1 2 5
            """);
        var outcome = Inspect(mesh);
        Assert.True(outcome.Metrics.NonManifoldEdgeCount >= 1);
        Assert.Contains(outcome.Findings, f => f.Code == "topology.non-manifold-edges");
        Assert.DoesNotContain(outcome.Findings, f => f.Code == "topology.boundary-edges" && f.Evidence == "0 boundary edges.");
    }

    [Fact]
    public void Invalid_index_is_rejected_with_a_stable_code()
    {
        var ex = Assert.Throws<MeshParseException>(() => ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            f 1 2 9
            """));
        Assert.Equal("invalid-index", ex.Code);
    }

    [Fact]
    public void Ascii_ply_parses_and_keeps_unknown_units()
    {
        var bytes = Ascii("""
            ply
            format ascii 1.0
            comment synthetic fixture
            element vertex 3
            property float x
            property float y
            property float z
            element face 1
            property list uchar int vertex_indices
            end_header
            0 0 0
            1 0 0
            0 1 0
            3 0 1 2
            """);
        var detected = MeshFormatParser.Detect(bytes, "tri.ply");
        Assert.True(detected.Supported);
        var mesh = MeshFormatParser.Parse(bytes, detected.Format, "tri.ply");
        Assert.Equal("PLY (ASCII)", mesh.Format);
        var outcome = Inspect(mesh, "tri.ply");
        Assert.Equal(1, outcome.Metrics.TriangleCount);
        Assert.False(outcome.Metrics.UnitsKnown);
        Assert.Contains("synthetic fixture", outcome.Metadata["comments"]);
    }

    [Fact]
    public void Glb_is_detected_but_explicitly_unsupported()
    {
        var bytes = new byte[] { (byte)'g', (byte)'l', (byte)'T', (byte)'F', 2, 0, 0, 0, 0, 0, 0, 0 };
        var detected = MeshFormatParser.Detect(bytes, "model.glb");
        Assert.False(detected.Supported);
        Assert.Equal("glb", detected.Format);
        Assert.Contains("not implemented", detected.Reason);
    }

    [Fact]
    public void Extension_mismatch_is_a_finding_not_a_parse_failure()
    {
        var mesh = ParseObj("""
            v 0 0 0
            v 1 0 0
            v 0 1 0
            f 1 2 3
            """);
        var outcome = MeshInspector.Inspect(mesh, "wrong.stl", "model/stl");
        Assert.Contains(outcome.Checks, c => c.Code == "format.extension" && c.Status == MeshCheckStatus.Finding);
        Assert.Equal(1, outcome.Metrics.TriangleCount);
    }

    [Fact]
    public void Derived_drop_degenerate_removes_only_zero_area_faces_and_keeps_source()
    {
        var mesh = new MeshData
        {
            Format = "STL (binary)",
            Vertices =
            [
                new MeshPoint(0, 0, 0), new MeshPoint(1, 0, 0), new MeshPoint(0, 1, 0),
                new MeshPoint(2, 0, 0), new MeshPoint(2, 1, 0),
            ],
            Triangles = [new[] { 0, 1, 2 }, new[] { 0, 1, 1 }, new[] { 0, 3, 4 }],
            IndicesShared = false,
        };

        var result = MeshDerivedOperationEngine.Apply(
            mesh, MeshDerivedOperations.DropDegenerateTriangles);

        Assert.Equal(1, result.RemovedTriangles);
        Assert.Equal(2, result.RemainingTriangles);
        Assert.Equal(3, mesh.Triangles.Count); // source untouched
        Assert.Equal(2, result.Mesh.Triangles.Count);
        Assert.DoesNotContain(result.Mesh.Triangles, t => t[1] == t[2]);
        Assert.Equal("1", result.Mesh.Metadata["removedTriangles"]);
        Assert.Equal("2", result.Mesh.Metadata["remainingTriangles"]);
    }

    [Fact]
    public void Derived_binary_stl_writer_round_trips_surviving_triangles()
    {
        var mesh = new MeshData
        {
            Format = "STL (binary)",
            Vertices = [new MeshPoint(0, 0, 0), new MeshPoint(1, 0, 0), new MeshPoint(0, 1, 0)],
            Triangles = [new[] { 0, 1, 2 }],
            IndicesShared = false,
        };
        var bytes = MeshDerivedOperationEngine.WriteBinaryStl(mesh);
        var detected = MeshFormatParser.Detect(bytes, "derived.stl");
        Assert.True(detected.Supported);
        Assert.Equal("stl-binary", detected.Format);
        var parsed = MeshFormatParser.Parse(bytes, detected.Format, "derived.stl");
        Assert.Single(parsed.Triangles);
        var outcome = Inspect(parsed, "derived.stl");
        Assert.Equal(1, outcome.Metrics.TriangleCount);
        Assert.Equal(3, outcome.Metrics.VertexCount);
    }

    [Fact]
    public void Derived_operation_rejects_unknown_catalog_entries()
    {
        var mesh = new MeshData
        {
            Format = "STL (binary)",
            Vertices = [new MeshPoint(0, 0, 0), new MeshPoint(1, 0, 0), new MeshPoint(0, 1, 0)],
            Triangles = [new[] { 0, 1, 2 }],
            IndicesShared = false,
        };
        var ex = Assert.Throws<MeshParseException>(() =>
            MeshDerivedOperationEngine.Apply(mesh, "remesh-decimate"));
        Assert.Equal("unsupported-operation", ex.Code);
        Assert.False(MeshDerivedOperations.IsSupported("remesh-decimate"));
        Assert.True(MeshDerivedOperations.IsSupported(MeshDerivedOperations.DropDegenerateTriangles));
    }

    private static byte[] BinaryStl((float X, float Y, float Z)[] triangle)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write((uint)(triangle.Length / 3));
        for (var i = 0; i < triangle.Length; i += 3)
        {
            writer.Write(0f); writer.Write(0f); writer.Write(1f);
            for (var j = 0; j < 3; j++)
            {
                writer.Write(triangle[i + j].X);
                writer.Write(triangle[i + j].Y);
                writer.Write(triangle[i + j].Z);
            }
            writer.Write((ushort)0);
        }
        writer.Flush();
        return stream.ToArray();
    }
}
