using SimpleBlob.Cli.Commands;
using SimpleBlob.Cli.Services;
using System;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class ItemListQueryTest
{
    [Fact]
    public void Build_Defaults_PagingOnly()
    {
        Assert.Equal("PageNumber=1&PageSize=20",
            ItemListQuery.Build(new ItemListSettings()));
    }

    [Fact]
    public void Build_PageOverride_Ok()
    {
        Assert.Equal("PageNumber=3&PageSize=20",
            ItemListQuery.Build(new ItemListSettings(), 3));
    }

    [Fact]
    public void Build_All_Ok()
    {
        ItemListSettings settings = new()
        {
            PageNumber = 2,
            PageSize = 10,
            Id = "odd|*",
            MimeType = "text/plain",
            MinDateModified = new DateTime(2023, 1, 2, 3, 4, 5),
            MaxDateModified = new DateTime(2024, 6, 7),
            MinSize = 1,
            MaxSize = 1000,
            LastUserId = "zeus",
            Properties = "author=V*,lang=en"
        };

        Assert.Equal(
            "PageNumber=2&PageSize=10" +
            "&Id=odd%7C%2A" +
            "&MimeType=text%2Fplain" +
            "&MinDateModified=2023-01-02T03%3A04%3A05" +
            "&MaxDateModified=2024-06-07T00%3A00%3A00" +
            "&MinSize=1&MaxSize=1000" +
            "&UserId=zeus" +
            "&Properties=author%3DV%2A%2Clang%3Den",
            ItemListQuery.Build(settings));
    }

    [Fact]
    public void Build_MimeType_NotId()
    {
        // regression: MimeType was sent with the value of Id
        string query = ItemListQuery.Build(new ItemListSettings
        {
            Id = "x",
            MimeType = "image/png"
        });
        Assert.Contains("MimeType=image%2Fpng", query);
    }

    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 100, true)]
    public void Validate_Paging(int number, int size, bool valid)
    {
        Assert.Equal(valid, new ItemListSettings
        {
            PageNumber = number,
            PageSize = size
        }.Validate().Successful);
    }
}
