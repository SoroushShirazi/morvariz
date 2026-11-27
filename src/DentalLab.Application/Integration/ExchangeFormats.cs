// Batch86: honest format support matrix (code, not marketing). Statuses:
// identified (extension+content-type known server-side), stored (allowlist
// + sniff at upload), parsable (three.js loaders in Studio), round-trip
// tested (real-geometry E2E exists). gltf previews locally only and is
// NOT server-stored; pdf/png/zip/txt store but are not 3D models.

namespace DentalLab.Application.Integration;

public sealed record ExchangeFormatSupport(
    string Extension, string ContentType, bool Stored, bool ParsableInStudio, bool RoundTripTested);

public static class ExchangeFormats
{
    public static readonly IReadOnlyList<ExchangeFormatSupport> All =
    [
        new("stl", "model/stl", Stored: true, ParsableInStudio: true, RoundTripTested: true),
        new("obj", "model/obj", Stored: true, ParsableInStudio: true, RoundTripTested: false),
        new("ply", "model/ply", Stored: true, ParsableInStudio: true, RoundTripTested: false),
        new("glb", "model/gltf-binary", Stored: true, ParsableInStudio: true, RoundTripTested: false),
        new("pdf", "application/pdf", Stored: true, ParsableInStudio: false, RoundTripTested: false),
        new("png", "image/png", Stored: true, ParsableInStudio: false, RoundTripTested: false),
        new("jpg", "image/jpeg", Stored: true, ParsableInStudio: false, RoundTripTested: false),
        new("jpeg", "image/jpeg", Stored: true, ParsableInStudio: false, RoundTripTested: false),
        new("zip", "application/zip", Stored: true, ParsableInStudio: false, RoundTripTested: false),
        new("txt", "text/plain", Stored: true, ParsableInStudio: false, RoundTripTested: false),
    ];

    public static ExchangeFormatSupport? ForFileName(string fileName)
    {
        var ext = System.IO.Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();
        return All.FirstOrDefault(f => f.Extension == ext);
    }

    public static bool IsStudioParsable(string fileName) => ForFileName(fileName)?.ParsableInStudio == true;
}
