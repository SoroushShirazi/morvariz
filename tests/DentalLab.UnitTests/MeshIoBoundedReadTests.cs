// MP14: MeshIo bounded reads. Pure stream fixtures only (no database, no file store):
// the metadata length is a hint and the cap is enforced while streaming.

using DentalLab.Application.Mesh;

namespace DentalLab.UnitTests;

public sealed class MeshIoBoundedReadTests
{
    private const int Cap = 4096;

    [Fact]
    public async Task Empty_stream_returns_an_empty_array()
    {
        using var stream = new MemoryStream([], writable: false);
        var result = await MeshIo.ReadBoundedAsync(stream, Cap);
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Exact_cap_stream_is_read_completely()
    {
        var payload = Payload(Cap);
        using var stream = new MemoryStream(payload, writable: false);
        var result = await MeshIo.ReadBoundedAsync(stream, Cap);
        Assert.True(result.IsSuccess);
        Assert.Equal(payload, result.Value);
    }

    [Fact]
    public async Task One_byte_over_cap_fails_with_validation()
    {
        using var stream = new MemoryStream(Payload(Cap + 1), writable: false);
        var result = await MeshIo.ReadBoundedAsync(stream, Cap);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
    }

    [Fact]
    public async Task Understated_length_cannot_smuggle_bytes_past_the_cap()
    {
        // Declared Length is 64 while the stream keeps yielding bytes. The reader must
        // stop one byte past the cap instead of buffering the whole payload.
        var payload = Payload(Cap * 3);
        using var stream = new UnderstatedLengthStream(payload, declaredLength: 64);
        var result = await MeshIo.ReadBoundedAsync(stream, Cap);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
        // One byte past the cap is enough to refuse; an unbounded reader would have
        // consumed the whole 12 KB payload.
        Assert.Equal(Cap + 1, stream.BytesRead);
    }

    [Fact]
    public async Task Cancelled_token_throws_operation_canceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var stream = new MemoryStream(Payload(Cap), writable: false);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MeshIo.ReadBoundedAsync(stream, Cap, cts.Token));
    }

    private static byte[] Payload(int size)
    {
        var bytes = new byte[size];
        for (var i = 0; i < size; i++) bytes[i] = (byte)(i % 251);
        return bytes;
    }

    /// <summary>A read-only stream that reports a small <see cref="Length"/> but keeps
    /// yielding real bytes: the classic "metadata lies about size" condition.</summary>
    private sealed class UnderstatedLengthStream(byte[] payload, long declaredLength) : Stream
    {
        private int _position;

        public int BytesRead => _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => declaredLength;
        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var take = Math.Min(buffer.Length, payload.Length - _position);
            if (take <= 0) return 0;
            payload.AsSpan(_position, take).CopyTo(buffer);
            _position += take;
            return take;
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
