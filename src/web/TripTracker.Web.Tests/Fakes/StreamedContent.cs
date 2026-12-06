using System.Net;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>
/// A body of a given size that is produced only as it is read, so a test can see how much of it a client took.
/// Unlike <see cref="ByteArrayContent"/> it is not buffered, and its length is told in the headers only on request.
/// </summary>
internal sealed class StreamedContent : HttpContent
{
    private readonly CountingStream _stream;

    public StreamedContent(long size, string mediaType, bool announceLength)
    {
        _stream = new CountingStream(size);
        Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
        if (announceLength)
        {
            Headers.ContentLength = size;
        }
    }

    /// <summary>How many bytes the client has read so far.</summary>
    public long BytesRead => _stream.BytesRead;

    protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(_stream);

    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
        Task.FromResult<Stream>(_stream);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        throw new NotSupportedException("The test reads this content as a stream.");

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    private sealed class CountingStream : Stream
    {
        private readonly long _size;

        public CountingStream(long size)
        {
            _size = size;
        }

        public long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var count = (int)Math.Min(buffer.Length, _size - BytesRead);
            buffer[..count].Fill(0x2A);
            BytesRead += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
