using System;
using System.Buffers;
using System.IO;
using System.IO.Hashing;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Core;

/// <summary>
/// Content hashing used by the BLOB store. This is the standard CRC-32
/// (ISO-HDLC, the one used by zip and PNG), the same value computed by
/// the <c>Crc32Algorithm</c> of the Crc32.NET library used by previous
/// versions, so that stored hashes remain valid. Both the server and its
/// clients must use this algorithm to compare contents.
/// </summary>
public static class ContentHash
{
    /// <summary>
    /// The size of the buffer used when reading streams.
    /// </summary>
    public const int BufferSize = 81920;

    /// <summary>
    /// Computes the hash of the specified data.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>Hash.</returns>
    public static long Compute(ReadOnlySpan<byte> data)
        => Crc32.HashToUInt32(data);

    /// <summary>
    /// Computes the hash of the specified stream, reading it from its
    /// current position up to its end.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Hash.</returns>
    /// <exception cref="ArgumentNullException">stream</exception>
    public static async Task<long> ComputeAsync(Stream stream,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        Crc32 crc = new();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            int read;
            while ((read = await stream.ReadAsync(
                buffer.AsMemory(0, BufferSize), cancel)) > 0)
            {
                crc.Append(buffer.AsSpan(0, read));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        return crc.GetCurrentHashAsUInt32();
    }

    /// <summary>
    /// Computes the hash of the file with the specified path.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Hash.</returns>
    /// <exception cref="ArgumentNullException">path</exception>
    public static async Task<long> ComputeAsync(string path,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(path);

        await using FileStream stream = new(path, FileMode.Open,
            FileAccess.Read, FileShare.Read, BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await ComputeAsync(stream, cancel);
    }
}
