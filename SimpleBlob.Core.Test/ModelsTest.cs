using System;
using Xunit;

namespace SimpleBlob.Core.Test;

public sealed class ModelsTest
{
    [Fact]
    public void BlobItem_New_UtcDateAndEmptyStrings()
    {
        BlobItem item = new();
        Assert.Equal("", item.Id);
        Assert.Equal("", item.UserId);
        Assert.Equal(DateTimeKind.Utc, item.DateModified.Kind);
    }

    [Fact]
    public void BlobItemContent_New_NoContent()
    {
        BlobItemContent content = new();
        Assert.Null(content.Content);
        Assert.Equal(DateTimeKind.Utc, content.DateModified.Kind);
    }

    [Fact]
    public void BlobItemPropertyFilter_ToString_Ok()
    {
        Assert.Equal("author=V*",
            new BlobItemPropertyFilter("author", "V*").ToString());
    }
}
