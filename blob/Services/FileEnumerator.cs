using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// File enumerator utility.
/// </summary>
public static class FileEnumerator
{
    /// <summary>
    /// Enumerates all the files matching <paramref name="mask" /> in
    /// <paramref name="directory" />, sorting them by their full path.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <param name="mask">The mask. This is a file system mask (with
    /// wildcards <c>*</c> and <c>?</c>), or a regular expression matched
    /// against file names when <paramref name="regex"/> is true.</param>
    /// <param name="regex">If set to <c>true</c>, the mask is a regular
    /// expression (case insensitive).</param>
    /// <param name="recursive">If set to <c>true</c>, enumeration is
    /// recursive across subdirectories.</param>
    /// <returns>Files, sorted by their full path.</returns>
    /// <exception cref="ArgumentNullException">directory or mask</exception>
    public static IEnumerable<string> Enumerate(
        string directory,
        string mask,
        bool regex = false,
        bool recursive = false)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(mask);

        SearchOption option = recursive
            ? SearchOption.AllDirectories
            : SearchOption.TopDirectoryOnly;

        if (!regex)
        {
            return Directory.EnumerateFiles(directory, mask, option)
                .Order(StringComparer.Ordinal);
        }

        Regex r = new(mask, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
        return Directory.EnumerateFiles(directory, "*", option)
            .Where(file => r.IsMatch(Path.GetFileName(file)))
            .Order(StringComparer.Ordinal);
    }
}
