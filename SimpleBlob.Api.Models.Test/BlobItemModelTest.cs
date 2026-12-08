using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Xunit;

namespace SimpleBlob.Api.Models.Test;

public sealed class BlobItemModelTest
{
    [Theory]
    [InlineData("a.txt", true)]
    [InlineData("texts|sub|a b.xml", true)]
    [InlineData("100%_*?.txt", true)]
    [InlineData("città|è", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("a/b", false)]
    [InlineData(@"a\b", false)]
    [InlineData("a\tb", false)]
    [InlineData("a\nb", false)]
    public void IsValidId_Ok(string? id, bool expected)
    {
        Assert.Equal(expected, BlobItemModel.IsValidId(id));
    }

    [Fact]
    public void IsValidId_TooLong_False()
    {
        Assert.True(BlobItemModel.IsValidId(new string('x', 300)));
        Assert.False(BlobItemModel.IsValidId(new string('x', 301)));
    }

    [Theory]
    [InlineData("a|b.txt", true)]
    [InlineData("../evil", false)]
    [InlineData("", false)]
    public void Validate_Id(string id, bool valid)
    {
        BlobItemModel model = new() { Id = id };
        List<ValidationResult> results = [];
        Assert.Equal(valid, Validator.TryValidateObject(model,
            new ValidationContext(model), results, true));
    }

    [Fact]
    public void ToItem_Ok()
    {
        Assert.Equal("a|b", new BlobItemModel { Id = "a|b" }.ToItem().Id);
    }
}
