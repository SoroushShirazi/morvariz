// M03 foundation: local-filesystem IFileStore (A6: dev implementation).
// Security properties (tested): random tenant-prefixed keys, user names never become paths,
// allowlist + size enforced BEFORE bytes land, content sniffed where signatures exist,
// internal paths never leave the process (callers see opaque keys only).

using System.Security.Cryptography;
using DentalLab.Application.Files;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DentalLab.Application.Files.Ports;

namespace DentalLab.Infrastructure.Files;

public sealed class LocalFileStore(
    IOptions<FileStorageOptions> options,
    IClock clock,
    ILogger<LocalFileStore> logger) : IFileStore
{
    private readonly string _root = Path.GetFullPath(
        options.Value.RootPath,
        AppContext.BaseDirectory);

    public async Task<Result<StoredFile>> StoreAsync(
        Stream content, string contentType, string suggestedName, Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        if (content is null) return Result<StoredFile>.Fail(Errors.Validation("Content is required."));
        if (tenantId == Guid.Empty) return Result<StoredFile>.Fail(Errors.Validation("TenantId is required."));
        if (string.IsNullOrWhiteSpace(contentType)) return Result<StoredFile>.Fail(Errors.Validation("ContentType is required."));

        var allowed = options.Value.AllowedContentTypes;
        if (!allowed.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            return Result<StoredFile>.Fail(Errors.Validation($"Content type '{contentType}' is not allowed."));

        var safeName = FileNameSanitizer.Sanitize(suggestedName);
        var key = BuildKey(tenantId, contentType);
        var fullPath = CombineChecked(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        var tempPath = fullPath + ".part-" + Guid.NewGuid().ToString("N");
        long size = 0;
        string hash;
        try
        {
            await using (var target = File.Create(tempPath))
            {
                using var sha = SHA256.Create();
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    size += read;
                    if (size > options.Value.MaxBytes)
                    {
                        target.Close();
                        File.Delete(tempPath);
                        return Result<StoredFile>.Fail(Errors.Validation(
                            $"File exceeds the maximum size of {options.Value.MaxBytes} bytes."));
                    }
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                sha.TransformFinalBlock([], 0, 0);
                hash = Convert.ToHexString(sha.Hash!);
            }

            if (!SniffMatches(tempPath, contentType))
            {
                File.Delete(tempPath);
                return Result<StoredFile>.Fail(Errors.Validation(
                    $"Content does not match the declared type '{contentType}'."));
            }

            File.Move(tempPath, fullPath);
        }
        catch
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            throw;
        }

        logger.LogInformation("Stored file {Key} ({Size} bytes, {Type}) at {Time}.",
            key, size, contentType, clock.UtcNow);
        return Result<StoredFile>.Ok(new StoredFile(key, size, contentType, hash));
    }

    public Task<Result<OpenedFile>> OpenReadAsync(
        string key, Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (!TryResolve(key, tenantId, out var fullPath))
            return Task.FromResult(Result<OpenedFile>.Fail(Errors.NotFound("file", "requested")));
        if (!File.Exists(fullPath))
            return Task.FromResult(Result<OpenedFile>.Fail(Errors.NotFound("file", "requested")));

        var info = new FileInfo(fullPath);
        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult(Result<OpenedFile>.Ok(new OpenedFile(stream, info.Length, GuessType(fullPath))));
    }

    public Task<Result> DeleteAsync(string key, Guid tenantId, CancellationToken cancellationToken = default)
    {
        // Idempotent: deleting a missing key succeeds (retention jobs must be safely repeatable).
        if (TryResolve(key, tenantId, out var fullPath) && File.Exists(fullPath)) File.Delete(fullPath);
        return Task.FromResult(Result.Ok());
    }

    internal string RootForTests => _root;

    private static string BuildKey(Guid tenantId, string contentType)
    {
        var ext = contentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "application/pdf" => ".pdf",
            "application/zip" => ".zip",
            "text/plain" => ".txt",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
            "model/stl" => ".stl",
            "model/obj" => ".obj",
            "model/ply" => ".ply",
            "model/gltf-binary" => ".glb",
            "model/3mf" => ".3mf",
            _ => string.Empty
        };
        return $"{tenantId:N}/{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}{ext}".Replace('\\', '/');
    }

    private bool TryResolve(string key, Guid tenantId, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrWhiteSpace(key) || key.Contains("..")) return false;
        if (key.StartsWith('/') || Path.IsPathRooted(key)) return false;
        // Tenant prefix MUST match: cross-tenant key guessing yields NotFound, never bytes (INV-001).
        if (!key.StartsWith(tenantId.ToString("N") + "/", StringComparison.OrdinalIgnoreCase)) return false;

        var combined = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!combined.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
        fullPath = combined;
        return true;
    }

    private string CombineChecked(string key)
    {
        var combined = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!combined.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Generated key escaped the store root.");
        return combined;
    }

    private static bool SniffMatches(string path, string contentType)
    {
        using var fs = File.OpenRead(path);
        Span<byte> head = stackalloc byte[12];
        var read = fs.Read(head);
        return contentType.ToLowerInvariant() switch
        {
            // PNG: 89 50 4E 47 0D 0A 1A 0A
            "image/png" => read >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47,
            // JPEG: FF D8 FF
            "image/jpeg" => read >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
            // PDF: %PDF
            "application/pdf" => read >= 4 && head[0] == 0x25 && head[1] == 0x50 && head[2] == 0x44 && head[3] == 0x46,
            // ZIP: PK\x03\x04 (empty archive PK\x05\x06, spanned PK\x07\x08)
            "application/zip" => read >= 4 && head[0] == 0x50 && head[1] == 0x4B
                && (head[2] == 0x03 || head[2] == 0x05 || head[2] == 0x07) && (head[3] == 0x04 || head[3] == 0x06 || head[3] == 0x08),
            // DOCX is an OPC ZIP container; the archive structure is parsed with limits later.
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" =>
                read >= 4 && head[0] == 0x50 && head[1] == 0x4B
                    && (head[2] == 0x03 || head[2] == 0x05 || head[2] == 0x07)
                    && (head[3] == 0x04 || head[3] == 0x06 || head[3] == 0x08),
            // Plain text: no NUL bytes in the head sample (cheap, pragmatic).
            "text/plain" => !head[..read].Contains((byte)0),
            // Mesh formats: structural checks, not extension trust (see helpers below).
            "model/stl" => SniffStl(path),
            "model/obj" => SniffObj(path),
            "model/ply" => SniffPly(path),
            "model/gltf-binary" => SniffGlb(path),
            "model/3mf" => Sniff3mf(path),
            _ => true // allowlisted but unsniffable: accepted here; M07 scan gate governs downloads.
        };
    }

    // Binary STL: 80-byte header + uint32 facet count, and the exact expected byte length.
    // ASCII STL: begins with "solid" and declares a facet in the head window.
    private static bool SniffStl(string path)
    {
        using var fs = File.OpenRead(path);
        var length = fs.Length;
        if (length >= 84)
        {
            Span<byte> header = stackalloc byte[84];
            fs.ReadExactly(header);
            var facets = BitConverter.ToUInt32(header[80..84]);
            if (facets is > 0 and <= 10_000_000 && length == 84L + 50L * facets) return true;
        }

        fs.Position = 0;
        Span<byte> head = stackalloc byte[1024];
        var read = fs.Read(head);
        var text = System.Text.Encoding.ASCII.GetString(head[..read]);
        var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return trimmed.StartsWith("solid", StringComparison.OrdinalIgnoreCase)
            && text.Contains("facet", StringComparison.OrdinalIgnoreCase);
    }

    // OBJ: text (no NUL bytes) that actually declares geometry.
    private static bool SniffObj(string path)
    {
        using var fs = File.OpenRead(path);
        Span<byte> head = stackalloc byte[4096];
        var read = fs.Read(head);
        if (read == 0 || head[..read].Contains((byte)0)) return false;
        var text = System.Text.Encoding.UTF8.GetString(head[..read]);
        foreach (var line in text.Split('\n'))
        {
            var t = line.TrimStart();
            if (t.StartsWith("v ", StringComparison.Ordinal) || t.StartsWith("f ", StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    // PLY: Stanford polygon header — magic "ply", a format line, a vertex
    // element, and end_header, all inside the head window. Binary bodies stay
    // unread; only the text header is judged.
    private static bool SniffPly(string path)
    {
        using var fs = File.OpenRead(path);
        Span<byte> head = stackalloc byte[16384];
        var read = fs.Read(head);
        if (read == 0 || head[..read].Contains((byte)0)) return false;
        var text = System.Text.Encoding.ASCII.GetString(head[..read]);
        var lines = text.Split('\n');
        if (lines.Length < 4 || lines[0].Trim() != "ply") return false;
        var hasFormat = false;
        var hasVertex = false;
        var hasEnd = false;
        foreach (var raw in lines)
        {
            var t = raw.Trim();
            if (t.StartsWith("format ascii ", StringComparison.Ordinal)
                || t.StartsWith("format binary_little_endian ", StringComparison.Ordinal)
                || t.StartsWith("format binary_big_endian ", StringComparison.Ordinal)) hasFormat = true;
            else if (t.StartsWith("element vertex ", StringComparison.Ordinal)) hasVertex = true;
            else if (t == "end_header") { hasEnd = true; break; }
        }
        return hasFormat && hasVertex && hasEnd;
    }

    // GLB: binary glTF container — 12-byte header (magic "glTF", version 2,
    // declared total length) must match the file exactly. Anything else
    // (text, PNG, truncated downloads) is rejected before commit.
    private static bool SniffGlb(string path)
    {
        using var fs = File.OpenRead(path);
        if (fs.Length < 12 || fs.Length > 200L * 1024 * 1024) return false;
        Span<byte> header = stackalloc byte[12];
        fs.ReadExactly(header);
        if (header[0] != 0x67 || header[1] != 0x6C || header[2] != 0x54 || header[3] != 0x46) return false;
        if (BitConverter.ToUInt32(header[4..8]) != 2) return false;
        return BitConverter.ToUInt32(header[8..12]) == (uint)fs.Length;
    }

    // 3MF: OPC ZIP container — PK magic plus the mandatory 3D model part.
    // Entry NAMES only (never extracted): the central directory scan is
    // bounded so hostile zips cannot burn CPU here. Renamed PNGs/DOCXs and
    // model-less zips are refused before commit.
    private static bool Sniff3mf(string path)
    {
        using var fs = File.OpenRead(path);
        if (fs.Length < 4 || fs.Length > 200L * 1024 * 1024) return false;
        Span<byte> head = stackalloc byte[4];
        if (fs.Read(head) != 4) return false;
        if (head[0] != 0x50 || head[1] != 0x4B
            || (head[2] != 0x03 && head[2] != 0x05 && head[2] != 0x07)
            || (head[3] != 0x04 && head[3] != 0x06 && head[3] != 0x08)) return false;
        try
        {
            using var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
            var scanned = 0;
            var hasModel = false;
            var hasTypes = false;
            foreach (var entry in zip.Entries)
            {
                if (++scanned > 64) break;
                if (entry.FullName.Equals("3D/3dmodel.model", StringComparison.Ordinal)) hasModel = true;
                else if (entry.FullName.Equals("[Content_Types].xml", StringComparison.Ordinal)) hasTypes = true;
                if (hasModel && hasTypes) return true;
            }
            return false;
        }
        catch (InvalidDataException) { return false; }
    }

    private static string GuessType(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".pdf" => "application/pdf",
            ".zip" => "application/zip",
            ".txt" => "text/plain",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".stl" => "model/stl",
            ".obj" => "model/obj",
            ".ply" => "model/ply",
            ".glb" => "model/gltf-binary",
            ".3mf" => "model/3mf",
            _ => "application/octet-stream"
        };
}
