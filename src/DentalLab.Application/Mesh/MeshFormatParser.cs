// MP14: content-first format detection and safe parsers.
// Supported for server analysis: binary/ASCII STL, OBJ (vertices/faces), ASCII PLY.
// GLB/glTF/3MF are detected but explicitly unsupported by this analyzer (the
// existing frontend viewer may still open them). No external resources are fetched.

using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DentalLab.Application.Mesh;

public sealed record MeshDetection(string Format, bool Supported, string? Reason = null);

public static class MeshFormatParser
{
    private static readonly Regex AsciiVertex = new(
        @"^\s*vertex\s+(\S+)\s+(\S+)\s+(\S+)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    public static MeshDetection Detect(ReadOnlySpan<byte> bytes, string fileName)
    {
        if (bytes.Length == 0) return new("empty", false, "The file is empty.");
        if (bytes.Length >= 4 && bytes[0] == (byte)'g' && bytes[1] == (byte)'l' &&
            bytes[2] == (byte)'T' && bytes[3] == (byte)'F')
            return new("glb", false, "GLB/glTF analysis is not implemented; the viewer supports it, the analyzer does not.");
        if (bytes.Length >= 4 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K')
            return new("zip", false, "3MF/ZIP analysis is not implemented.");
        if (bytes.Length >= 3 && bytes[0] == (byte)'p' && bytes[1] == (byte)'l' && bytes[2] == (byte)'y')
            return new("ply", true);

        if (bytes.Length >= 84)
        {
            var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(80, 4));
            if (count > 0 && 84L + 50L * count == bytes.Length)
                return new("stl-binary", true);
        }

        var head = Encoding.ASCII.GetString(bytes[..Math.Min(bytes.Length, 4096)]);
        if (head.TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase) &&
            head.Contains("facet", StringComparison.OrdinalIgnoreCase))
            return new("stl-ascii", true);

        if (Regex.IsMatch(head, @"(?m)^\s*v\s+[-+0-9.eE]+\s+[-+0-9.eE]+\s+[-+0-9.eE]+") &&
            Regex.IsMatch(head, @"(?m)^\s*f\s+"))
            return new("obj", true);

        var ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        return new(string.IsNullOrEmpty(ext) ? "unknown" : ext, false,
            "The file content does not match a supported analysis format (STL, OBJ, ASCII PLY).");
    }

    public static MeshData Parse(ReadOnlySpan<byte> bytes, string detected, string fileName)
    {
        return detected switch
        {
            "stl-binary" => ParseBinaryStl(bytes),
            "stl-ascii" => ParseAsciiStl(bytes),
            "obj" => ParseObj(bytes),
            "ply" => ParseAsciiPly(bytes),
            _ => throw new MeshParseException("unsupported-format",
                $"Server analysis does not support '{detected}'."),
        };
    }

    private static MeshData ParseBinaryStl(ReadOnlySpan<byte> bytes)
    {
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(80, 4));
        if (count == 0) throw new MeshParseException("empty-geometry", "The STL contains no triangles.");
        if (count > MeshLimits.MaxTriangles)
            throw new MeshParseException("resource-limit",
                $"The STL declares {count} triangles; the analysis limit is {MeshLimits.MaxTriangles}.");
        var triangleCount = checked((int)count);
        if (84L + 50L * triangleCount > bytes.Length)
            throw new MeshParseException("truncated-file", "The binary STL is truncated.");

        var vertices = new List<MeshPoint>(triangleCount * 3);
        var triangles = new List<int[]>(triangleCount);
        var offset = 84;
        for (var i = 0; i < triangleCount; i++)
        {
            // Skip the facet normal (12 bytes); normals are not trusted as orientation.
            offset += 12;
            var baseIndex = vertices.Count;
            for (var j = 0; j < 3; j++)
            {
                var x = ReadFloat(bytes, offset);
                var y = ReadFloat(bytes, offset + 4);
                var z = ReadFloat(bytes, offset + 8);
                if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
                    throw new MeshParseException("invalid-coordinate", "The STL contains a non-finite coordinate.");
                vertices.Add(new MeshPoint(x, y, z));
                offset += 12;
            }
            triangles.Add([baseIndex, baseIndex + 1, baseIndex + 2]);
            offset += 2; // attribute byte count
        }

        var header = Encoding.ASCII.GetString(bytes[..80])
            .TrimEnd('\0', ' ')
            .Where(ch => ch >= 32 && ch < 127)
            .Aggregate(new StringBuilder(), (sb, ch) => sb.Append(ch))
            .ToString();
        return new MeshData
        {
            Format = "STL (binary)",
            Vertices = vertices,
            Triangles = triangles,
            IndicesShared = false,
            Metadata = new Dictionary<string, string>
            {
                ["encoding"] = "binary",
                ["header"] = string.IsNullOrWhiteSpace(header) ? "(empty)" : header,
                ["declaredTriangles"] = triangleCount.ToString(CultureInfo.InvariantCulture),
            },
        };
    }

    private static MeshData ParseAsciiStl(ReadOnlySpan<byte> bytes)
    {
        var text = Encoding.ASCII.GetString(bytes);
        var vertices = new List<MeshPoint>();
        foreach (Match match in AsciiVertex.Matches(text))
        {
            if (!TryDouble(match.Groups[1].Value, out var x) ||
                !TryDouble(match.Groups[2].Value, out var y) ||
                !TryDouble(match.Groups[3].Value, out var z))
                throw new MeshParseException("invalid-coordinate", "The ASCII STL contains an invalid coordinate.");
            vertices.Add(new MeshPoint(x, y, z));
            if (vertices.Count > MeshLimits.MaxVertices)
                throw new MeshParseException("resource-limit",
                    $"The STL exceeds the {MeshLimits.MaxVertices} vertex analysis limit.");
        }
        if (vertices.Count == 0)
            throw new MeshParseException("empty-geometry", "The ASCII STL contains no vertices.");
        if (vertices.Count % 3 != 0)
            throw new MeshParseException("invalid-geometry", "The ASCII STL does not contain complete triangles.");
        var triangleCount = vertices.Count / 3;
        if (triangleCount > MeshLimits.MaxTriangles)
            throw new MeshParseException("resource-limit", "The ASCII STL exceeds the triangle analysis limit.");
        var triangles = new List<int[]>(triangleCount);
        for (var i = 0; i < triangleCount; i++)
            triangles.Add([i * 3, i * 3 + 1, i * 3 + 2]);

        var solid = Regex.Match(text, @"^\s*solid\s+([^\r\n]*)", RegexOptions.Multiline);
        return new MeshData
        {
            Format = "STL (ASCII)",
            Vertices = vertices,
            Triangles = triangles,
            IndicesShared = false,
            Metadata = new Dictionary<string, string>
            {
                ["encoding"] = "ascii",
                ["name"] = solid.Success && solid.Groups[1].Value.Trim().Length > 0
                    ? solid.Groups[1].Value.Trim() : "(unnamed)",
            },
        };
    }

    private static MeshData ParseObj(ReadOnlySpan<byte> bytes)
    {
        var text = Encoding.UTF8.GetString(bytes);
        var vertices = new List<MeshPoint>();
        var triangles = new List<int[]>();
        var objects = new List<string>();
        var materials = new List<string>();
        var warnings = new List<string>();
        var normalCount = 0;
        var texCoordCount = 0;
        var materialLibraries = new List<string>();
        string? currentObject = null;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            switch (parts[0])
            {
                case "v":
                    if (parts.Length < 4 || !TryDouble(parts[1], out var x) ||
                        !TryDouble(parts[2], out var y) || !TryDouble(parts[3], out var z))
                        throw new MeshParseException("invalid-coordinate", "The OBJ contains an invalid vertex line.");
                    vertices.Add(new MeshPoint(x, y, z));
                    if (vertices.Count > MeshLimits.MaxVertices)
                        throw new MeshParseException("resource-limit", "The OBJ exceeds the vertex analysis limit.");
                    break;
                case "vn":
                    normalCount++;
                    break;
                case "vt":
                    texCoordCount++;
                    break;
                case "o":
                case "g":
                    if (parts.Length > 1)
                    {
                        currentObject = string.Join(' ', parts.Skip(1));
                        if (!objects.Contains(currentObject)) objects.Add(currentObject);
                    }
                    break;
                case "mtllib":
                    materialLibraries.Add(string.Join(' ', parts.Skip(1)));
                    break;
                case "usemtl":
                    if (parts.Length > 1 && !materials.Contains(parts[1])) materials.Add(parts[1]);
                    break;
                case "f":
                    if (parts.Length < 4) break;
                    var face = new List<int>();
                    for (var i = 1; i < parts.Length; i++)
                    {
                        var token = parts[i];
                        var slash = token.IndexOf('/');
                        var indexText = slash >= 0 ? token[..slash] : token;
                        if (!int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
                            throw new MeshParseException("invalid-index", "The OBJ contains an invalid face index.");
                        if (index == 0) throw new MeshParseException("invalid-index", "OBJ indices are 1-based; zero is invalid.");
                        var resolved = index > 0 ? index - 1 : vertices.Count + index;
                        if (resolved < 0 || resolved >= vertices.Count)
                            throw new MeshParseException("invalid-index", "The OBJ references a vertex outside the file.");
                        face.Add(resolved);
                    }
                    // Fan triangulation; this is a documented interpretation, not a repair.
                    for (var i = 1; i + 1 < face.Count; i++)
                    {
                        triangles.Add([face[0], face[i], face[i + 1]]);
                        if (triangles.Count > MeshLimits.MaxTriangles)
                            throw new MeshParseException("resource-limit", "The OBJ exceeds the triangle analysis limit.");
                    }
                    break;
            }
        }
        if (vertices.Count == 0) throw new MeshParseException("empty-geometry", "The OBJ contains no vertices.");
        if (triangles.Count == 0) throw new MeshParseException("empty-geometry", "The OBJ contains no faces.");
        if (materialLibraries.Count > 0)
            warnings.Add("OBJ material-library references are recorded but never fetched.");
        var metadata = new Dictionary<string, string>
        {
            ["objects"] = objects.Count.ToString(CultureInfo.InvariantCulture),
            ["materials"] = materials.Count.ToString(CultureInfo.InvariantCulture),
            ["normals"] = normalCount.ToString(CultureInfo.InvariantCulture),
            ["texCoords"] = texCoordCount.ToString(CultureInfo.InvariantCulture),
            ["materialLibraries"] = materialLibraries.Count == 0 ? "none" : string.Join(", ", materialLibraries),
            ["currentObject"] = currentObject ?? "(none)",
        };
        return new MeshData
        {
            Format = "OBJ",
            Vertices = vertices,
            Triangles = triangles,
            IndicesShared = true,
            ObjectNames = objects,
            MaterialNames = materials,
            Metadata = metadata,
            Warnings = warnings,
        };
    }

    private static MeshData ParseAsciiPly(ReadOnlySpan<byte> bytes)
    {
        var text = Encoding.ASCII.GetString(bytes);
        var end = text.IndexOf("end_header", StringComparison.Ordinal);
        if (end < 0) throw new MeshParseException("invalid-header", "The PLY header has no end_header.");
        var header = text[..end].Split('\n');
        if (!header.Any(l => l.Trim().Equals("format ascii 1.0", StringComparison.OrdinalIgnoreCase)))
            throw new MeshParseException("unsupported-ply-variant",
                "Only ASCII PLY is supported by server analysis; binary PLY is not.");
        var vertexCount = 0;
        var faceCount = 0;
        var vertexProps = new List<string>();
        var faceProps = new List<string>();
        string? element = null;
        foreach (var raw in header)
        {
            var line = raw.Trim();
            if (line.StartsWith("element ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                element = parts.Length > 1 ? parts[1] : null;
                if (element == "vertex" && parts.Length > 2) vertexCount = int.Parse(parts[2], CultureInfo.InvariantCulture);
                if (element == "face" && parts.Length > 2) faceCount = int.Parse(parts[2], CultureInfo.InvariantCulture);
            }
            else if (line.StartsWith("property ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var name = parts[^1];
                if (element == "vertex") vertexProps.Add(name);
                else if (element == "face") faceProps.Add(name);
            }
        }
        if (vertexCount <= 0) throw new MeshParseException("empty-geometry", "The PLY contains no vertices.");
        if (faceCount <= 0) throw new MeshParseException("empty-geometry", "The PLY contains no faces.");
        if (vertexCount > MeshLimits.MaxVertices || faceCount > MeshLimits.MaxTriangles)
            throw new MeshParseException("resource-limit", "The PLY exceeds the analysis limits.");
        var xIndex = vertexProps.FindIndex(p => p.Equals("x", StringComparison.OrdinalIgnoreCase));
        var yIndex = vertexProps.FindIndex(p => p.Equals("y", StringComparison.OrdinalIgnoreCase));
        var zIndex = vertexProps.FindIndex(p => p.Equals("z", StringComparison.OrdinalIgnoreCase));
        if (xIndex < 0 || yIndex < 0 || zIndex < 0)
            throw new MeshParseException("invalid-geometry", "The PLY vertex element has no x/y/z properties.");

        var body = text[(end + "end_header".Length)..]
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (body.Length < vertexCount + faceCount)
            throw new MeshParseException("truncated-file", "The PLY body is shorter than its header declares.");
        var vertices = new List<MeshPoint>(vertexCount);
        for (var i = 0; i < vertexCount; i++)
        {
            var values = body[i].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length < vertexProps.Count ||
                !TryDouble(values[xIndex], out var x) ||
                !TryDouble(values[yIndex], out var y) ||
                !TryDouble(values[zIndex], out var z))
                throw new MeshParseException("invalid-coordinate", "The PLY contains an invalid vertex row.");
            vertices.Add(new MeshPoint(x, y, z));
        }
        var triangles = new List<int[]>(faceCount);
        var listIndex = faceProps.FindIndex(p => p.Equals("vertex_indices", StringComparison.OrdinalIgnoreCase) ||
                                                 p.Equals("vertex_index", StringComparison.OrdinalIgnoreCase));
        if (listIndex < 0) listIndex = 0;
        for (var i = 0; i < faceCount; i++)
        {
            var values = body[vertexCount + i].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length < 1 || !int.TryParse(values[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                throw new MeshParseException("invalid-index", "The PLY contains an invalid face row.");
            if (n < 3 || values.Length < n + 1)
                throw new MeshParseException("invalid-geometry", "The PLY contains a face with fewer than three vertices.");
            var face = new List<int>(n);
            for (var j = 0; j < n; j++)
            {
                if (!int.TryParse(values[j + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) ||
                    index < 0 || index >= vertices.Count)
                    throw new MeshParseException("invalid-index", "The PLY references a vertex outside the file.");
                face.Add(index);
            }
            for (var j = 1; j + 1 < face.Count; j++) triangles.Add([face[0], face[j], face[j + 1]]);
        }
        var comments = header.Where(l => l.StartsWith("comment ", StringComparison.Ordinal))
            .Select(l => l["comment ".Length..]).Take(5).ToList();
        return new MeshData
        {
            Format = "PLY (ASCII)",
            Vertices = vertices,
            Triangles = triangles,
            IndicesShared = true,
            Metadata = new Dictionary<string, string>
            {
                ["encoding"] = "ascii",
                ["vertexProperties"] = string.Join(", ", vertexProps),
                ["faceProperties"] = string.Join(", ", faceProps),
                ["comments"] = comments.Count == 0 ? "none" : string.Join(" | ", comments),
            },
        };
    }

    private static float ReadFloat(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(offset, 4));

    private static bool TryDouble(string value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) &&
        double.IsFinite(result);
}
