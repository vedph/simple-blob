using System;
using System.IO;
using System.Linq;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// Helpers for mapping item IDs to file paths and vice versa.
/// </summary>
internal static class ItemPaths
{
    private static readonly char[] _invalidChars =
        [.. Path.GetInvalidFileNameChars()
            .Union(['/', '\\', ':', '*', '?', '"', '<', '>', '|'])];

    private static string SanitizeSegment(string segment)
    {
        if (segment.Length == 0) return "_";

        char[] chars = segment.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Array.IndexOf(_invalidChars, chars[i]) > -1 ||
                char.IsControl(chars[i]))
            {
                chars[i] = '_';
            }
        }
        string s = new(chars);

        // relative path segments are not allowed, nor are names ending with
        // dots or spaces (not valid on Windows)
        if (s.Trim('.').Length == 0) return s.Replace('.', '_');
        return s.TrimEnd(' ', '.') is { Length: > 0 } t ? t : "_";
    }

    /// <summary>
    /// Builds the ID for an item uploaded from a file, from its path relative
    /// to the input directory, replacing directory separators with the
    /// specified ID delimiter.
    /// </summary>
    /// <param name="relativePath">The relative path.</param>
    /// <param name="idDelimiter">The ID delimiter (e.g. <c>|</c>).</param>
    /// <returns>ID.</returns>
    /// <exception cref="ArgumentNullException">relativePath or idDelimiter
    /// </exception>
    public static string GetItemId(string relativePath, string idDelimiter)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        ArgumentNullException.ThrowIfNull(idDelimiter);

        return relativePath.Replace("/", idDelimiter)
            .Replace("\\", idDelimiter);
    }

    /// <summary>
    /// Gets the local file path for the item with the specified ID, under
    /// <paramref name="outputDir"/>. The ID is split into virtual folders
    /// by <paramref name="idDelimiter"/>, and each segment is sanitized so
    /// that the resulting path is always inside the output directory, even
    /// for IDs including segments like <c>..</c> or characters invalid in
    /// file names.
    /// </summary>
    /// <param name="outputDir">The output directory.</param>
    /// <param name="id">The item ID.</param>
    /// <param name="idDelimiter">The ID delimiter.</param>
    /// <returns>Full path.</returns>
    /// <exception cref="ArgumentNullException">any argument</exception>
    /// <exception cref="InvalidOperationException">path outside the output
    /// directory (should never happen).</exception>
    public static string GetSafeFilePath(string outputDir, string id,
        string idDelimiter)
    {
        ArgumentNullException.ThrowIfNull(outputDir);
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(idDelimiter);

        string root = Path.GetFullPath(outputDir);
        string[] segments = (idDelimiter.Length > 0
            ? id.Split(idDelimiter)
            : [id]).Select(SanitizeSegment).ToArray();

        string path = Path.GetFullPath(Path.Combine([root, .. segments]));

        // defense in depth
        string rootWithSep = Path.EndsInDirectorySeparator(root)
            ? root : root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootWithSep, OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Item ID \"{id}\" resolves outside the output directory");
        }
        return path;
    }

    /// <summary>
    /// Gets the path of the metadata file corresponding to the specified
    /// content file path.
    /// </summary>
    /// <param name="path">The content file path.</param>
    /// <param name="extension">The extension replacing the content file's
    /// extension, if any.</param>
    /// <param name="prefix">The prefix inserted before the content file's
    /// extension, if any. This overrides <paramref name="extension"/>.
    /// </param>
    /// <param name="suffix">The suffix appended to the path built from
    /// <paramref name="extension"/> or <paramref name="prefix"/>, or to the
    /// content file path when neither is set.</param>
    /// <returns>Path or null if no metadata file is expected.</returns>
    /// <exception cref="ArgumentNullException">path</exception>
    public static string? GetMetadataPath(string path, string? extension,
        string? prefix, string? suffix)
    {
        ArgumentNullException.ThrowIfNull(path);

        string? result = null;

        if (!string.IsNullOrEmpty(extension))
            result = Path.ChangeExtension(path, extension);

        if (!string.IsNullOrEmpty(prefix))
        {
            result = Path.Combine(
                Path.GetDirectoryName(path) ?? "",
                Path.GetFileNameWithoutExtension(path) +
                prefix +
                Path.GetExtension(path));
        }

        if (!string.IsNullOrEmpty(suffix)) result = (result ?? path) + suffix;

        return result;
    }
}
