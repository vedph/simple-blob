using CsvHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SimpleBlob.Cli.Services;

/// <summary>
/// CSV-based metadata file. Each record has two fields, a property name
/// and its value, without any header record.
/// </summary>
public sealed class CsvMetadataFile
{
    /// <summary>
    /// Gets or sets the fields separator. Default is comma.
    /// </summary>
    public char Separator { get; set; } = ',';

    /// <summary>
    /// Reads metadata from the specified reader, which is left open.
    /// Records with an empty name are skipped; a missing value is read
    /// as an empty string.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <returns>Metadata as name=value pairs, in their order.</returns>
    /// <exception cref="ArgumentNullException">reader</exception>
    public IList<KeyValuePair<string, string>> Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        List<KeyValuePair<string, string>> metadata = [];
        using CsvReader csv = CsvReader.Create(reader, new CsvReaderOptions
        {
            Separator = Separator,
            HasHeader = false
        }, leaveOpen: true);

        while (csv.Read())
        {
            string name = csv.GetString(0).Trim();
            if (name.Length == 0) continue;
            string value = csv.FieldCount > 1 ? csv.GetString(1) : "";
            metadata.Add(new KeyValuePair<string, string>(name, value));
        }
        return metadata;
    }

    /// <summary>
    /// Reads the metadata from the file with the specified path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>Metadata as name=value pairs, in their order.</returns>
    /// <exception cref="ArgumentNullException">path</exception>
    public IList<KeyValuePair<string, string>> Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        using StreamReader reader = new(path, Encoding.UTF8, true);
        return Read(reader);
    }

    /// <summary>
    /// Writes the specified metadata to the specified writer, sorted by
    /// name and value. The writer is left open.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="writer">The writer.</param>
    /// <exception cref="ArgumentNullException">metadata or writer</exception>
    public void Write(IEnumerable<KeyValuePair<string, string>> metadata,
        TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(writer);

        using (CsvWriter csv = CsvWriter.Create(writer, new CsvWriterOptions
        {
            Separator = Separator,
            HasHeader = false
        }, leaveOpen: true))
        {
            foreach (var m in metadata
                .OrderBy(m => m.Key, StringComparer.Ordinal)
                .ThenBy(m => m.Value, StringComparer.Ordinal))
            {
                csv.WriteField(m.Key);
                csv.WriteField(m.Value ?? "");
                csv.EndRecord();
            }
        }
        writer.Flush();
    }

    /// <summary>
    /// Writes the specified metadata to a file with the specified path,
    /// sorted by name and value.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="path">The file path.</param>
    /// <exception cref="ArgumentNullException">metadata or path</exception>
    public void Write(IEnumerable<KeyValuePair<string, string>> metadata,
        string path)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(path);

        // UTF-8 without BOM
        using StreamWriter writer = new(path, false, new UTF8Encoding(false));
        Write(metadata, writer);
    }
}
