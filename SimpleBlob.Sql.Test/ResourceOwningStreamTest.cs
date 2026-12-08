using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace SimpleBlob.Sql.Test;

public sealed class ResourceOwningStreamTest
{
    private sealed class Resource : IAsyncDisposable, IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task Read_DelegatesToInner()
    {
        await using ResourceOwningStream stream = new(
            new MemoryStream([1, 2, 3]));
        byte[] buf = new byte[3];

        int read = await stream.ReadAsync(buf,
            TestContext.Current.CancellationToken);

        Assert.Equal(3, read);
        Assert.Equal([1, 2, 3], buf);
        Assert.False(stream.CanSeek);
        Assert.False(stream.CanWrite);
    }

    [Fact]
    public async Task DisposeAsync_DisposesInnerAndResourcesOnce()
    {
        MemoryStream inner = new([1]);
        Resource r1 = new(), r2 = new();
        ResourceOwningStream stream = new(inner, r1, r2);

        await stream.DisposeAsync();
        await stream.DisposeAsync();
        stream.Dispose();

        Assert.False(inner.CanRead);
        Assert.Equal(1, r1.DisposeCount);
        Assert.Equal(1, r2.DisposeCount);
    }

    [Fact]
    public void Dispose_DisposesInnerAndResources()
    {
        MemoryStream inner = new([1]);
        Resource r = new();
        ResourceOwningStream stream = new(inner, r);

        stream.Dispose();

        Assert.False(inner.CanRead);
        Assert.Equal(1, r.DisposeCount);
    }
}
