using SimpleBlob.Core;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SimpleBlob.Api.Models;

/// <summary>
/// BLOB items filter model.
/// </summary>
public sealed class BlobItemFilterModel : IValidatableObject
{
    /// <summary>
    /// The page number (1-N; default 1).
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// The page size (1-100; default 20).
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Gets or sets the ID to match. You can use the wildcards <c>*</c>=any
    /// character 0-N times, and <c>?</c>=any single character.
    /// </summary>
    [MaxLength(300)]
    public string? Id { get; set; }

    /// <summary>
    /// Gets or sets the MIME type of the content.
    /// </summary>
    [MaxLength(200)]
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
    [Range(0, long.MaxValue)]
    public long MinSize { get; set; }

    /// <summary>
    /// Gets or sets the maximum length of the content (0=not set).
    /// </summary>
    [Range(0, long.MaxValue)]
    public long MaxSize { get; set; }

    /// <summary>
    /// The user identifier for either the item or its content.
    /// </summary>
    [MaxLength(50)]
    public string? UserId { get; set; }

    /// <summary>
    /// Gets or sets the properties to match. Any of these properties
    /// should match. This is a string where each property is represented
    /// by a <c>name=value</c> pair, and pairs are separated by comma.
    /// A name without value (or with value <c>*</c>) matches any value;
    /// values can include the wildcards <c>*</c> and <c>?</c>.
    /// </summary>
    [MaxLength(500)]
    public string? Properties { get; set; }

    /// <summary>
    /// Parses the specified properties filter text.
    /// </summary>
    /// <param name="text">The text with comma-separated <c>name=value</c>
    /// pairs.</param>
    /// <returns>Property filters, or null if none.</returns>
    public static IList<BlobItemPropertyFilter>? ParseProperties(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        List<BlobItemPropertyFilter> filters = [];
        foreach (string pair in text.Split(',',
            StringSplitOptions.RemoveEmptyEntries |
            StringSplitOptions.TrimEntries))
        {
            int i = pair.IndexOf('=');
            string name = (i == -1 ? pair : pair[..i]).Trim();
            if (name.Length == 0) continue;
            filters.Add(new BlobItemPropertyFilter(name,
                i == -1 ? "*" : pair[(i + 1)..]));
        }
        return filters.Count > 0 ? filters : null;
    }

    /// <summary>
    /// Converts this model to an items filter.
    /// </summary>
    /// <returns>Items filter.</returns>
    public BlobItemFilter ToFilter() => new()
    {
        PageNumber = PageNumber,
        PageSize = PageSize,
        Id = Id,
        MimeType = MimeType,
        MinDateModified = MinDateModified,
        MaxDateModified = MaxDateModified,
        MinSize = MinSize,
        MaxSize = MaxSize,
        UserId = UserId,
        Properties = ParseProperties(Properties)
    };

    /// <summary>
    /// Validates this model.
    /// </summary>
    /// <param name="validationContext">The validation context.</param>
    /// <returns>Validation errors.</returns>
    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (MinDateModified > MaxDateModified)
        {
            yield return new ValidationResult(
                "Minimum date is greater than maximum date",
                [nameof(MinDateModified), nameof(MaxDateModified)]);
        }
        if (MaxSize > 0 && MinSize > MaxSize)
        {
            yield return new ValidationResult(
                "Minimum size is greater than maximum size",
                [nameof(MinSize), nameof(MaxSize)]);
        }
    }
}
