using SimpleBlob.Core;
using System.Collections.Generic;
using Xunit;

namespace SimpleBlob.Api.Models.Test;

public sealed class BlobItemPropertiesModelTest
{
    [Fact]
    public void ToProperties_NoProperties_Empty()
    {
        Assert.Empty(new BlobItemPropertiesModel { ItemId = "x" }
            .ToProperties());
    }

    [Fact]
    public void ToProperties_NullValue_Empty()
    {
        BlobItemPropertiesModel model = new()
        {
            ItemId = "x",
            Properties =
            [
                new BlobItemPropertyModel { Name = "a", Value = "1" },
                new BlobItemPropertyModel { Name = "b", Value = null },
            ]
        };

        IList<BlobItemProperty> props = model.ToProperties();

        Assert.Equal(2, props.Count);
        Assert.All(props, p => Assert.Equal("x", p.ItemId));
        Assert.Equal("a", props[0].Name);
        Assert.Equal("1", props[0].Value);
        Assert.Equal("b", props[1].Name);
        Assert.Equal("", props[1].Value);
    }

    [Fact]
    public void ToString_Ok()
    {
        BlobItemPropertiesModel model = new()
        {
            ItemId = "x",
            Properties =
            [
                new BlobItemPropertyModel { Name = "a", Value = "1" },
                new BlobItemPropertyModel { Name = "b", Value = "2" },
            ]
        };
        Assert.Equal("ItemId=x: a=1; b=2", model.ToString());
    }
}
