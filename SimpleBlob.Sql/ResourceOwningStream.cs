using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Sql;

/// <summary>
/// A read-only stream wrapping another stream, and owning a set of
/// resources which get disposed together with it. This is used to stream
/// data directly from a database, keeping its reader and connection open
/// until the consumer has finished reading.
/// </summary>
public sealed class ResourceOwningStream : Stream
{
    private readonly Stream _inner;
    private readonly IReadOnlyList<IAsyncDisposable> _resources;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceOwningStream"/>
    /// class.
    /// </summary>
    /// <param name="inner">The inner stream.</param>
    /// <param name="resources">The resources owned by this stream, which
    /// are disposed in the specified order after the inner stream.</param>
    /// <exception cref="ArgumentNullException">inner or resources</exception>
    public ResourceOwningStream(Stream inner,
        params IReadOnlyList<IAsyncDisposable> resources)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _resources = resources
            ?? throw new ArgumentNullException(nameof(resources));
    }

    /// <inheritdoc/>
    public override bool CanRead => _inner.CanRead;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
        => _inner.Read(buffer, offset, count);

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer) => _inner.Read(buffer);

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count,
        CancellationToken cancellationToken)
        => _inner.ReadAsync(buffer, offset, count, cancellationToken);

    /// <inheritdoc/>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer,
        CancellationToken cancellationToken = default)
        => _inner.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _inner.Dispose();
            foreach (IAsyncDisposable resource in _resources)
            {
                if (resource is IDisposable d) d.Dispose();
                else resource.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await _inner.DisposeAsync();
            foreach (IAsyncDisposable resource in _resources)
                await resource.DisposeAsync();
        }
        await base.DisposeAsync();
    }
}
