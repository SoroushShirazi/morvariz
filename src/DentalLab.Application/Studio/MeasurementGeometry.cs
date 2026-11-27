// MP15: pure measurement mathematics. No EF, no HTTP, no viewer state.
// All values are computed from mesh-local coordinates (the parsed coordinates of
// the exact asset version). Units are not inferred here.

using DentalLab.Application.Mesh;

namespace DentalLab.Application.Studio;

public sealed record MeasurementAnchor(double X, double Y, double Z, int? FaceIndex = null);

public sealed record MeasurementAabb(
    double MinX, double MinY, double MinZ,
    double MaxX, double MaxY, double MaxZ)
{
    public double SizeX => MaxX - MinX;
    public double SizeY => MaxY - MinY;
    public double SizeZ => MaxZ - MinZ;
    public double Diagonal => Math.Sqrt(SizeX * SizeX + SizeY * SizeY + SizeZ * SizeZ);
}

public sealed record MeasurementSectionSegment(
    double Ax, double Ay, double Az, double Bx, double By, double Bz);

public sealed record MeasurementSectionResult(
    IReadOnlyList<MeasurementSectionSegment> Segments,
    double TotalLength,
    MeasurementAabb? Bounds,
    bool Truncated);

public sealed record SurfacePathPoint(double X, double Y, double Z);

public sealed record SurfacePathResult(
    double Length,
    IReadOnlyList<SurfacePathPoint> Points,
    SurfacePathPoint Start,
    SurfacePathPoint End,
    bool StartProjectedToNearestVertex,
    bool EndProjectedToNearestVertex,
    bool Truncated,
    int GraphVertexCount,
    int GraphEdgeCount);

public sealed class MeasurementGeometryException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public static class MeasurementGeometry
{
    /// <summary>Euclidean distance between two mesh-local points.</summary>
    public static double Distance(MeasurementAnchor a, MeasurementAnchor b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>Unsigned angle in degrees at <paramref name="vertex"/>, in the plane
    /// defined by the three points (0..180). Throws when either ray is degenerate.</summary>
    public static double AngleDegrees(MeasurementAnchor first, MeasurementAnchor vertex, MeasurementAnchor second)
    {
        var ax = first.X - vertex.X;
        var ay = first.Y - vertex.Y;
        var az = first.Z - vertex.Z;
        var bx = second.X - vertex.X;
        var by = second.Y - vertex.Y;
        var bz = second.Z - vertex.Z;
        var la = Math.Sqrt(ax * ax + ay * ay + az * az);
        var lb = Math.Sqrt(bx * bx + by * by + bz * bz);
        var scale = Math.Max(1d, Math.Max(Math.Abs(first.X), Math.Max(Math.Abs(first.Y), Math.Abs(first.Z))));
        var epsilon = scale * 1e-12;
        if (la <= epsilon || lb <= epsilon)
            throw new MeasurementGeometryException("degenerate-angle",
                "Angle references must define two non-zero rays.");

        var dot = ax * bx + ay * by + az * bz;
        var cosine = Math.Clamp(dot / (la * lb), -1d, 1d);
        return Math.Acos(cosine) * (180d / Math.PI);
    }

    public static MeasurementAabb Aabb(IReadOnlyList<MeshPoint> points)
    {
        if (points.Count == 0)
            throw new MeasurementGeometryException("empty-geometry", "The source mesh has no vertices.");

        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var minZ = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var maxZ = double.NegativeInfinity;
        foreach (var point in points)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || !double.IsFinite(point.Z))
                throw new MeasurementGeometryException("invalid-geometry", "The source mesh contains non-finite coordinates.");
            minX = Math.Min(minX, point.X); maxX = Math.Max(maxX, point.X);
            minY = Math.Min(minY, point.Y); maxY = Math.Max(maxY, point.Y);
            minZ = Math.Min(minZ, point.Z); maxZ = Math.Max(maxZ, point.Z);
        }
        return new MeasurementAabb(minX, minY, minZ, maxX, maxY, maxZ);
    }

    /// <summary>Real triangle/plane intersection. Only triangle edges crossing the plane
    /// produce segments. Coplanar triangles are skipped (they do not define a unique
    /// section curve). Duplicate segments are removed. This is a computed section curve,
    /// not a clipping-plane preview.</summary>
    public static MeasurementSectionResult Section(MeshData mesh, MeshPoint origin, MeshPoint normal)
    {
        var length = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y + normal.Z * normal.Z);
        if (!double.IsFinite(length) || length <= 1e-12)
            throw new MeasurementGeometryException("invalid-plane", "The section plane normal must be non-zero.");
        var nx = normal.X / length;
        var ny = normal.Y / length;
        var nz = normal.Z / length;

        var bounds = mesh.Vertices.Count > 0 ? Aabb(mesh.Vertices) : null;
        var extent = bounds is null ? 1d : Math.Max(1d, Math.Max(bounds.SizeX, Math.Max(bounds.SizeY, bounds.SizeZ)));
        var epsilon = extent * 1e-9;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var segments = new List<MeasurementSectionSegment>();
        const int maxSegments = 100_000;
        var truncated = false;

        foreach (var triangle in mesh.Triangles)
        {
            if (triangle.Length != 3) continue;
            var p0 = mesh.Vertices[triangle[0]];
            var p1 = mesh.Vertices[triangle[1]];
            var p2 = mesh.Vertices[triangle[2]];
            var d0 = (p0.X - origin.X) * nx + (p0.Y - origin.Y) * ny + (p0.Z - origin.Z) * nz;
            var d1 = (p1.X - origin.X) * nx + (p1.Y - origin.Y) * ny + (p1.Z - origin.Z) * nz;
            var d2 = (p2.X - origin.X) * nx + (p2.Y - origin.Y) * ny + (p2.Z - origin.Z) * nz;

            var on0 = Math.Abs(d0) <= epsilon;
            var on1 = Math.Abs(d1) <= epsilon;
            var on2 = Math.Abs(d2) <= epsilon;
            if (on0 && on1 && on2) continue; // coplanar: no unique curve

            var points = new List<MeshPoint>(3);
            AddEdgePoint(p0, p1, d0, d1, epsilon, points);
            AddEdgePoint(p1, p2, d1, d2, epsilon, points);
            AddEdgePoint(p2, p0, d2, d0, epsilon, points);
            if (points.Count < 2) continue;

            var a = points[0];
            var b = points[1];
            if (SamePoint(a, b, epsilon)) continue;
            var key = SegmentKey(a, b, epsilon);
            if (!seen.Add(key)) continue;
            segments.Add(new MeasurementSectionSegment(a.X, a.Y, a.Z, b.X, b.Y, b.Z));
            if (segments.Count >= maxSegments) { truncated = true; break; }
        }

        var total = 0d;
        MeasurementAabb? sectionBounds = null;
        if (segments.Count > 0)
        {
            var pts = new List<MeshPoint>(segments.Count * 2);
            foreach (var s in segments)
            {
                total += Math.Sqrt(
                    (s.Bx - s.Ax) * (s.Bx - s.Ax) +
                    (s.By - s.Ay) * (s.By - s.Ay) +
                    (s.Bz - s.Az) * (s.Bz - s.Az));
                pts.Add(new MeshPoint(s.Ax, s.Ay, s.Az));
                pts.Add(new MeshPoint(s.Bx, s.By, s.Bz));
            }
            sectionBounds = Aabb(pts);
        }
        return new MeasurementSectionResult(segments, total, sectionBounds, truncated);
    }

    /// <summary>Shortest path constrained to the mesh vertex graph. Anchors are projected
    /// to the nearest welded vertex; path length is the sum of real graph edge lengths.
    /// This is not a continuous geodesic and is mesh-resolution dependent; it is never
    /// presented as Euclidean distance or as the original physical surface.</summary>
    public static SurfacePathResult? SurfaceShortestPath(
        MeshData mesh, MeshPoint start, MeshPoint end, int maxPoints = 2000)
    {
        if (mesh.Vertices.Count == 0) return null;
        var bounds = Aabb(mesh.Vertices);
        var extent = Math.Max(1d, Math.Max(bounds.SizeX, Math.Max(bounds.SizeY, bounds.SizeZ)));
        var epsilon = extent * 1e-9;
        long Q(double value) => (long)Math.Round(value / epsilon, MidpointRounding.AwayFromZero);

        var weld = new Dictionary<(long, long, long), int>();
        var vertices = new List<SurfacePathPoint>();
        var meshToWeld = new int[mesh.Vertices.Count];
        for (var i = 0; i < mesh.Vertices.Count; i++)
        {
            var p = mesh.Vertices[i];
            var key = (Q(p.X), Q(p.Y), Q(p.Z));
            if (!weld.TryGetValue(key, out var id))
            {
                id = vertices.Count;
                weld[key] = id;
                vertices.Add(new SurfacePathPoint(p.X, p.Y, p.Z));
            }
            meshToWeld[i] = id;
        }

        var edges = new Dictionary<(int A, int B), double>();
        void AddEdge(int a, int b)
        {
            if (a == b) return;
            var pa = vertices[a];
            var pb = vertices[b];
            var weight = Math.Sqrt(
                (pa.X - pb.X) * (pa.X - pb.X) +
                (pa.Y - pb.Y) * (pa.Y - pb.Y) +
                (pa.Z - pb.Z) * (pa.Z - pb.Z));
            var key = a < b ? (a, b) : (b, a);
            if (!edges.TryGetValue(key, out var existing) || weight < existing) edges[key] = weight;
        }
        foreach (var triangle in mesh.Triangles)
        {
            if (triangle.Length != 3) continue;
            var a = meshToWeld[triangle[0]];
            var b = meshToWeld[triangle[1]];
            var c = meshToWeld[triangle[2]];
            AddEdge(a, b); AddEdge(b, c); AddEdge(c, a);
        }

        var adjacency = new List<(int To, double Weight)>[vertices.Count];
        for (var i = 0; i < adjacency.Length; i++) adjacency[i] = [];
        foreach (var ((a, b), weight) in edges)
        {
            adjacency[a].Add((b, weight));
            adjacency[b].Add((a, weight));
        }

        var startId = NearestVertex(vertices, start, epsilon);
        var endId = NearestVertex(vertices, end, epsilon);
        var startPoint = vertices[startId];
        var endPoint = vertices[endId];

        var distance = new double[vertices.Count];
        var previous = new int[vertices.Count];
        var visited = new bool[vertices.Count];
        Array.Fill(distance, double.PositiveInfinity);
        Array.Fill(previous, -1);
        distance[startId] = 0;
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(startId, 0);
        while (queue.TryDequeue(out var node, out var priority))
        {
            if (visited[node]) continue;
            if (priority > distance[node] + 1e-12) continue;
            visited[node] = true;
            if (node == endId) break;
            foreach (var (to, weight) in adjacency[node])
            {
                var candidate = distance[node] + weight;
                if (candidate + 1e-12 >= distance[to]) continue;
                distance[to] = candidate;
                previous[to] = node;
                queue.Enqueue(to, candidate);
            }
        }
        if (!visited[endId] || !double.IsFinite(distance[endId])) return null;

        var fullPath = new List<int>();
        for (var node = endId; node >= 0; node = previous[node])
        {
            fullPath.Add(node);
            if (node == startId) break;
        }
        fullPath.Reverse();
        if (fullPath.Count == 0 || fullPath[0] != startId) return null;

        var stride = Math.Max(1, (int)Math.Ceiling(fullPath.Count / (double)Math.Max(2, maxPoints)));
        var points = new List<SurfacePathPoint>(Math.Min(fullPath.Count, maxPoints));
        for (var i = 0; i < fullPath.Count; i += stride)
            points.Add(vertices[fullPath[i]]);
        var last = vertices[fullPath[^1]];
        if (points.Count == 0 || !points[^1].Equals(last)) points.Add(last);

        return new SurfacePathResult(
            distance[endId], points, startPoint, endPoint,
            pathProjectionDistance(startPoint, start) > epsilon,
            pathProjectionDistance(endPoint, end) > epsilon,
            fullPath.Count > points.Count,
            vertices.Count, edges.Count);
    }

    private static int NearestVertex(IReadOnlyList<SurfacePathPoint> vertices, MeshPoint point, double epsilon)
    {
        var best = 0;
        var bestDistance = double.PositiveInfinity;
        for (var i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            var dx = v.X - point.X;
            var dy = v.Y - point.Y;
            var dz = v.Z - point.Z;
            var d = dx * dx + dy * dy + dz * dz;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        _ = epsilon;
        return best;
    }

    private static double pathProjectionDistance(SurfacePathPoint a, MeshPoint b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    private static void AddEdgePoint(
        MeshPoint a, MeshPoint b, double da, double db, double epsilon, List<MeshPoint> points)
    {
        var aOn = Math.Abs(da) <= epsilon;
        var bOn = Math.Abs(db) <= epsilon;
        if (aOn) { AddUnique(points, a, epsilon); return; }
        if (bOn) { AddUnique(points, b, epsilon); return; }
        if ((da < 0 && db > 0) || (da > 0 && db < 0))
        {
            var t = da / (da - db);
            AddUnique(points, new MeshPoint(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t), epsilon);
        }
    }

    private static void AddUnique(List<MeshPoint> points, MeshPoint point, double epsilon)
    {
        foreach (var existing in points)
            if (SamePoint(existing, point, epsilon)) return;
        points.Add(point);
    }

    private static bool SamePoint(MeshPoint a, MeshPoint b, double epsilon) =>
        Math.Abs(a.X - b.X) <= epsilon &&
        Math.Abs(a.Y - b.Y) <= epsilon &&
        Math.Abs(a.Z - b.Z) <= epsilon;

    private static string SegmentKey(MeshPoint a, MeshPoint b, double epsilon)
    {
        var q = new Func<double, long>(v => (long)Math.Round(v / epsilon, MidpointRounding.AwayFromZero));
        var aKey = $"{q(a.X)},{q(a.Y)},{q(a.Z)}";
        var bKey = $"{q(b.X)},{q(b.Y)},{q(b.Z)}";
        return string.CompareOrdinal(aKey, bKey) <= 0 ? $"{aKey}|{bKey}" : $"{bKey}|{aKey}";
    }
}
