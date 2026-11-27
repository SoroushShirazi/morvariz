// Regression: production appsettings allowlist must admit every 3D type the
// code sniffs and the Studio UI advertises (stl/obj/ply/gltf-binary).
// A prior revision omitted model/ply, so real PLY case-file uploads were
// rejected in dev/prod while tests (own in-memory config) stayed green.
using System.Text.Json;

namespace DentalLab.UnitTests;

public sealed class FileStorageAllowlistTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DentalLab.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate DentalLab.slnx from test output.");
        return dir!.FullName;
    }

    [Fact]
    public void Production_allowlist_admits_all_sniffed_3d_types()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "DentalLab.Api", "appsettings.json");
        Assert.True(File.Exists(path), $"Missing {path}");
        // Production config loading (Microsoft.Extensions.Configuration.Json)
        // tolerates //-comments and trailing commas, so the test does too.
        using var doc = JsonDocument.Parse(File.ReadAllText(path),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var allowed = doc.RootElement
            .GetProperty("FileStorage")
            .GetProperty("AllowedContentTypes")
            .EnumerateArray()
            .Select(e => e.GetString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var required in new[] { "model/stl", "model/obj", "model/ply", "model/gltf-binary", "model/3mf" })
            Assert.Contains(required, allowed);
    }
}
