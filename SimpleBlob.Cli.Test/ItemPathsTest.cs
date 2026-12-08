using SimpleBlob.Cli.Services;
using System;
using System.IO;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class ItemPathsTest
{
    private static readonly string Root =
        Path.Combine(Path.GetTempPath(), "blob-out");

    private static string Expected(params string[] segments) =>
        Path.GetFullPath(Path.Combine([Root, .. segments]));

    [Theory]
    [InlineData("a/b/c.txt", "|", "a|b|c.txt")]
    [InlineData(@"a\b\c.txt", "|", "a|b|c.txt")]
    [InlineData("c.txt", "|", "c.txt")]
    [InlineData("a/b.txt", "", "ab.txt")]
    public void GetItemId_Ok(string path, string delimiter, string expected)
    {
        Assert.Equal(expected, ItemPaths.GetItemId(path, delimiter));
    }

    [Fact]
    public void GetSafeFilePath_Plain_Ok()
    {
        Assert.Equal(Expected("a", "b", "c.txt"),
            ItemPaths.GetSafeFilePath(Root, "a|b|c.txt", "|"));
    }

    [Fact]
    public void GetSafeFilePath_NoDelimiter_SingleFile()
    {
        Assert.Equal(Expected("a_b_c.txt"),
            ItemPaths.GetSafeFilePath(Root, "a/b\\c.txt", ""));
    }

    [Theory]
    [InlineData("..|..|etc|passwd", new[] { "__", "__", "etc", "passwd" })]
    [InlineData("..", new[] { "__" })]
    [InlineData(".|x", new[] { "_", "x" })]
    [InlineData("a||b", new[] { "a", "_", "b" })]
    [InlineData("a/../../b", new[] { "a_.._.._b" })]
    [InlineData("name. |x", new[] { "name", "x" })]
    [InlineData("c:|x", new[] { "c_", "x" })]
    [InlineData("a*?\"<>|b", new[] { "a_____", "b" })]
    public void GetSafeFilePath_Unsafe_StaysInside(string id, string[] segments)
    {
        string path = ItemPaths.GetSafeFilePath(Root, id, "|");

        Assert.Equal(Expected(segments), path);
        Assert.StartsWith(Path.GetFullPath(Root) + Path.DirectorySeparatorChar,
            path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetSafeFilePath_RootedSegment_StaysInside()
    {
        string path = ItemPaths.GetSafeFilePath(Root, "/etc/passwd", "/");
        Assert.Equal(Expected("_", "etc", "passwd"), path);
    }

    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData(".meta", null, null, "doc.meta")]
    [InlineData(null, "_meta", null, "doc_meta.txt")]
    [InlineData(".meta", "_meta", null, "doc_meta.txt")]
    [InlineData(null, null, ".meta", "doc.txt.meta")]
    [InlineData(".csv", null, ".meta", "doc.csv.meta")]
    [InlineData(null, "_m", ".csv", "doc_m.txt.csv")]
    public void GetMetadataPath_Ok(string? ext, string? prefix, string? suffix,
        string? expected)
    {
        string dir = Path.Combine("data", "in");
        string? path = ItemPaths.GetMetadataPath(Path.Combine(dir, "doc.txt"),
            ext, prefix, suffix);

        Assert.Equal(expected is null ? null : Path.Combine(dir, expected),
            path);
    }
}
