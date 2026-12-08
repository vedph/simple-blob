using SimpleBlob.Api.Models;
using SimpleBlob.Cli.Commands;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class CommandsTest
{
    [Theory]
    [InlineData("a=1", "a", "1")]
    [InlineData(" a =x=y", "a", "x=y")]
    [InlineData("flag", "flag", "")]
    [InlineData("a=", "a", "")]
    public void ParseProperty_Ok(string pair, string name, string value)
    {
        BlobItemPropertyModel prop = AddPropertiesCommand.ParseProperty(pair);
        Assert.Equal(name, prop.Name);
        Assert.Equal(value, prop.Value);
    }

    [Theory]
    [InlineData("doc.txt", false)]
    [InlineData("doc.meta", true)]
    [InlineData("DOC.META", true)]
    [InlineData("doc.bak", true)]
    [InlineData("doc.tmp", true)]
    public void IsSkipped_Extension(string path, bool expected)
    {
        UploadCommandSettings settings = new()
        {
            MetaExtension = ".meta",
            ExcludedExtensions = ["bak", ".tmp"]
        };
        Assert.Equal(expected, UploadCommand.IsSkipped(path, settings));
    }

    [Theory]
    [InlineData("doc.txt", false)]
    [InlineData("doc_meta.txt", true)]
    [InlineData("doc.meta", false)]
    public void IsSkipped_Prefix(string path, bool expected)
    {
        UploadCommandSettings settings = new()
        {
            MetaExtension = ".meta",
            MetaPrefix = "_meta"
        };
        Assert.Equal(expected, UploadCommand.IsSkipped(path, settings));
    }

    [Theory]
    [InlineData("doc.txt", false)]
    [InlineData("doc.txt.csv", true)]
    [InlineData("doc_meta.txt", false)]
    public void IsSkipped_Suffix(string path, bool expected)
    {
        UploadCommandSettings settings = new()
        {
            MetaPrefix = "_meta",
            MetaSuffix = ".csv"
        };
        Assert.Equal(expected, UploadCommand.IsSkipped(path, settings));
    }
}
