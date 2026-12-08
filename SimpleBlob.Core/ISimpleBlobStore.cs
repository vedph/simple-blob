using Fusi.Tools.Data;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Core;

/// <summary>
/// The simple BLOB store interface. Implementations must be thread-safe,
/// so that a single instance can be shared (e.g. as a singleton service).
/// </summary>
public interface ISimpleBlobStore
{
    /// <summary>
    /// Gets the code for the store schema.
    /// </summary>
    /// <returns>Code.</returns>
    string GetSchema();

    /// <summary>
    /// Checks whether the store is reachable.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if reachable.</returns>
    Task<bool> PingAsync(CancellationToken cancel = default);

    /// <summary>
    /// Gets the specified page of items.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The page.</returns>
    Task<DataPage<BlobItem>> GetItemsAsync(BlobItemFilter filter,
        CancellationToken cancel = default);

    /// <summary>
    /// Adds or updates the specified item. Its last modified date is set
    /// to the current UTC date and time.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="cancel">The cancellation token.</param>
    Task AddItemAsync(BlobItem item, CancellationToken cancel = default);

    /// <summary>
    /// Gets the item with the specified identifier.
    /// </summary>
    /// <param name="id">The item's identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The item, or null if not found.</returns>
    Task<BlobItem?> GetItemAsync(string id, CancellationToken cancel = default);

    /// <summary>
    /// Deletes the item with the specified identifier, together with its
    /// content and properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if deleted, false if not found.</returns>
    Task<bool> DeleteItemAsync(string id, CancellationToken cancel = default);

    /// <summary>
    /// Sets the content for the item with the specified identifier.
    /// The content hash and size are computed from the received content
    /// stream.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if set, false if item not found.</returns>
    Task<bool> SetContentAsync(BlobItemContent content,
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the content of the item with the specified identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="metadataOnly">True to get only metadata without content.
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The content, or null if not found. When
    /// <paramref name="metadataOnly"/> is false, the caller is responsible
    /// for disposing the returned content stream.</returns>
    Task<BlobItemContent?> GetContentAsync(string id, bool metadataOnly,
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the properties of the item with the specified identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Properties sorted by name and value.</returns>
    Task<IList<BlobItemProperty>> GetPropertiesAsync(string id,
        CancellationToken cancel = default);

    /// <summary>
    /// Adds the properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="properties">The properties.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if added, false if target item not found.</returns>
    Task<bool> AddPropertiesAsync(string id,
        IList<BlobItemProperty> properties,
        CancellationToken cancel = default);

    /// <summary>
    /// Sets the properties, replacing any existing ones.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="properties">The properties.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if set, false if target item not found.</returns>
    Task<bool> SetPropertiesAsync(string id,
        IList<BlobItemProperty> properties,
        CancellationToken cancel = default);

    /// <summary>
    /// Deletes the properties.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancel">The cancellation token.</param>
    Task DeletePropertiesAsync(string id, CancellationToken cancel = default);
}
