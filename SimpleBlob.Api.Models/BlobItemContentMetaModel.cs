using SimpleBlob.Core;
using System;

namespace SimpleBlob.Api.Models;

/// <summary>
/// BLOB item's content metadata.
/// </summary>
public class BlobItemContentMetaModel
{
    /// <summary>
    /// The identifier of the item this content belongs to.
    /// </summary>
    public string ItemId { get; set; } = "";

    /// <summary>
    /// The MIME type of the item.
    /// </summary>
    public string MimeType { get; set; } = "";

    /// <summary>
    /// The item's content hash (CRC-32, see <see cref="ContentHash"/>).
    /// </summary>
    public long Hash { get; set; }

    /// <summary>
    /// The content's size in bytes.
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    /// The identifier of the user who last modified this item.
    /// </summary>
    public string UserId { get; set; } = "";

    /// <summary>
    /// The date and time of the last modification (UTC).
    /// </summary>
    public DateTime DateModified { get; set; }

    /// <summary>
    /// Creates a model from the specified content.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <returns>Model.</returns>
    /// <exception cref="ArgumentNullException">content</exception>
    public static BlobItemContentMetaModel FromContent(BlobItemContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new BlobItemContentMetaModel
        {
            ItemId = content.ItemId,
            MimeType = content.MimeType,
            Hash = content.Hash,
            Size = content.Size,
            UserId = content.UserId,
            DateModified = content.DateModified
        };
    }
}
