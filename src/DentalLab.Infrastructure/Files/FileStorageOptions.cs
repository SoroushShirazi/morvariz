// M03 foundation: file-store options (A6: validation at startup via ValidateOnStart).
// The default allowlist is intentionally narrow: sniff-verifiable types only. CAD/3D types are
// added in M07 TOGETHER with the scan gate (INV-008) — never before.

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Infrastructure.Files;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    [Required] public string RootPath { get; set; } = "filestore";
    [Range(1, 2L * 1024 * 1024 * 1024)] public long MaxBytes { get; set; } = 200L * 1024 * 1024;
    [MinLength(1)] public string[] AllowedContentTypes { get; set; } =
    [
        "image/png", "image/jpeg", "application/pdf", "application/zip", "text/plain",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        // M10 Studio: inert geometry formats. Accepted only with structural sniffing below;
        // no format is served back as a page/download without authorization.
        // GLB: self-contained binary glTF (magic + version + length checked).
        // 3MF: OPC ZIP with the mandatory 3D model part (entry names checked, never extracted).
        "model/stl", "model/obj", "model/ply", "model/gltf-binary", "model/3mf"
    ];
}
