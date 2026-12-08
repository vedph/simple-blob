using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace SimpleBlob.Core.Test;

public sealed class ContentHashTest
{
    // the standard CRC-32 check value for "123456789"
    private const long CHECK_VALUE = 0xCBF43926;

    [Fact]
    public void Compute_CheckValue_Ok()
    {
        Assert.Equal(CHECK_VALUE,
            ContentHash.Compute(Encoding.ASCII.GetBytes("123456789")));
    }

    [Fact]
    public void Compute_Empty_Zero()
    {
        Assert.Equal(0, ContentHash.Compute([]));
    }

    [Fact]
    public async Task ComputeAsync_Stream_SameAsSpan()
    {
        // larger than the buffer, to test chunked hashing
        byte[] data = new byte[ContentHash.BufferSize * 3 + 17];
        new Random(42).NextBytes(data);

        long hash = await ContentHash.ComputeAsync(new MemoryStream(data),
            TestContext.Current.CancellationToken);

        Assert.Equal(ContentHash.Compute(data), hash);
        Assert.InRange(hash, 0, uint.MaxValue);
    }

    [Fact]
    public async Task ComputeAsync_File_Ok()
    {
        string path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "123456789",
                TestContext.Current.CancellationToken);
            Assert.Equal(CHECK_VALUE, await ContentHash.ComputeAsync(path,
                TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
