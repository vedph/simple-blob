using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// Progress reporter invoking its handler synchronously, so that values
/// are received in order (unlike <see cref="Progress{T}"/>, which posts
/// them to the thread pool in console applications).
/// </summary>
/// <typeparam name="T">The type of progress value.</typeparam>
/// <param name="handler">The handler.</param>
internal sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
{
    private readonly Action<T> _handler = handler
        ?? throw new ArgumentNullException(nameof(handler));

    public void Report(T value) => _handler(value);
}

/// <summary>
/// Read-only stream wrapper reporting the count of bytes read so far.
/// </summary>
/// <param name="inner">The inner stream, which is not disposed by this
/// wrapper.</param>
/// <param name="progress">The progress reporter.</param>
internal sealed class ProgressStream(Stream inner, IProgress<long> progress)
    : Stream
{
    private readonly Stream _inner = inner
        ?? throw new ArgumentNullException(nameof(inner));
    private readonly IProgress<long> _progress = progress
        ?? throw new ArgumentNullException(nameof(progress));

    private int Advance(int read)
    {
        if (read > 0) _progress.Report(_inner.Position);
        return read;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
        => Advance(_inner.Read(buffer, offset, count));

    public override async Task<int> ReadAsync(byte[] buffer, int offset,
        int count, CancellationToken cancellationToken)
        => Advance(await _inner.ReadAsync(buffer.AsMemory(offset, count),
            cancellationToken));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
        CancellationToken cancellationToken = default)
        => Advance(await _inner.ReadAsync(buffer, cancellationToken));

    public override long Seek(long offset, SeekOrigin origin)
        => _inner.Seek(offset, origin);

    public override void Flush()
    {
    }

    public override void SetLength(long value)
        => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();
}
