using System;
using System.IO;

namespace SimpleBlob.Core;

/// <summary>
/// A BLOB item's content.
/// </summary>
/// <remarks>When a store returns a content with its <see cref="Content"/>
/// stream, the caller owns that stream and must dispose it: this may release
/// resources like database connections kept open to stream the data.
/// </remarks>
public class BlobItemContent
{
    /// <summary>
    /// Gets or sets the identifier of the item this content belongs to.
    /// </summary>
    public string ItemId { get; set; } = "";

    /// <summary>
    /// Gets or sets the MIME type of the item.
    /// </summary>
    public string MimeType { get; set; } = "";

    /// <summary>
    /// Gets or sets the item's content hash (CRC-32, as computed by
    /// <see cref="ContentHash"/>).
    /// </summary>
    public long Hash { get; set; }

    /// <summary>
    /// Gets or sets the content's size in bytes.
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    /// Gets or sets the content stream. This is null when only metadata
    /// were requested.
    /// </summary>
    public Stream? Content { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the user who last modified this item.
    /// </summary>
    public string UserId { get; set; } = "";

    /// <summary>
    /// The date and time of the last modification (UTC).
    /// </summary>
    public DateTime DateModified { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Converts to string.
    /// </summary>
    /// <returns>
    /// A <see cref="string" /> that represents this instance.
    /// </returns>
    public override string ToString() => $"{ItemId} [{MimeType}] {Size}";
}
