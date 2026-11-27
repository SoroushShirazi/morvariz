// MP14: conservative derived operation. Only degenerate triangles are removed;
// no vertex welding, smoothing, boolean ops, or normal rewriting of surviving
// faces. Output is binary STL and is uploaded as a new asset version.

namespace DentalLab.Application.Mesh;

public sealed record MeshDeriveResult(MeshData Mesh, int RemovedTriangles, int RemainingTriangles);

public static class MeshDerivedOperationEngine
{
    public const string AlgorithmVersion = "mp14.derive.1";

    public static MeshDeriveResult Apply(MeshData mesh, string operation)
    {
        if (operation != DentalLab.Domain.Files.MeshDerivedOperations.DropDegenerateTriangles)
            throw new MeshParseException("unsupported-operation", "Only drop-degenerate-triangles is supported.");

        var extent = 1d;
        if (mesh.Vertices.Count > 0)
        {
            var minX = mesh.Vertices.Min(v => v.X); var maxX = mesh.Vertices.Max(v => v.X);
            var minY = mesh.Vertices.Min(v => v.Y); var maxY = mesh.Vertices.Max(v => v.Y);
            var minZ = mesh.Vertices.Min(v => v.Z); var maxZ = mesh.Vertices.Max(v => v.Z);
            extent = Math.Max(1d, Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ)));
        }
        var eps = Math.Max(1e-12, extent * extent * 1e-10);
        var kept = new List<int[]>(mesh.Triangles.Count);
        foreach (var triangle in mesh.Triangles)
        {
            if (triangle.Length != 3) continue;
            var a = mesh.Vertices[triangle[0]];
            var b = mesh.Vertices[triangle[1]];
            var c = mesh.Vertices[triangle[2]];
            var same = triangle[0] == triangle[1] || triangle[1] == triangle[2] || triangle[0] == triangle[2];
            if (same || Area(a, b, c) <= eps) continue;
            kept.Add(triangle);
        }

        var derived = new MeshData
        {
            Format = "STL (binary)",
            Vertices = mesh.Vertices,
            Triangles = kept,
            IndicesShared = mesh.IndicesShared,
            ObjectNames = mesh.ObjectNames,
            MaterialNames = mesh.MaterialNames,
            Metadata = new Dictionary<string, string>(mesh.Metadata)
            {
                ["derivedOperation"] = operation,
                ["derivedAlgorithm"] = AlgorithmVersion,
                ["removedTriangles"] = (mesh.Triangles.Count - kept.Count).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["remainingTriangles"] = kept.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            },
            Warnings = ["Derived geometry: only degenerate triangles were removed. Source geometry remains unchanged."],
        };
        return new MeshDeriveResult(derived, mesh.Triangles.Count - kept.Count, kept.Count);
    }

    public static byte[] WriteBinaryStl(MeshData mesh)
    {
        using var stream = new MemoryStream(84 + mesh.Triangles.Count * 50);
        using var writer = new BinaryWriter(stream);
        var header = new byte[80];
        var label = System.Text.Encoding.ASCII.GetBytes("DentalLab derived mesh");
        Array.Copy(label, header, Math.Min(label.Length, header.Length));
        writer.Write(header);
        writer.Write((uint)mesh.Triangles.Count);
        foreach (var triangle in mesh.Triangles)
        {
            var a = mesh.Vertices[triangle[0]];
            var b = mesh.Vertices[triangle[1]];
            var c = mesh.Vertices[triangle[2]];
            var normal = Normal(a, b, c);
            writer.Write((float)normal.X); writer.Write((float)normal.Y); writer.Write((float)normal.Z);
            foreach (var point in new[] { a, b, c })
            {
                writer.Write((float)point.X); writer.Write((float)point.Y); writer.Write((float)point.Z);
            }
            writer.Write((ushort)0);
        }
        writer.Flush();
        return stream.ToArray();
    }

    private static double Area(MeshPoint a, MeshPoint b, MeshPoint c)
    {
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;
        var cx = aby * acz - abz * acy;
        var cy = abz * acx - abx * acz;
        var cz = abx * acy - aby * acx;
        return 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz);
    }

    private static MeshPoint Normal(MeshPoint a, MeshPoint b, MeshPoint c)
    {
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;
        var nx = aby * acz - abz * acy;
        var ny = abz * acx - abx * acz;
        var nz = abx * acy - aby * acx;
        var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        return len <= 0 ? new MeshPoint(0, 0, 0) : new MeshPoint(nx / len, ny / len, nz / len);
    }
}
