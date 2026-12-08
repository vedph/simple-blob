using SimpleBlob.Cli.Services;
using System;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class CliHelperTest
{
    [Theory]
    [InlineData(null, ',')]
    [InlineData("", ',')]
    [InlineData(";", ';')]
    [InlineData("|", '|')]
    [InlineData("\\t", '\t')]
    [InlineData("tab", '\t')]
    [InlineData("TAB", '\t')]
    [InlineData("\t", '\t')]
    public void ParseSeparator_Valid(string? text, char expected)
    {
        Assert.Equal(expected, CliHelper.ParseSeparator(text));
    }

    [Theory]
    [InlineData(",,")]
    [InlineData("\"")]
    [InlineData("\n")]
    [InlineData("è")]
    public void ParseSeparator_Invalid_Throws(string text)
    {
        Assert.Throws<ArgumentException>(() => CliHelper.ParseSeparator(text));
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1 MB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5 GB")]
    [InlineData(3L * 1024 * 1024 * 1024 * 1024 * 1024, "3072 TB")]
    public void FormatSize_Ok(long size, string expected)
    {
        Assert.Equal(expected, CliHelper.FormatSize(size));
    }
}
