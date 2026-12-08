using SimpleBlob.Core;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace SimpleBlob.Sql.Test;

public sealed class SqlSimpleBlobStoreTest
{
    [Fact]
    public async Task ReadContentAsync_Empty_Ok()
    {
        BufferedContent content = await SqlSimpleBlobStore.ReadContentAsync(
            new MemoryStream(), TestContext.Current.CancellationToken);

        Assert.Equal(0, content.Size);
        Assert.Equal(0, content.Hash);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ContentHash.BufferSize)]
    [InlineData(ContentHash.BufferSize * 2 + 5)]
    public async Task ReadContentAsync_Data_SizeAndHash(int size)
    {
        byte[] data = new byte[size];
        new Random(size).NextBytes(data);

        BufferedContent content = await SqlSimpleBlobStore.ReadContentAsync(
            new MemoryStream(data), TestContext.Current.CancellationToken);

        Assert.Equal(size, content.Size);
        Assert.Equal(ContentHash.Compute(data), content.Hash);
        Assert.True(data.AsSpan().SequenceEqual(content.Data.AsSpan()));
    }

    [Fact]
    public async Task ReadContentAsync_NonSeekable_Ok()
    {
        byte[] data = [1, 2, 3, 4, 5];
        await using NonSeekableStream stream = new(data);

        BufferedContent content = await SqlSimpleBlobStore.ReadContentAsync(
            stream, TestContext.Current.CancellationToken);

        Assert.Equal(data, content.Data.ToArray());
    }

    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }
}
