using Fusi.Tools.Data;
using System;
using System.Collections.Generic;

namespace SimpleBlob.Core;

/// <summary>
/// Filter for items.
/// </summary>
/// <seealso cref="PagingOptions" />
public class BlobItemFilter : PagingOptions
{
    /// <summary>
    /// Gets or sets the ID to match. You can use the wildcards <c>*</c>=any
    /// character 0-N times, and <c>?</c>=any single character. Any other
    /// character is matched literally.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Gets or sets the MIME type of the content.
    /// </summary>
    public string? MimeType { get; set; }

    /// <summary>
    /// Gets or sets the minimum date modified.
    /// </summary>
    public DateTime? MinDateModified { get; set; }

    /// <summary>
    /// Gets or sets the maximum date modified.
    /// </summary>
    public DateTime? MaxDateModified { get; set; }

    /// <summary>
    /// Gets or sets the minimum length of the content (0=not set).
    /// </summary>
    public long MinSize { get; set; }

    /// <summary>
    /// Gets or sets the maximum length of the content (0=not set).
    /// </summary>
    public long MaxSize { get; set; }

    /// <summary>
    /// Gets or sets the user identifier for the item or its content.
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// Gets or sets the properties to match. Any of these properties
    /// should match.
    /// </summary>
    public IList<BlobItemPropertyFilter>? Properties { get; set; }
}

/// <summary>
/// A property filter: this matches item properties with the specified
/// name and value.
/// </summary>
/// <param name="Name">The property name (matched exactly).</param>
/// <param name="Value">The property value. This can include the wildcards
/// <c>*</c>=any character 0-N times, and <c>?</c>=any single character.
/// Use <c>*</c> to match any value.</param>
public sealed record BlobItemPropertyFilter(string Name, string Value)
{
    /// <summary>
    /// Converts to string.
    /// </summary>
    /// <returns>String.</returns>
    public override string ToString() => $"{Name}={Value}";
}
