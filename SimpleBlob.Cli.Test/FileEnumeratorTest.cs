using SimpleBlob.Cli.Services;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace SimpleBlob.Cli.Test;

public sealed class FileEnumeratorTest : IDisposable
{
    private readonly string _dir;

    public FileEnumeratorTest()
    {
        _dir = Path.Combine(Path.GetTempPath(),
            "blob-enum-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        foreach (string name in new[] { "b.txt", "a.txt", "c.xml",
            Path.Combine("sub", "d.txt") })
        {
            File.WriteAllText(Path.Combine(_dir, name), name);
        }
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private string[] Names(string mask, bool regex, bool recursive) =>
        [.. FileEnumerator.Enumerate(_dir, mask, regex, recursive)
            .Select(p => Path.GetRelativePath(_dir, p).Replace('\\', '/'))];

    [Fact]
    public void Enumerate_Mask_Sorted()
    {
        Assert.Equal(["a.txt", "b.txt"], Names("*.txt", false, false));
    }

    [Fact]
    public void Enumerate_Recursive_Ok()
    {
        Assert.Equal(["a.txt", "b.txt", "sub/d.txt"],
            Names("*.txt", false, true));
    }

    [Fact]
    public void Enumerate_Regex_CaseInsensitive()
    {
        Assert.Equal(["a.txt", "c.xml"], Names(@"^[AC]\.", true, false));
    }
}
