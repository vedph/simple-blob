using SimpleBlob.Core;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SimpleBlob.Api.Models;

/// <summary>
/// A BLOB item.
/// </summary>
public sealed partial class BlobItemModel
{
    /// <summary>
    /// The pattern for valid item IDs: no slashes and no control characters.
    /// </summary>
    public const string ID_PATTERN = @"^[^/\\\p{Cc}]+$";

    [GeneratedRegex(ID_PATTERN)]
    private static partial Regex IdRegex();

    /// <summary>
    /// Determines whether the specified item ID is valid, i.e. it is not
    /// empty, has no more than 300 characters, and contains no slashes and
    /// no control characters.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <returns>True if valid.</returns>
    public static bool IsValidId(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 300 && IdRegex().IsMatch(id);

    /// <summary>
    /// The item ID. This can include a separator character to represent
    /// a hierarchy (like <c>|</c>), but slashes are not allowed: the forward
    /// slash is reserved for URI segments (and its escape <c>%2F</c> is not
    /// decoded in route values), while the backslash happens to be rewritten
    /// into <c>/</c> by some services like Kestrel. Control characters are
    /// not allowed either.
    /// </summary>
    [Required]
    [MaxLength(300)]
    [RegularExpression(ID_PATTERN,
        ErrorMessage = "The ID cannot contain slashes or control characters")]
    public string Id { get; set; } = "";

    /// <summary>
    /// Converts to item.
    /// </summary>
    /// <returns>The item.</returns>
    public BlobItem ToItem() => new() { Id = Id };
}
