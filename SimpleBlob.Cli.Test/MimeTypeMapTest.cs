using SimpleBlob.Cli.Services;
using System.IO;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class MimeTypeMapTest
{
    [Fact]
    public void GetType_Default_LoadsEmbedded()
    {
        MimeTypeMap map = new();

        Assert.Equal("audio/aac", map.GetType(".aac"));
        Assert.True(map.Count > 10);
    }

    [Theory]
    [InlineData(".AAC")]
    [InlineData("aac")]
    [InlineData(" .aac ")]
    public void GetType_NormalizesExtension(string ext)
    {
        Assert.Equal("audio/aac", new MimeTypeMap().GetType(ext));
    }

    [Fact]
    public void GetType_Unknown_Null()
    {
        Assert.Null(new MimeTypeMap().GetType(".nothing-like-this"));
    }

    [Fact]
    public void Load_Custom_ReplacesDefault()
    {
        MimeTypeMap map = new();
        map.Load(new StringReader(
            "type,extension\ntext/x-custom,cst\n,.empty\ntext/plain,.txt"));

        Assert.Equal(2, map.Count);
        Assert.Equal("text/x-custom", map.GetType(".cst"));
        Assert.Null(map.GetType(".aac"));
    }

    [Fact]
    public void Load_MissingColumn_Throws()
    {
        Assert.Throws<InvalidDataException>(() => new MimeTypeMap().Load(
            new StringReader("ext,type\n.txt,text/plain")));
    }
}
