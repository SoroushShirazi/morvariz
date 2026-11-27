// Feature 40: dependency-free raster dimension reader (PNG IHDR / JPEG SOF).
// Used for logo minimum/maximum dimension validation without loading a
// native imaging stack. Returns false for anything it cannot parse safely.

namespace DentalLab.Application.Branding;

public static class ImageDimensions
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool TryRead(Stream content, string contentType, out int width, out int height)
    {
        width = 0; height = 0;
        try
        {
            if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
                return TryReadPng(content, out width, out height);
            if (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
                return TryReadJpeg(content, out width, out height);
            return false;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return false; }
    }

    private static bool TryReadPng(Stream content, out int width, out int height)
    {
        width = 0; height = 0;
        Span<byte> header = stackalloc byte[33];
        content.Seek(0, SeekOrigin.Begin);
        if (ReadExactly(content, header) != header.Length) return false;
        if (!header[..8].SequenceEqual(PngSignature)) return false;
        // Length(4) + "IHDR"(4) + width u32 BE + height u32 BE.
        if (header[12] != 'I' || header[13] != 'H' || header[14] != 'D' || header[15] != 'R') return false;
        width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
        height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
        return width > 0 && height > 0;
    }

    private static bool TryReadJpeg(Stream content, out int width, out int height)
    {
        width = 0; height = 0;
        content.Seek(0, SeekOrigin.Begin);
        Span<byte> two = stackalloc byte[2];
        if (ReadExactly(content, two) != 2 || two[0] != 0xFF || two[1] != 0xD8) return false;
        Span<byte> seg = stackalloc byte[4];
        for (var guard = 0; guard < 64; guard++)
        {
            // Find marker prefix (skip fill bytes and entropy padding).
            int b;
            do { b = content.ReadByte(); if (b < 0) return false; } while (b != 0xFF);
            int marker;
            do { marker = content.ReadByte(); if (marker < 0) return false; } while (marker == 0xFF);
            if (marker is 0xD8 or 0xD9) continue; // SOI / EOI
            if (marker is >= 0xD0 and <= 0xD7) continue; // RSTn (no length)
            if (ReadExactly(content, seg[..2]) != 2) return false;
            var length = (seg[0] << 8) | seg[1];
            if (length < 2) return false;
            if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3) // SOF: precision + H + W
            {
                Span<byte> sof = stackalloc byte[5];
                if (ReadExactly(content, sof) != 5) return false;
                height = (sof[1] << 8) | sof[2];
                width = (sof[3] << 8) | sof[4];
                return width > 0 && height > 0;
            }
            if (marker == 0xDA) return false; // SOS: dimensions must precede scan data
            if (content.Seek(length - 2, SeekOrigin.Current) < 0) return false;
        }
        return false;
    }

    private static int ReadExactly(Stream content, Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = content.Read(buffer.Slice(total));
            if (read == 0) break;
            total += read;
        }
        return total;
    }
}
