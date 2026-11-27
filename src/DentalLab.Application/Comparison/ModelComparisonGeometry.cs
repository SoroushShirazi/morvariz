// MP16: deterministic sampled nearest-surface geometric comparison.
// This is NOT exact Hausdorff distance. Samples are real mesh vertices selected
// by a deterministic stride; distances are unsigned nearest-point-to-triangle
// distances against a real BVH of the other mesh. No registration, scaling or
// source mutation is performed. Units are whatever the caller declares.

using DentalLab.Application.Mesh;

namespace DentalLab.Application.Comparison;

public sealed record ComparisonPoint(double X, double Y, double Z, double Distance);

public sealed record ComparisonMetric(
    double Mean, double Rms, double Max, int SampleCount, string Definition);

public sealed record GeometryDifferenceResult(
    bool Available,
    string Method,
    bool ExactBinary,
    string UnitLabel,
    string CoordinateSpace,
    string Alignment,
    ComparisonMetric? SourceToTarget,
    ComparisonMetric? TargetToSource,
    double? SymmetricMean,
    double? SymmetricRms,
    double? SymmetricMax,
    double? HeatmapMax,
    int HeatmapSampleCount,
    int HeatmapTotalVertices,
    IReadOnlyList<ComparisonPoint> Heatmap,
    string? UnavailableReason,
    IReadOnlyList<string> Notes);

public static class ModelComparisonGeometry
{
    public const int MaxSamplesPerDirection = 1200;
    public const int MaxHeatmapSamples = 4000;

    public static GeometryDifferenceResult Compare(
        MeshData reference,
        MeshData target,
        bool exactBinary,
        string unitLabel,
        bool geometryAllowed,
        string? unavailableReason)
    {
        const string method = "sampled-nearest-surface-unsigned";
        var notes = new List<string>
        {
            "Distances are unsigned nearest point-to-surface distances at deterministic mesh-vertex samples.",
            "This is a sampled approximation, not exact Hausdorff distance.",
            "No registration or scale normalization was applied; source coordinates are compared directly."
        };
        if (exactBinary)
        {
            var zero = new ComparisonMetric(0, 0, 0, 0, "Exact binary identity; no geometric difference.");
            return new GeometryDifferenceResult(
                true, method, true, unitLabel, "mesh-local", "none",
                zero, zero, 0, 0, 0, 0, 0, target.Vertices.Count, [], null, notes);
        }
        if (!geometryAllowed)
        {
            return new GeometryDifferenceResult(
                false, method, false, unitLabel, "mesh-local", "none",
                null, null, null, null, null, null, 0, target.Vertices.Count, [],
                unavailableReason ?? "Geometric comparison is unavailable for this pair.", notes);
        }
        if (reference.Vertices.Count == 0 || target.Vertices.Count == 0 ||
            reference.Triangles.Count == 0 || target.Triangles.Count == 0)
        {
            return new GeometryDifferenceResult(
                false, method, false, unitLabel, "mesh-local", "none",
                null, null, null, null, null, null, 0, target.Vertices.Count, [],
                "One or both meshes have no triangles to compare.", notes);
        }

        var targetBvh = new TriangleBvh(target);
        var referenceBvh = new TriangleBvh(reference);
        var referenceSamples = SampleIndices(reference.Vertices.Count, MaxSamplesPerDirection);
        var targetSamples = SampleIndices(target.Vertices.Count, MaxSamplesPerDirection);

        var sourceDistances = Measure(reference.Vertices, referenceSamples, targetBvh);
        var targetDistances = Measure(target.Vertices, targetSamples, referenceBvh);
        if (sourceDistances.Any(d => !double.IsFinite(d)) ||
            targetDistances.Any(d => !double.IsFinite(d)))
        {
            notes.Add("Degenerate or numerically invalid geometry prevented a finite distance result.");
            return new GeometryDifferenceResult(
                false, method, false, unitLabel, "mesh-local", "none",
                null, null, null, null, null, null, 0, target.Vertices.Count, [],
                "Degenerate or numerically invalid geometry prevented a finite distance result.", notes);
        }
        var sourceToTarget = Metric(sourceDistances,
            "Reference vertex to nearest target surface, unsigned sampled nearest-surface distance.");
        var targetToSource = Metric(targetDistances,
            "Target vertex to nearest reference surface, unsigned sampled nearest-surface distance.");

        var all = sourceDistances.Concat(targetDistances).ToList();
        var symmetricMean = all.Average(d => d);
        var symmetricRms = Math.Sqrt(all.Average(d => d * d));
        var symmetricMax = all.Max();

        var heatmapIndices = SampleIndices(target.Vertices.Count, MaxHeatmapSamples);
        var heatmap = new List<ComparisonPoint>(heatmapIndices.Count);
        foreach (var index in heatmapIndices)
        {
            var p = target.Vertices[index];
            heatmap.Add(new ComparisonPoint(p.X, p.Y, p.Z, referenceBvh.NearestDistance(p)));
        }
        if (heatmap.Any(p => !double.IsFinite(p.Distance)))
        {
            notes.Add("Degenerate or numerically invalid geometry prevented a finite heatmap result.");
            return new GeometryDifferenceResult(
                false, method, false, unitLabel, "mesh-local", "none",
                null, null, null, null, null, null, 0, target.Vertices.Count, [],
                "Degenerate or numerically invalid geometry prevented a finite heatmap result.", notes);
        }
        var heatmapMax = heatmap.Count == 0 ? 0 : heatmap.Max(p => p.Distance);
        notes.Add("Heatmap colors sampled target vertices only; uncolored areas were not sampled.");

        return new GeometryDifferenceResult(
            true, method, false, unitLabel, "mesh-local", "none",
            sourceToTarget, targetToSource, symmetricMean, symmetricRms, symmetricMax,
            heatmapMax, heatmap.Count, target.Vertices.Count, heatmap, null, notes);
    }

    private static List<double> Measure(
        IReadOnlyList<MeshPoint> vertices, IReadOnlyList<int> indices,
        TriangleBvh bvh)
    {
        var distances = new List<double>(indices.Count);
        foreach (var index in indices) distances.Add(bvh.NearestDistance(vertices[index]));
        return distances;
    }

    private static ComparisonMetric Metric(List<double> distances, string definition) => new(
        distances.Count == 0 ? 0 : distances.Average(),
        distances.Count == 0 ? 0 : Math.Sqrt(distances.Average(d => d * d)),
        distances.Count == 0 ? 0 : distances.Max(),
        distances.Count, definition);

    private static List<int> SampleIndices(int count, int max)
    {
        if (count <= 0) return [];
        if (count <= max) return Enumerable.Range(0, count).ToList();
        var stride = Math.Max(1, (int)Math.Ceiling(count / (double)max));
        var result = new List<int>(max);
        for (var i = 0; i < count; i += stride) result.Add(i);
        if (result[^1] != count - 1)
        {
            if (result.Count < max) result.Add(count - 1);
            else result[^1] = count - 1;
        }
        return result;
    }

    private sealed class TriangleBvh
    {
        private readonly MeshData mesh;
        private readonly List<int> order;
        private readonly List<Node> nodes = [];
        private readonly record struct Node(
            double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ,
            int Start, int Count, int Left, int Right, bool Leaf);

        public TriangleBvh(MeshData mesh)
        {
            this.mesh = mesh;
            order = Enumerable.Range(0, mesh.Triangles.Count).ToList();
            if (order.Count > 0) Build(0, order.Count);
        }

        public double NearestDistance(MeshPoint point)
        {
            if (nodes.Count == 0) return double.PositiveInfinity;
            var best = double.PositiveInfinity;
            Search(0, point, ref best);
            return double.IsFinite(best) ? Math.Sqrt(best) : double.PositiveInfinity;
        }

        private int Build(int start, int count)
        {
            var nodeIndex = nodes.Count;
            nodes.Add(default);
            var bounds = Bounds(start, count);
            if (count <= 8)
            {
                nodes[nodeIndex] = new Node(bounds.MinX, bounds.MinY, bounds.MinZ,
                    bounds.MaxX, bounds.MaxY, bounds.MaxZ, start, count, -1, -1, true);
                return nodeIndex;
            }
            var ex = bounds.MaxX - bounds.MinX;
            var ey = bounds.MaxY - bounds.MinY;
            var ez = bounds.MaxZ - bounds.MinZ;
            var axis = ex >= ey && ex >= ez ? 0 : ey >= ez ? 1 : 2;
            var slice = order.GetRange(start, count);
            slice.Sort((a, b) => Centroid(axis, a).CompareTo(Centroid(axis, b)));
            order.RemoveRange(start, count);
            order.InsertRange(start, slice);
            var mid = start + count / 2;
            var left = Build(start, mid - start);
            var right = Build(mid, start + count - mid);
            nodes[nodeIndex] = new Node(bounds.MinX, bounds.MinY, bounds.MinZ,
                bounds.MaxX, bounds.MaxY, bounds.MaxZ, start, count, left, right, false);
            return nodeIndex;
        }

        private double Centroid(int axis, int triangleIndex)
        {
            var t = mesh.Triangles[triangleIndex];
            var a = mesh.Vertices[t[0]];
            var b = mesh.Vertices[t[1]];
            var c = mesh.Vertices[t[2]];
            return axis switch
            {
                0 => (a.X + b.X + c.X) / 3,
                1 => (a.Y + b.Y + c.Y) / 3,
                _ => (a.Z + b.Z + c.Z) / 3
            };
        }

        private (double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ) Bounds(
            int start, int count)
        {
            var minX = double.PositiveInfinity; var minY = double.PositiveInfinity; var minZ = double.PositiveInfinity;
            var maxX = double.NegativeInfinity; var maxY = double.NegativeInfinity; var maxZ = double.NegativeInfinity;
            for (var i = start; i < start + count; i++)
            {
                var t = mesh.Triangles[order[i]];
                foreach (var vi in t)
                {
                    var p = mesh.Vertices[vi];
                    minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                    minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                    minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
                }
            }
            return (minX, minY, minZ, maxX, maxY, maxZ);
        }

        private void Search(int nodeIndex, MeshPoint point, ref double best)
        {
            var node = nodes[nodeIndex];
            if (BoxDistanceSquared(node, point) >= best) return;
            if (node.Leaf)
            {
                for (var i = node.Start; i < node.Start + node.Count; i++)
                {
                    var t = mesh.Triangles[order[i]];
                    var d = PointTriangleDistanceSquared(point,
                        mesh.Vertices[t[0]], mesh.Vertices[t[1]], mesh.Vertices[t[2]]);
                    if (d < best) best = d;
                }
                return;
            }
            var left = node.Left;
            var right = node.Right;
            var dl = BoxDistanceSquared(nodes[left], point);
            var dr = BoxDistanceSquared(nodes[right], point);
            if (dl <= dr)
            {
                Search(left, point, ref best);
                if (dr < best) Search(right, point, ref best);
            }
            else
            {
                Search(right, point, ref best);
                if (dl < best) Search(left, point, ref best);
            }
        }

        private static double BoxDistanceSquared(Node node, MeshPoint p)
        {
            var dx = p.X < node.MinX ? node.MinX - p.X : p.X > node.MaxX ? p.X - node.MaxX : 0;
            var dy = p.Y < node.MinY ? node.MinY - p.Y : p.Y > node.MaxY ? p.Y - node.MaxY : 0;
            var dz = p.Z < node.MinZ ? node.MinZ - p.Z : p.Z > node.MaxZ ? p.Z - node.MaxZ : 0;
            return dx * dx + dy * dy + dz * dz;
        }
    }

    private static double PointTriangleDistanceSquared(
        MeshPoint p, MeshPoint a, MeshPoint b, MeshPoint c)
    {
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;
        var apx = p.X - a.X; var apy = p.Y - a.Y; var apz = p.Z - a.Z;
        var d1 = abx * apx + aby * apy + abz * apz;
        var d2 = acx * apx + acy * apy + acz * apz;
        if (d1 <= 0 && d2 <= 0) return Sq(apx, apy, apz);
        var bpx = p.X - b.X; var bpy = p.Y - b.Y; var bpz = p.Z - b.Z;
        var d3 = abx * bpx + aby * bpy + abz * bpz;
        var d4 = acx * bpx + acy * bpy + acz * bpz;
        if (d3 >= 0 && d4 <= d3) return Sq(bpx, bpy, bpz);
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            var v = d1 / (d1 - d3);
            return Sq(p.X - (a.X + abx * v), p.Y - (a.Y + aby * v), p.Z - (a.Z + abz * v));
        }
        var cpx = p.X - c.X; var cpy = p.Y - c.Y; var cpz = p.Z - c.Z;
        var d5 = abx * cpx + aby * cpy + abz * cpz;
        var d6 = acx * cpx + acy * cpy + acz * cpz;
        if (d6 >= 0 && d5 <= d6) return Sq(cpx, cpy, cpz);
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            var w = d2 / (d2 - d6);
            return Sq(p.X - (a.X + acx * w), p.Y - (a.Y + acy * w), p.Z - (a.Z + acz * w));
        }
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
        {
            var w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return Sq(p.X - (b.X + (c.X - b.X) * w), p.Y - (b.Y + (c.Y - b.Y) * w), p.Z - (b.Z + (c.Z - b.Z) * w));
        }
        var sum = va + vb + vc;
        if (Math.Abs(sum) <= 1e-300)
        {
            // Degenerate (collinear or collapsed) triangle: the closest point is
            // on one of its edges. This avoids a 0/0 division and non-finite values.
            return Math.Min(
                PointSegmentDistanceSquared(p, a, b),
                Math.Min(PointSegmentDistanceSquared(p, b, c), PointSegmentDistanceSquared(p, c, a)));
        }
        var denom = 1d / sum;
        var vv = vb * denom;
        var ww = vc * denom;
        return Sq(
            p.X - (a.X + abx * vv + acx * ww),
            p.Y - (a.Y + aby * vv + acy * ww),
            p.Z - (a.Z + abz * vv + acz * ww));
    }

    private static double PointSegmentDistanceSquared(MeshPoint p, MeshPoint a, MeshPoint b)
    {
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var apx = p.X - a.X; var apy = p.Y - a.Y; var apz = p.Z - a.Z;
        var denom = abx * abx + aby * aby + abz * abz;
        var t = denom <= 0 ? 0 : Math.Clamp((apx * abx + apy * aby + apz * abz) / denom, 0, 1);
        return Sq(p.X - (a.X + abx * t), p.Y - (a.Y + aby * t), p.Z - (a.Z + abz * t));
    }

    private static double Sq(double x, double y, double z) => x * x + y * y + z * z;
}
