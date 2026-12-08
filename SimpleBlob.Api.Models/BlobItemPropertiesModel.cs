using SimpleBlob.Core;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;

namespace SimpleBlob.Api.Models;

/// <summary>
/// Blob item properties.
/// </summary>
public sealed class BlobItemPropertiesModel
{
    /// <summary>
    /// The item identifier.
    /// </summary>
    [Required]
    [MaxLength(300)]
    public string ItemId { get; set; } = "";

    /// <summary>
    /// The properties.
    /// </summary>
    [MaxLength(1000)]
    public BlobItemPropertyModel[]? Properties { get; set; }

    /// <summary>
    /// Converts this model into a list of properties.
    /// </summary>
    /// <returns>Properties.</returns>
    public IList<BlobItemProperty> ToProperties() =>
        Properties?.Select(p => new BlobItemProperty
        {
            ItemId = ItemId,
            Name = p.Name,
            Value = p.Value ?? ""
        }).ToList() ?? [];

    /// <summary>
    /// Converts to string.
    /// </summary>
    /// <returns>
    /// A <see cref="string" /> that represents this instance.
    /// </returns>
    public override string ToString()
    {
        StringBuilder sb = new();
        sb.Append("ItemId=").Append(ItemId);
        if (Properties?.Length > 0)
        {
            sb.Append(": ");
            sb.AppendJoin("; ", Properties.Select(p => p.ToString()));
        }
        return sb.ToString();
    }
}

/// <summary>
/// A single BLOB item's property.
/// </summary>
public sealed class BlobItemPropertyModel
{
    /// <summary>
    /// The property name.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// The property value.
    /// </summary>
    [MaxLength(1000)]
    public string? Value { get; set; }

    /// <summary>
    /// Converts to string.
    /// </summary>
    /// <returns>
    /// A <see cref="string" /> that represents this instance.
    /// </returns>
    public override string ToString() => $"{Name}={Value}";
}
