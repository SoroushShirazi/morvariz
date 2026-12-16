// MP14: bounded storage reads shared by every mesh consumer (analysis, derived
// export, comparison, precision measurement, review anchors).
// The store's declared size is a hint, never a guarantee: bytes are counted while
// streaming, the cap is enforced one byte past the limit, and a lying metadata
// length can never turn into unbounded memory use. Callers keep their cheap
// asset.SizeBytes pre-check; this helper is the enforcement when metadata lies.

using System.Buffers;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Mesh;

public static class MeshIo
{
    /// <summary>Read unit shared with the local store, which streams 81,920-byte chunks.</summary>
    public const int ChunkBytes = 81_920;

    /// <summary>Reads <paramref name="source"/> fully into memory, refusing anything past
    /// <paramref name="maxBytes"/>. <see cref="Stream.Length"/> is never consulted; the
    /// buffer grows only as real bytes arrive and never past the cap.</summary>
    /// <returns>The exact bytes on success; a <c>validation</c> error when the stream
    /// yields more than <paramref name="maxBytes"/>.</returns>
    public static async Task<Result<byte[]>> ReadBoundedAsync(
        Stream source, int maxBytes, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (maxBytes < 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));

        var chunkSize = Math.Min(ChunkBytes, Math.Max(maxBytes, 1));
        var chunk = ArrayPool<byte>.Shared.Rent(chunkSize);
        byte[]? buffer = null;
        var length = 0;
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                // Ask for at most one byte more than still fits: an over-cap stream is
                // detected without buffering beyond the limit.
                var want = (int)Math.Min((long)chunkSize, (long)maxBytes - length + 1);
                var read = await source.ReadAsync(chunk.AsMemory(0, want), ct).ConfigureAwait(false);
                if (read <= 0) break;
                if (read > maxBytes - length)
                    return Result<byte[]>.Fail(Errors.Validation(
                        $"The file exceeds the {maxBytes} byte read limit."));

                if (buffer is null)
                {
                    buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
                }
                else if (length + read > buffer.Length)
                {
                    var capacity = Math.Min((long)maxBytes, Math.Max(buffer.Length * 2L, length + read));
                    var grown = ArrayPool<byte>.Shared.Rent((int)capacity);
                    Buffer.BlockCopy(buffer, 0, grown, 0, length);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = grown;
                }

                Buffer.BlockCopy(chunk, 0, buffer, length, read);
                length += read;
            }

            if (buffer is null) return Result<byte[]>.Ok([]);
            var bytes = new byte[length];
            Buffer.BlockCopy(buffer, 0, bytes, 0, length);
            return Result<byte[]>.Ok(bytes);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
            if (buffer is not null) ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
