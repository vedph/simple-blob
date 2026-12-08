using SimpleBlob.Core;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Xunit;

namespace SimpleBlob.Api.Models.Test;

public sealed class BlobItemFilterModelTest
{
    private static List<ValidationResult> Validate(object model)
    {
        List<ValidationResult> results = [];
        Validator.TryValidateObject(model, new ValidationContext(model),
            results, true);
        return results;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" , ,")]
    [InlineData("=x")]
    public void ParseProperties_Empty_Null(string? text)
    {
        Assert.Null(BlobItemFilterModel.ParseProperties(text));
    }

    [Fact]
    public void ParseProperties_Pairs_Ok()
    {
        IList<BlobItemPropertyFilter>? filters =
            BlobItemFilterModel.ParseProperties(
                " author = V* , date=1990,lang, title=a=b");

        Assert.NotNull(filters);
        Assert.Equal(
        [
            new BlobItemPropertyFilter("author", " V*"),
            new BlobItemPropertyFilter("date", "1990"),
            new BlobItemPropertyFilter("lang", "*"),
            new BlobItemPropertyFilter("title", "a=b"),
        ], filters);
    }

    [Fact]
    public void ToFilter_CopiesAll()
    {
        BlobItemFilterModel model = new()
        {
            PageNumber = 2,
            PageSize = 50,
            Id = "a*",
            MimeType = "text/plain",
            MinDateModified = new DateTime(2020, 1, 1),
            MaxDateModified = new DateTime(2021, 1, 1),
            MinSize = 10,
            MaxSize = 100,
            UserId = "zeus",
            Properties = "lang=en"
        };

        BlobItemFilter filter = model.ToFilter();

        Assert.Equal(2, filter.PageNumber);
        Assert.Equal(50, filter.PageSize);
        Assert.Equal("a*", filter.Id);
        Assert.Equal("text/plain", filter.MimeType);
        Assert.Equal(model.MinDateModified, filter.MinDateModified);
        Assert.Equal(model.MaxDateModified, filter.MaxDateModified);
        Assert.Equal(10, filter.MinSize);
        Assert.Equal(100, filter.MaxSize);
        Assert.Equal("zeus", filter.UserId);
        Assert.Equal([new BlobItemPropertyFilter("lang", "en")],
            filter.Properties!);
    }

    [Fact]
    public void Validate_Defaults_Valid()
    {
        Assert.Empty(Validate(new BlobItemFilterModel()));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_BadPaging_Invalid(int number, int size)
    {
        Assert.NotEmpty(Validate(new BlobItemFilterModel
        {
            PageNumber = number,
            PageSize = size
        }));
    }

    [Fact]
    public void Validate_MinDateAfterMax_Invalid()
    {
        Assert.Single(Validate(new BlobItemFilterModel
        {
            MinDateModified = new DateTime(2022, 1, 1),
            MaxDateModified = new DateTime(2021, 1, 1)
        }));
    }

    [Fact]
    public void Validate_MinSizeAboveMax_Invalid()
    {
        Assert.Single(Validate(new BlobItemFilterModel
        {
            MinSize = 100,
            MaxSize = 10
        }));
    }

    [Fact]
    public void Validate_MinSizeWithoutMax_Valid()
    {
        Assert.Empty(Validate(new BlobItemFilterModel { MinSize = 100 }));
    }
}
