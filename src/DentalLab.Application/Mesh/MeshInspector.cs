// MP14: deterministic geometry inspection over a parsed triangle mesh.
// Every metric names its algorithm limits. Units are never invented: STL/OBJ/PLY
// do not carry trustworthy units, so extents are "coordinate units". Volume and
// self-intersection are reported as unsupported rather than guessed.

using System.Globalization;

namespace DentalLab.Application.Mesh;

public static class MeshCheckStatus
{
    public const string Passed = "passed";
    public const string Finding = "finding";
    public const string Unsupported = "unsupported";
    public const string Skipped = "skipped";
    public const string Failed = "failed";
}

public sealed record MeshCheck(string Code, string Status, string Detail);

public sealed record MeshFinding(
    string Code, string Category, string Severity, string Title, string Detail,
    string? Evidence = null);

public sealed record MeshMetrics(
    int VertexCount, int TriangleCount, int EdgeCount,
    int DuplicateVertexCount, int DuplicateFaceCount, int DegenerateTriangleCount,
    int BoundaryEdgeCount, int NonManifoldEdgeCount, int WindingInconsistentEdgeCount,
    int ComponentCount, int LargestComponentTriangles, int SmallestComponentTriangles,
    int ObjectCount, double SurfaceAreaRaw,
    MeshBounds? Bounds,
    double SizeX, double SizeY, double SizeZ,
    bool UnitsKnown, string UnitLabel, string UnitSource,
    bool VolumeAvailable, double? VolumeRaw, string VolumeNote);

public sealed record MeshAnalysisOutcome(
    string Format, MeshMetrics Metrics, IReadOnlyList<MeshCheck> Checks,
    IReadOnlyList<MeshFinding> Findings, IReadOnlyDictionary<string, string> Metadata);

public static class MeshInspector
{
    public static MeshAnalysisOutcome Inspect(MeshData mesh, string? fileName, string? contentType)
    {
        var checks = new List<MeshCheck>();
        var findings = new List<MeshFinding>();
        var extentMax = 1d;
        MeshBounds? bounds = null;
        if (mesh.Vertices.Count > 0)
        {
            var minX = double.PositiveInfinity;
            var minY = double.PositiveInfinity;
            var minZ = double.PositiveInfinity;
            var maxX = double.NegativeInfinity;
            var maxY = double.NegativeInfinity;
            var maxZ = double.NegativeInfinity;
            foreach (var v in mesh.Vertices)
            {
                minX = Math.Min(minX, v.X); minY = Math.Min(minY, v.Y); minZ = Math.Min(minZ, v.Z);
                maxX = Math.Max(maxX, v.X); maxY = Math.Max(maxY, v.Y); maxZ = Math.Max(maxZ, v.Z);
            }
            bounds = new MeshBounds(minX, minY, minZ, maxX, maxY, maxZ);
            extentMax = Math.Max(1d, Math.Max(bounds.SizeX, Math.Max(bounds.SizeY, bounds.SizeZ)));
        }

        // Exact coordinate welding for topology. This is an algorithmic decision:
        // STL has no shared indices, so equal float triples are treated as one
        // topological vertex. No geometry is modified.
        var weld = new Dictionary<(long, long, long), int>(mesh.Vertices.Count);
        var welded = new int[mesh.Vertices.Count];
        for (var i = 0; i < mesh.Vertices.Count; i++)
        {
            var v = mesh.Vertices[i];
            var key = (BitConverter.DoubleToInt64Bits(v.X + 0d),
                BitConverter.DoubleToInt64Bits(v.Y + 0d),
                BitConverter.DoubleToInt64Bits(v.Z + 0d));
            if (!weld.TryGetValue(key, out var root))
            {
                root = i;
                weld[key] = root;
            }
            welded[i] = root;
        }
        var duplicateVertices = mesh.Vertices.Count - weld.Count;

        var edgeIncidence = new Dictionary<(int, int), List<(int A, int B)>>();
        var faceKeys = new HashSet<(int, int, int)>();
        var duplicateFaces = 0;
        var degenerate = 0;
        var area = 0d;
        var dsu = new Dsu(welded.Length);
        var triangleRepresentatives = new List<int>();
        var epsArea = Math.Max(1e-12, extentMax * extentMax * 1e-10);

        foreach (var triangle in mesh.Triangles)
        {
            if (triangle.Length != 3) continue;
            var a = welded[triangle[0]];
            var b = welded[triangle[1]];
            var c = welded[triangle[2]];
            var va = mesh.Vertices[triangle[0]];
            var vb = mesh.Vertices[triangle[1]];
            var vc = mesh.Vertices[triangle[2]];
            var triArea = Area(va, vb, vc);
            area += triArea;

            var faceKey = Sorted(a, b, c);
            if (!faceKeys.Add(faceKey)) duplicateFaces++;
            if (a == b || b == c || a == c || triArea <= epsArea)
            {
                degenerate++;
                continue;
            }

            dsu.Union(a, b); dsu.Union(b, c); dsu.Union(c, a);
            triangleRepresentatives.Add(a);

            AddEdge(edgeIncidence, a, b);
            AddEdge(edgeIncidence, b, c);
            AddEdge(edgeIncidence, c, a);
        }

        var boundary = 0;
        var nonManifold = 0;
        var winding = 0;
        foreach (var edges in edgeIncidence.Values)
        {
            if (edges.Count == 1) { boundary++; continue; }
            if (edges.Count > 2)
            {
                nonManifold++;
                continue;
            }
            if (edges[0].A == edges[1].A && edges[0].B == edges[1].B) winding++;
        }

        // Component sizes are exact triangle counts per final DSU root.
        var componentTriangles = new Dictionary<int, int>();
        foreach (var representative in triangleRepresentatives)
        {
            var root = dsu.Find(representative);
            componentTriangles[root] = componentTriangles.GetValueOrDefault(root) + 1;
        }
        var componentCount = componentTriangles.Count;
        var largest = componentTriangles.Count == 0 ? 0 : componentTriangles.Values.Max();
        var smallest = componentTriangles.Count == 0 ? 0 : componentTriangles.Values.Min();

        var unitsKnown = mesh.DeclaredUnits is not null;
        var unitLabel = unitsKnown ? mesh.DeclaredUnits! : "coordinate units";
        var unitSource = unitsKnown
            ? "declared by the source format"
            : "the source format does not declare trustworthy units";

        checks.Add(new MeshCheck("file.parse", MeshCheckStatus.Passed,
            $"Parsed as {mesh.Format}."));
        checks.Add(new MeshCheck("format.extension", ExtensionCheck(fileName, mesh.Format),
            $"Detected {mesh.Format} for '{fileName ?? "(unnamed)"}'."));
        checks.Add(new MeshCheck("geometry.metrics", MeshCheckStatus.Passed,
            $"{mesh.Vertices.Count} vertices, {mesh.Triangles.Count} triangles."));

        AddFindingCheck("geometry.duplicate-vertices", duplicateVertices,
            "Duplicate vertices", "geometry",
            "Exact duplicate coordinate triples were found. STL stores per-facet corners, so this count is expected to be non-zero.",
            $"{duplicateVertices} duplicate coordinate triples.", checks, findings);
        AddFindingCheck("geometry.duplicate-faces", duplicateFaces,
            "Duplicate faces", "geometry",
            "Two or more triangles use the same welded vertex set.",
            $"{duplicateFaces} additional identical faces.", checks, findings);
        AddFindingCheck("geometry.degenerate-faces", degenerate,
            "Degenerate triangles", "geometry",
            "Zero-area triangles or triangles with repeated welded vertices. Area tolerance is relative to the model extent.",
            $"{degenerate} degenerate triangles.", checks, findings);

        if (componentCount > 1)
        {
            checks.Add(new MeshCheck("topology.components", MeshCheckStatus.Finding,
                $"{componentCount} disconnected components."));
            findings.Add(new MeshFinding("topology.components", "topology", "info",
                "Multiple components detected",
                "The mesh contains disconnected components. This may be intentional; it is not automatically a defect.",
                $"{componentCount} components; largest {largest} triangles, smallest {smallest}."));
        }
        else
        {
            checks.Add(new MeshCheck("topology.components", MeshCheckStatus.Passed, "One component."));
        }

        AddTopologyCheck("topology.boundary-edges", boundary,
            "Open boundary edges", "topology",
            "Edges incident to exactly one triangle. Open surfaces are common and are not automatically invalid.",
            "boundary edges", checks, findings, "info");
        AddTopologyCheck("topology.non-manifold-edges", nonManifold,
            "Non-manifold edges", "topology",
            "Edges incident to more than two triangles (documented rule).",
            "non-manifold edges", checks, findings, "warning");
        AddTopologyCheck("topology.winding", winding,
            "Inconsistent face winding", "topology",
            "Two incident manifold triangles traverse their shared edge in the same direction.",
            "winding-inconsistent edges", checks, findings, "warning");

        checks.Add(new MeshCheck("units.known", unitsKnown ? MeshCheckStatus.Passed : MeshCheckStatus.Unsupported,
            unitsKnown ? $"Units: {unitLabel}." : "No trustworthy unit declaration in this format; dimensions are raw coordinate units."));
        checks.Add(new MeshCheck("geometry.volume", MeshCheckStatus.Unsupported,
            "Volume is not reported: trustworthy units and a closed, consistently wound mesh are required."));
        checks.Add(new MeshCheck("geometry.self-intersection", MeshCheckStatus.Unsupported,
            "Self-intersection is not implemented; no triangle-triangle intersection engine is present."));
        checks.Add(new MeshCheck("metadata.extraction", MeshCheckStatus.Passed,
            $"{mesh.Metadata.Count} metadata fields extracted; no external resources fetched."));

        var metadata = new Dictionary<string, string>(mesh.Metadata)
        {
            ["detectedFormat"] = mesh.Format,
            ["declaredContentType"] = contentType ?? "(none)",
            ["sourceFileName"] = fileName ?? "(none)",
            ["warnings"] = mesh.Warnings.Count == 0 ? "none" : string.Join(" | ", mesh.Warnings),
        };

        var metrics = new MeshMetrics(
            mesh.Vertices.Count, mesh.Triangles.Count, edgeIncidence.Count,
            duplicateVertices, duplicateFaces, degenerate,
            boundary, nonManifold, winding,
            componentCount, largest, smallest,
            mesh.ObjectNames.Count,
            area, bounds,
            bounds?.SizeX ?? 0, bounds?.SizeY ?? 0, bounds?.SizeZ ?? 0,
            unitsKnown, unitLabel, unitSource,
            false, null, "Volume requires verified units and a closed, consistently wound mesh.");

        return new MeshAnalysisOutcome(mesh.Format, metrics, checks, findings, metadata);
    }

    private static void AddFindingCheck(
        string code, int count, string title, string category, string detail, string evidence,
        List<MeshCheck> checks, List<MeshFinding> findings)
    {
        if (count == 0)
        {
            checks.Add(new MeshCheck(code, MeshCheckStatus.Passed, $"{title}: none detected."));
            return;
        }
        checks.Add(new MeshCheck(code, MeshCheckStatus.Finding, $"{title}: {count}."));
        findings.Add(new MeshFinding(code, category, "warning", title, detail, evidence));
    }

    private static void AddTopologyCheck(
        string code, int count, string title, string category, string detail, string unit,
        List<MeshCheck> checks, List<MeshFinding> findings, string severity)
    {
        if (count == 0)
        {
            checks.Add(new MeshCheck(code, MeshCheckStatus.Passed, $"{title}: none detected."));
            return;
        }
        checks.Add(new MeshCheck(code, MeshCheckStatus.Finding, $"{title}: {count}."));
        findings.Add(new MeshFinding(code, category, severity, title, detail, $"{count} {unit}."));
    }

    private static string ExtensionCheck(string? fileName, string detectedFormat)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();
        var expected = detectedFormat switch
        {
            "STL (binary)" or "STL (ASCII)" => "stl",
            "OBJ" => "obj",
            "PLY (ASCII)" => "ply",
            _ => null,
        };
        if (expected is null || ext == expected) return MeshCheckStatus.Passed;
        return MeshCheckStatus.Finding;
    }

    private static void AddEdge(Dictionary<(int, int), List<(int A, int B)>> map, int a, int b)
    {
        var key = a < b ? (a, b) : (b, a);
        if (!map.TryGetValue(key, out var list)) map[key] = list = [];
        list.Add((a, b));
    }

    private static (int, int, int) Sorted(int a, int b, int c)
    {
        var values = new[] { a, b, c };
        Array.Sort(values);
        return (values[0], values[1], values[2]);
    }

    private static double Area(MeshPoint a, MeshPoint b, MeshPoint c)
    {
        // Cross product in double precision: coordinates may be large (dental
        // scanners often use micron-scale offsets), and casting differences to
        // float before the cross product loses meaningful area precision.
        var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
        var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;
        var cx = aby * acz - abz * acy;
        var cy = abz * acx - abx * acz;
        var cz = abx * acy - aby * acx;
        return 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz);
    }

    private sealed class Dsu(int size)
    {
        private readonly int[] parent = Enumerable.Range(0, size).ToArray();
        public int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }
        public void Union(int a, int b)
        {
            var ra = Find(a); var rb = Find(b);
            if (ra != rb) parent[rb] = ra;
        }
    }
}
