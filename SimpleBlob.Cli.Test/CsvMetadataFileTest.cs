using SimpleBlob.Cli.Services;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class CsvMetadataFileTest
{
    [Fact]
    public void Read_Simple_Ok()
    {
        CsvMetadataFile file = new();
        IList<KeyValuePair<string, string>> meta = file.Read(
            new StringReader("author,Homer\ntitle,\"Iliad, book 1\"\n"));

        Assert.Equal(
        [
            new("author", "Homer"),
            new("title", "Iliad, book 1"),
        ], meta);
    }

    [Fact]
    public void Read_MissingValueAndEmptyName_Handled()
    {
        CsvMetadataFile file = new();
        IList<KeyValuePair<string, string>> meta = file.Read(
            new StringReader("lang\n,orphan\n\ndate,1990"));

        Assert.Equal(
        [
            new("lang", ""),
            new("date", "1990"),
        ], meta);
    }

    [Fact]
    public void Read_Tab_Ok()
    {
        CsvMetadataFile file = new() { Separator = '\t' };
        IList<KeyValuePair<string, string>> meta = file.Read(
            new StringReader("note\ta, b; c\n"));

        Assert.Equal([new("note", "a, b; c")], meta);
    }

    [Fact]
    public void Read_LeavesReaderOpen()
    {
        StringReader reader = new("a,1");
        new CsvMetadataFile().Read(reader);
        reader.ReadToEnd(); // throws if disposed
    }

    [Theory]
    [InlineData(',')]
    [InlineData(';')]
    [InlineData('\t')]
    public void WriteRead_RoundTrip(char separator)
    {
        CsvMetadataFile file = new() { Separator = separator };
        List<KeyValuePair<string, string>> meta =
        [
            new("z", "last"),
            new("a", "with \"quotes\", commas; and\ttab"),
            new("m", ""),
            new("n", "multi\nline"),
        ];

        StringWriter writer = new();
        file.Write(meta, writer);
        IList<KeyValuePair<string, string>> read =
            file.Read(new StringReader(writer.ToString()));

        // written sorted by name
        Assert.Equal(
        [
            new("a", "with \"quotes\", commas; and\ttab"),
            new("m", ""),
            new("n", "multi\nline"),
            new("z", "last"),
        ], read);
    }

    [Fact]
    public void WriteRead_File_RoundTrip()
    {
        string path = Path.GetTempFileName();
        try
        {
            CsvMetadataFile file = new();
            file.Write([new("città", "Città di Castello")], path);

            // no BOM
            byte[] bytes = File.ReadAllBytes(path);
            Assert.NotEqual(0xEF, bytes[0]);

            Assert.Equal([new("città", "Città di Castello")],
                file.Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
