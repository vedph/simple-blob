using SimpleBlob.Core;
using System;
using System.Buffers;
using System.Data.Common;
using System.IO;
using System.IO.Hashing;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Sql;

/// <summary>
/// Base class for SQL-based simple BLOB stores. This wraps a
/// <see cref="DbDataSource"/>, which provides pooled connections: each
/// operation opens its own connection, so that a store instance is
/// thread-safe and can be shared.
/// </summary>
public abstract class SqlSimpleBlobStore : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// The name of the items table.
    /// </summary>
    public const string T_ITEM = "item";

    /// <summary>
    /// The name of the item properties table.
    /// </summary>
    public const string T_PROP = "item_property";

    /// <summary>
    /// The name of the item contents table.
    /// </summary>
    public const string T_CONT = "item_content";

    private readonly bool _ownsDataSource;
    private bool _disposed;

    /// <summary>
    /// Gets the data source used by this store.
    /// </summary>
    protected DbDataSource DataSource { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlSimpleBlobStore"/>
    /// class.
    /// </summary>
    /// <param name="dataSource">The data source.</param>
    /// <param name="ownsDataSource">True if this store owns the data source,
    /// and thus disposes it when disposed.</param>
    /// <exception cref="ArgumentNullException">dataSource</exception>
    protected SqlSimpleBlobStore(DbDataSource dataSource, bool ownsDataSource)
    {
        DataSource = dataSource
            ?? throw new ArgumentNullException(nameof(dataSource));
        _ownsDataSource = ownsDataSource;
    }

    /// <summary>
    /// Reads the content from the specified stream into memory, computing
    /// its hash.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The buffered content.</returns>
    /// <exception cref="ArgumentNullException">content</exception>
    public static async Task<BufferedContent> ReadContentAsync(Stream content,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        MemoryStream ms = content.CanSeek
            ? new MemoryStream((int)Math.Min(
                Math.Max(content.Length - content.Position, 0), int.MaxValue))
            : new MemoryStream();
        Crc32 crc = new();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ContentHash.BufferSize);
        try
        {
            int read;
            while ((read = await content.ReadAsync(
                buffer.AsMemory(0, ContentHash.BufferSize), cancel)) > 0)
            {
                crc.Append(buffer.AsSpan(0, read));
                ms.Write(buffer, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        // avoid copying: expose the memory stream's buffer
        return new BufferedContent(
            new ArraySegment<byte>(ms.GetBuffer(), 0, (int)ms.Length),
            crc.GetCurrentHashAsUInt32());
    }

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and
    /// unmanaged resources; <c>false</c> to release only unmanaged
    /// resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;
        if (disposing && _ownsDataSource) DataSource.Dispose();
        _disposed = true;
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing,
    /// releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing,
    /// releasing, or resetting unmanaged resources asynchronously.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            if (_ownsDataSource) await DataSource.DisposeAsync();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// A content buffered in memory with its hash.
/// </summary>
/// <param name="Data">The content data.</param>
/// <param name="Hash">The content hash (see <see cref="ContentHash"/>).</param>
public readonly record struct BufferedContent(ArraySegment<byte> Data,
    long Hash)
{
    /// <summary>
    /// Gets the content size in bytes.
    /// </summary>
    public long Size => Data.Count;
}
