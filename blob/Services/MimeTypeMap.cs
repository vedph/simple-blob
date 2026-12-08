using CsvHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// Map of file extensions to MIME types. The map is loaded from a CSV file
/// with a header record including at least the <c>extension</c> (with its
/// initial dot, e.g. <c>.txt</c>) and <c>type</c> columns. When no map is
/// loaded, a default one is loaded from the embedded resources.
/// </summary>
public sealed class MimeTypeMap
{
    private const string DEFAULT_RESOURCE = "SimpleBlob.Cli.Assets.MimeTypes.csv";

    private readonly Dictionary<string, string> _types =
        new(StringComparer.OrdinalIgnoreCase);
    private bool _loaded;

    /// <summary>
    /// Gets the count of extensions in this map.
    /// </summary>
    public int Count => _types.Count;

    private static string NormalizeExtension(string ext)
    {
        ext = ext.Trim();
        return ext.Length > 0 && ext[0] != '.' ? "." + ext : ext;
    }

    /// <summary>
    /// Loads the map from the specified reader, replacing any previously
    /// loaded types.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="ArgumentNullException">reader</exception>
    /// <exception cref="InvalidDataException">Missing column.</exception>
    public void Load(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        _types.Clear();
        using CsvReader csv = CsvReader.Create(reader, new CsvReaderOptions
        {
            Separator = ',',
            HasHeader = true
        }, leaveOpen: true);

        // the header is read on the first lookup
        if (!csv.TryGetFieldIndex("extension", out int extIndex) ||
            !csv.TryGetFieldIndex("type", out int typeIndex))
        {
            throw new InvalidDataException("MIME types list must have " +
                "columns named \"extension\" and \"type\"");
        }

        while (csv.Read())
        {
            string ext = NormalizeExtension(csv.GetString(extIndex));
            string type = csv.GetString(typeIndex).Trim();
            if (ext.Length > 0 && type.Length > 0) _types[ext] = type;
        }
        _loaded = true;
    }

    /// <summary>
    /// Loads the map from the CSV file with the specified path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <exception cref="ArgumentNullException">path</exception>
    public void Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        using StreamReader reader = new(path, Encoding.UTF8, true);
        Load(reader);
    }

    /// <summary>
    /// Loads the default map from the embedded resources.
    /// </summary>
    public void LoadDefault()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(DEFAULT_RESOURCE)
            ?? throw new InvalidOperationException(
                "Embedded resource not found: " + DEFAULT_RESOURCE);
        using StreamReader reader = new(stream, Encoding.UTF8, true);
        Load(reader);
    }

    /// <summary>
    /// Gets the MIME type for the specified file extension.
    /// </summary>
    /// <param name="ext">The extension, with or without its initial dot
    /// (case insensitive).</param>
    /// <returns>Type or null if not found.</returns>
    /// <exception cref="ArgumentNullException">ext</exception>
    public string? GetType(string ext)
    {
        ArgumentNullException.ThrowIfNull(ext);

        if (!_loaded) LoadDefault();
        return _types.TryGetValue(NormalizeExtension(ext), out string? type)
            ? type : null;
    }
}
