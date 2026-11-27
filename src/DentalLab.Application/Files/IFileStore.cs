// M03 foundation: file-store port (ADR-0009, owner approval A6: port + local dev only).
// Production backends arrive behind this same port; callers never touch paths.

using DentalLab.Domain.Common;

namespace DentalLab.Application.Files;

public sealed record StoredFile(string Key, long SizeBytes, string ContentType, string Sha256);

public sealed record OpenedFile(Stream Content, long SizeBytes, string ContentType)
    : IDisposable
{
    public void Dispose() => Content.Dispose();
}

public interface IFileStore
{
    Task<Result<StoredFile>> StoreAsync(
        Stream content, string contentType, string suggestedName, Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<Result<OpenedFile>> OpenReadAsync(
        string key, Guid tenantId, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(
        string key, Guid tenantId, CancellationToken cancellationToken = default);
}

/// <summary>Pure filename guard (INV-018). The filename is NEVER a path: it is sanitized for
/// metadata echo only, while storage keys are always generated. Unit-tested.</summary>
public static class FileNameSanitizer
{
    private const int MaxNameLength = 180;

    public static string Sanitize(string? suggestedName)
    {
        if (string.IsNullOrWhiteSpace(suggestedName)) return "file";
        // Strip any directory components first (neutralizes "../" and "C:\..." alike).
        var name = suggestedName.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Where(c => !invalid.Contains(c) && !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length == 0) return "file";
        if (cleaned is "." or "..") return "file";
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength] : cleaned;
    }
}
